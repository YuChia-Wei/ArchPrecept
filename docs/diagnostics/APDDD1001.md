---
title: "APDDD1001：儲存庫合約違規（Repository contract violation）"
diagnostic_id: APDDD1001
document_version: 0.7
status: draft
lang: zh-TW
canonical_path: docs/diagnostics/APDDD1001.md
---

# APDDD1001：儲存庫合約違規

[.NET 的觸發條件與範例](#適用範圍與觸發條件) · [Rust 0.1.0 候選版（部分支援）](#rust-的判定與限制)

## 目的與預設嚴重性

訂單的查詢介面本來只會回傳訂單摘要，後來加上 `UpdateStatusAsync`，為什麼建置就失敗了？

持有查詢介面的人現在也能改訂單狀態。`APDDD1001` 會檢查查詢介面公開的操作，也會檢查負責載入、儲存聚合根的介面有沒有用錯型別或多出其他方法。

預設為錯誤（`error`）。使用 ArchPrecept 的儲存庫契約時預設啟用。自訂契約可選用 `legacy`、`core` 或個別規則。

## 設計理由與取捨

想找出所有待付款的訂單，可以先用查詢取得識別碼或摘要。等到要修改其中一筆時，再載入最新的訂單，由訂單自己判斷現在還能不能變更狀態。

這是 ArchPrecept 依[聚合根、儲存庫與讀寫分工](../product/rule-design-rationale.md#repository)選擇的契約。限定 `FindByIdAsync`、`SaveAsync` 是產品的取捨。若逐筆載入的成本太高，可以另外定義有明確筆數上限與失敗處理方式的批次介面。一次載入多個聚合根，仍要另外決定是否放在同一筆交易中。

## 適用範圍與觸發條件

檢查範圍包含聚合根儲存庫、相容儲存庫和查詢儲存庫的介面與實作。類別、結構及記錄型別都會檢查，公開的一般方法也包含繼承而來的成員。下列範例使用預設的 `legacy` 命名慣例。關閉命名慣例後，自訂型別須另外[指定角色](../product/analyzer-policy.md)。

**先確認儲存庫的契約**

- 直接被辨識為 `generic-repository` 的介面會觸發診斷，例如 `IRepository<TEntity, TId>`。單純以 `Repository` 結尾不一定符合這個角色。
- 標成 `compatibility-repository` 的相容契約必須繼承聚合根儲存庫契約。例如 `IDomainRepository<TAggregate, TId>` 要繼承 `IAggregateRepository<TAggregate, TId>`。
- 聚合根儲存庫的第一個泛型引數必須能辨識為聚合根，第二個是識別碼。若能從聚合根契約取得識別碼型別，兩邊必須一致。只有標記、看不出識別碼型別時，分析器會略過這項比對。

**聚合根儲存庫只接受下列簽章**

| 方法 | 第一個參數 | 回傳型別 |
| --- | --- | --- |
| `FindByIdAsync` | `TId` | `Task<TAggregate>` |
| `SaveAsync` | `TAggregate` | `Task` |

兩個方法都可以再接收一個 `CancellationToken`。必須是非泛型的執行個體方法，不能以參考回傳，也不能使用 `ref`、`out`、`in` 或 `params` 參數。`Task` 和 `CancellationToken` 必須是實際的 .NET 型別。若繼承多個儲存庫，會依各自的泛型引數配對，不會把第一個聚合根的識別碼套用到其他方法。

**查詢儲存庫要看方法名稱與回傳型別**

- 名稱以 `Save`、`Add`、`Create`、`Insert`、`Update`、`Delete`、`Remove`、`Upsert`、`Persist` 或 `Purge` 開頭時會回報，區分大小寫。
- 回傳型別、陣列元素或泛型引數含有能辨識的領域實體或聚合根時也會回報，例如 `Task<Order[]>`。

同一個介面若合併讀寫契約，公開的方法就會同時受到兩組限制。若分成兩個介面，則可以交給同一個類別實作。

## 違規範例

下例有三個不同的問題。`IRepository` 接受任意實體，`FindByStatusAsync` 把條件查詢放進聚合根儲存庫，`UpdateStatusAsync` 則讓查詢介面可以寫入。

```csharp
using System.Threading.Tasks;

public abstract class AggregateRoot<TId> { }
public sealed class Order : AggregateRoot<string> { }

public interface IRepository<TEntity, TId>
{
    void Save(TEntity entity);
}

public interface IAggregateRepository<TAggregate, TId>
    where TAggregate : AggregateRoot<TId>
{
}

public interface IOrderRepository : IAggregateRepository<Order, string>
{
    Task<Order> FindByStatusAsync(string status);
}

public interface IQueryRepository { }

public interface IOrderQueryRepository : IQueryRepository
{
    Task UpdateStatusAsync(string id);
}
```

## 合規範例

把讀寫介面分開。查詢只回傳 `OrderSummary`，需要修改訂單的程式才透過 `IOrderRepository` 載入及儲存 `Order`。

```csharp
using System.Threading;
using System.Threading.Tasks;

public abstract class AggregateRoot<TId> { }
public sealed class Order : AggregateRoot<string> { }
public sealed record OrderSummary(string Id, string Status);

public interface IAggregateRepository<TAggregate, TId>
    where TAggregate : AggregateRoot<TId>
{
    Task<TAggregate> FindByIdAsync(TId id, CancellationToken cancellationToken);
    Task SaveAsync(TAggregate aggregate, CancellationToken cancellationToken);
}

public interface IOrderRepository : IAggregateRepository<Order, string> { }

public interface IQueryRepository { }

public interface IOrderQueryRepository : IQueryRepository
{
    Task<OrderSummary> FindSummaryAsync(string id);
}
```

## 修正指引

先看診斷標在哪裡。直接宣告的方法會標在該成員上。繼承後才公開的違規操作會標在衍生型別上。若介面來自外部組件，分析器會在目前編譯的實作型別上檢查。

兩個介面可以共用同一個 `Store`。把下列程式接在上方範例後面，分析器會依 Roslyn 的介面成員對應，分別核對每個方法。由基底類別提供的方法及明確介面實作也會納入對應。

```csharp
public sealed class Store : IOrderRepository, IOrderQueryRepository
{
    public Task<Order> FindByIdAsync(string id, CancellationToken cancellationToken) => throw new System.NotImplementedException();
    public Task SaveAsync(Order aggregate, CancellationToken cancellationToken) => throw new System.NotImplementedException();
    public Task<OrderSummary> FindSummaryAsync(string id) => throw new System.NotImplementedException();
}
```

這段程式只示範介面與方法簽章，實際的資料存取仍須自行實作。

如果 `Store` 還負責提交交易，可以另外定義 `IOrderEventCommitter`，以明確介面實作提供 `CommitAsync`。註冊相依物件時，讓兩個介面在同一個作用範圍內使用同一份實作。這樣只有取得提交介面的程式碼會看見提交操作。

若直接在實作類別上加公開方法，且沒有對應到已辨識的儲存庫介面，仍會接受檢查。有聚合根契約時，額外方法須符合聚合根儲存庫的簽章。只有查詢契約時，連另一個介面以公開方式實作的 `CreateOrGetAsync`，也會因 `Create` 前綴觸發診斷。

## 已知限制與例外

檢查的是方法宣告。分析器不會執行方法，也不會展開一般參數物件或回傳物件內部的欄位和屬性。空的標記介面可以沒有方法，這不代表它已經具備載入及儲存功能。交易是否提交、查詢有沒有副作用，仍須檢驗實作。

[控制器的純查詢例外](APDDD1014.md)會額外檢查呼叫端實際持有的型別。即使 `Store` 實作了查詢介面，直接注入 `Store` 仍可能同時取得寫入能力。宣告為唯讀也不能排除透過屬性、索引子、陣列或泛型回傳其他服務的可能。

若要核對受檢範圍，可用 `Expected` 和 [APDDD0002](APDDD0002.md) 檢查角色依據與規則狀態。繼承成員、泛型配對及分開實作讀寫介面的檢查自 [0.0.4-preview](../releases/0.0.4-preview.md) 開始提供。

## 設定與 Suppression

在[分析器設定檔](../product/analyzer-policy.md)選用 `legacy` 或 `core`，也可以指定 `<Rule id="APDDD1001" enabled="true" />`。規則啟用後，以下設定會讓儲存庫契約違規以錯誤回報。

```ini
[*.cs]
dotnet_diagnostic.APDDD1001.severity = error
```

若只需要保留一個例外，請先確認角色與診斷位置，再依[局部抑制範例](README.md#調整嚴重性與局部抑制)限定範圍。

## Rust 的判定與限制

在 `aggregate-repository` 看到 `Store::delete_all`，先把批次刪除移到獨立操作。查詢端的 `Reader::list` 若回傳 `Vec<Order>`，且 `Order` 已標為實體，可改回傳摘要。分析器不會替自訂方法驗證完整的 .NET 簽章。

[受檢角色與限制](https://github.com/YuChia-Wei/ArchPrecept/blob/main/docs/rust/diagnostics.md#應用操作儲存與轉換) · [設定與停用規則](https://github.com/YuChia-Wei/ArchPrecept/blob/main/docs/rust/getting-started.md#選取規則與設定嚴重性)

## 對應實作與測試

**.NET 分析器**

- 檢查邏輯見 [RepositoryQueryMethodAnalyzer.cs](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/src/Analyzers/ArchPrecept.Analyzers.Core/RepositoryQueryMethodAnalyzer.cs)、[RepositoryPortView.cs](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/src/Analyzers/ArchPrecept.Analyzers.Core/RepositoryPortView.cs)、[RoleClassifier.cs](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/src/Analyzers/ArchPrecept.Analyzers.Core/RoleClassifier.cs)、[AnalyzerConfiguration.cs](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/src/Analyzers/ArchPrecept.Analyzers.Core/AnalyzerConfiguration.cs)。
- 測試案例見 [RepositoryQueryMethodAnalyzerTests.cs](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/tests/Analyzers/ArchPrecept.Analyzers.Core.Tests/RepositoryQueryMethodAnalyzerTests.cs)、[RepositoryPortViewTests.cs](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/tests/Analyzers/ArchPrecept.Analyzers.Core.Tests/RepositoryPortViewTests.cs)、[SharedRoleIntegrationTests.cs](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/tests/Analyzers/ArchPrecept.Analyzers.Core.Tests/SharedRoleIntegrationTests.cs)、[RoleClassifierTests.cs](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/tests/Analyzers/ArchPrecept.Analyzers.Core.Tests/RoleClassifierTests.cs)、[ConfigurationCoverageAnalyzerTests.cs](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/tests/Analyzers/ArchPrecept.Analyzers.Core.Tests/ConfigurationCoverageAnalyzerTests.cs)。
- [規則目錄](../../rules/catalog.xml) 中的 `AP-REPOSITORY-001` 對應 `APDDD1001`。
- [套件安裝驗證](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/eng/Test-PackageConsumer.ps1)

**Rust 候選版**

[判定邏輯](https://github.com/YuChia-Wei/ArchPrecept/blob/main/src/rust/crates/archprecept-analyzers-core/src/model.rs) · [測試案例](https://github.com/YuChia-Wei/ArchPrecept/blob/main/src/rust/crates/archprecept-analyzers-core/tests/model.rs)
