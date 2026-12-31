---
title: "APDDD1012：Use Case 不應直接建立 Repository"
diagnostic_id: "APDDD1012"
document_version: 0.6
status: "draft"
lang: "zh-TW"
canonical_path: "docs/diagnostics/APDDD1012.md"
---

# APDDD1012：Use Case 不應直接建立 Repository

[.NET 的觸發條件與範例](#適用範圍與觸發條件) · [Rust 0.1.0 候選版（部分支援）](#rust-的判定與限制)

## 目的與預設嚴重性

想改用記憶體中的儲存庫測試下單流程，卻發現 `ExecuteAsync` 裡直接建立了 `SqlOrderRepository`。該從哪裡替換？

這條規則會標出使用案例或處理常式自行建立儲存庫的位置，讓你把實作的選擇移到組裝應用程式的地方。

`legacy` 和 `core` 規則組都會啟用這條規則，預設嚴重性為錯誤（`error`）。

## 設計理由與取捨

下單流程需要知道如何保存訂單。至於資料存在哪裡、連線如何建立，以及何時釋放資源，通常由儲存庫實作及組裝程式決定。透過介面把兩者分開，測試就可以換掉資料來源，代價是必須維護介面和註冊方式。[儲存介面與實作的分工](../product/rule-design-rationale.md#application)

## 適用範圍與觸發條件

使用案例（`use-case`）或處理常式（`handler`）直接建立 `repository` 角色的物件時，分析器會在建立位置回報。儲存庫子角色也適用。

明寫的 `new SqlOrderRepository()` 會標示型別名稱。寫成 `SqlOrderRepository orders = new();` 時，編譯器仍能從宣告推斷型別，診斷會標在 `new()`。

## 違規範例

下例採用預設命名慣例辨識使用案例與儲存庫。為了突出物件建立的位置，範例省略實際資料庫操作。

```csharp
using System.Threading;
using System.Threading.Tasks;

public sealed class SqlOrderRepository
{
    public Task SaveAsync(int orderId, CancellationToken cancellationToken) =>
        Task.CompletedTask;
}

public sealed class PlaceOrderUseCase
{
    public Task ExecuteAsync(int orderId, CancellationToken cancellationToken)
    {
        var orders = new SqlOrderRepository();
        return orders.SaveAsync(orderId, cancellationToken);
    }
}
```

## 合規範例

由建構子接收儲存介面。下單時只要呼叫已經取得的儲存庫。

```csharp
using System.Threading;
using System.Threading.Tasks;

public interface IOrderRepository
{
    Task SaveAsync(int orderId, CancellationToken cancellationToken);
}

public sealed class PlaceOrderUseCase(IOrderRepository orders)
{
    public Task ExecuteAsync(int orderId, CancellationToken cancellationToken) =>
        orders.SaveAsync(orderId, cancellationToken);
}
```

## 修正指引

將使用案例需要的操作整理到介面，讓現有儲存庫實作它。把建立與註冊移到應用程式的組裝位置，再從使用案例的建構子傳入。若問題出在派送處理常式，請將資料存取交給使用案例，直接注入儲存庫可能另觸發 [APDDD1017](APDDD1017.md)。

## 已知限制與例外

只檢查能解析建立型別的物件建立運算式，略過工具產生的程式碼。工廠方法、反射、其他方法內的建立流程及執行時的服務解析都不在範圍內。將 `new` 換成 `IServiceProvider` 查找還可能引入 [APDDD1002](APDDD1002.md) 的問題。

## 設定與 Suppression

在[分析器設定檔](../product/analyzer-policy.md)選用 `legacy` 或 `core`，或以 `<Rule id="APDDD1012" enabled="true" />` 單獨啟用這條規則。

規則啟用後，可在 `.editorconfig` 的 `[*.cs]` 區段設定 `dotnet_diagnostic.APDDD1012.severity`。若只需略過一段程式碼，請依[局部抑制範例](README.md#調整嚴重性與局部抑制)限定範圍並註明原因。

## Rust 的判定與限制

`use-case` 或 `handler` 裡的 `Store::new()` 和 `Store(1)` 都可能建立已對應為 `repository` 的型別。改由外部提供儲存庫。只傳遞元組結構的建構函式值不會觸發。

[受檢角色與限制](https://github.com/YuChia-Wei/ArchPrecept/blob/main/docs/rust/diagnostics.md#應用操作儲存與轉換) · [設定與停用規則](https://github.com/YuChia-Wei/ArchPrecept/blob/main/docs/rust/getting-started.md#選取規則與設定嚴重性)

## 對應實作與測試

**.NET 分析器**

- 檢查邏輯見 [UseCaseServiceProviderInjectionAnalyzer.cs](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/src/Analyzers/ArchPrecept.Analyzers.Core/UseCaseServiceProviderInjectionAnalyzer.cs)、[RoleClassifier.cs](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/src/Analyzers/ArchPrecept.Analyzers.Core/RoleClassifier.cs)、[AnalyzerConfiguration.cs](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/src/Analyzers/ArchPrecept.Analyzers.Core/AnalyzerConfiguration.cs)。
- 測試案例見 [UseCaseServiceProviderInjectionAnalyzerTests.cs](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/tests/Analyzers/ArchPrecept.Analyzers.Core.Tests/UseCaseServiceProviderInjectionAnalyzerTests.cs)、[ApplicationBoundaryPrecisionTests.cs](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/tests/Analyzers/ArchPrecept.Analyzers.Core.Tests/ApplicationBoundaryPrecisionTests.cs)。
- [規則目錄](../../rules/catalog.xml) 中的 `AP-APPLICATION-003` 對應 `APDDD1012`。
- [套件安裝驗證](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/eng/Test-PackageConsumer.ps1)

**Rust 候選版**

[判定邏輯](https://github.com/YuChia-Wei/ArchPrecept/blob/main/src/rust/crates/archprecept-analyzers-core/src/boundary.rs) · [測試案例](https://github.com/YuChia-Wei/ArchPrecept/blob/main/src/rust/crates/archprecept-analyzers-core/tests/application.rs)
