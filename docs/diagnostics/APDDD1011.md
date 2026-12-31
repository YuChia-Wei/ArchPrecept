---
title: "APDDD1011：Handler 不應混合 Command 與 Query 職責"
diagnostic_id: "APDDD1011"
document_version: 0.5
status: "draft"
lang: "zh-TW"
canonical_path: "docs/diagnostics/APDDD1011.md"
---

# APDDD1011：Handler 不應混合 Command 與 Query 職責

[.NET 的觸發條件與範例](#適用範圍與觸發條件) · [Rust 0.1.0 候選版（部分支援）](#rust-的判定與限制)

## 目的與預設嚴重性

`OrderHandler` 已經把建立訂單和查詢訂單寫成兩個不同的 `Handle` 方法，為什麼還會收到診斷？

這條規則看的是同一個型別承接了哪些訊息。即使分成兩個多載，只要同一型別同時接收命令與查詢，仍然混合了兩種責任。

`legacy` 和 `messaging` 規則組都會啟用這條規則，預設嚴重性為錯誤（`error`）。

## 設計理由與取捨

建立訂單需要驗證並儲存狀態，查詢訂單可能只需要讀取摘要。依照[命令與查詢責任分離](../product/methodology-references.md#s6)的想法，將兩種工作交給不同的處理常式，可以分別調整相依物件和測試。代價是型別與派送註冊會增加。這項檢查本身不要求使用兩套資料庫。詳見[應用流程與派送的分工](../product/rule-design-rationale.md#application)。

## 適用範圍與觸發條件

分析器檢查 `handler` 或 `use-case` 角色的類別、結構及記錄型別，逐一查看自行宣告、名稱為 `Handle` 或 `HandleAsync` 且有參數的方法。

若第一個參數在這些方法中同時出現命令（`command`）與查詢（`query`）角色，就在型別宣告上回報一次。單一參數型別若同時具備兩種角色，也可能觸發。下例使用預設的命名慣例，透過 `ICommand` 和 `IQuery` 辨識它們的實作。

## 違規範例

為了讓兩個範例可以分開編譯，這裡只保留訊息契約與派送入口，省略實際訂單處理。

```csharp
public interface ICommand { }
public interface IQuery { }

public sealed record CreateOrder(int CustomerId) : ICommand;
public sealed record GetOrder(int OrderId) : IQuery;

public sealed class OrderHandler
{
    public void Handle(CreateOrder command) { }
    public void Handle(GetOrder query) { }
}
```

## 合規範例

拆開後，每個處理常式只負責一種訊息角色。

```csharp
public interface ICommand { }
public interface IQuery { }

public sealed record CreateOrder(int CustomerId) : ICommand;
public sealed record GetOrder(int OrderId) : IQuery;

public sealed class CreateOrderHandler
{
    public void Handle(CreateOrder command) { }
}

public sealed class GetOrderHandler
{
    public void Handle(GetOrder query) { }
}
```

## 修正指引

列出所有 `Handle` 和 `HandleAsync` 的第一個參數，確認每個訊息代表的是要求改變狀態，還是取得資料。分開處理常式後，同步調整派送註冊。若同一訊息被辨識為兩種角色，也要檢查它實作的介面和角色設定。

## 已知限制與例外

沒有參數的方法、第二個以後的參數、其他方法名稱及僅繼承而未重新宣告的方法，不會用來判定這項混用。工具產生的程式碼會略過。分析器無法從方法名稱判斷實際資料讀寫、執行時路由或處理次數。

只選用 `messaging` 規則組不會同時啟用 [APDDD1017](APDDD1017.md) 的派送限制。若型別是使用案例，另須留意 [APDDD1015](APDDD1015.md) 對公開操作的要求。

## 設定與 Suppression

在[分析器設定檔](../product/analyzer-policy.md)選用 `legacy` 或 `messaging`，或以 `<Rule id="APDDD1011" enabled="true" />` 單獨啟用這條規則。

規則啟用後，可在 `.editorconfig` 的 `[*.cs]` 區段設定 `dotnet_diagnostic.APDDD1011.severity`。若只需略過一段程式碼，請依[局部抑制範例](README.md#調整嚴重性與局部抑制)限定範圍並註明原因。

## Rust 的判定與限制

`handler` 的 `handle` 和 `handle_async` 若分別以 `Command` 和 `Query` 作為第一個業務參數，請拆成兩個處理常式。必須同時對應 `command` 和 `query`。第二個參數不在這項判定內。

[受檢角色與限制](https://github.com/YuChia-Wei/ArchPrecept/blob/main/docs/rust/diagnostics.md#應用操作儲存與轉換) · [設定與停用規則](https://github.com/YuChia-Wei/ArchPrecept/blob/main/docs/rust/getting-started.md#選取規則與設定嚴重性)

## 對應實作與測試

**.NET 分析器**

- 檢查邏輯見 [UseCaseServiceProviderInjectionAnalyzer.cs](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/src/Analyzers/ArchPrecept.Analyzers.Core/UseCaseServiceProviderInjectionAnalyzer.cs)、[RoleClassifier.cs](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/src/Analyzers/ArchPrecept.Analyzers.Core/RoleClassifier.cs)、[AnalyzerConfiguration.cs](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/src/Analyzers/ArchPrecept.Analyzers.Core/AnalyzerConfiguration.cs)。
- 測試案例見 [UseCaseServiceProviderInjectionAnalyzerTests.cs](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/tests/Analyzers/ArchPrecept.Analyzers.Core.Tests/UseCaseServiceProviderInjectionAnalyzerTests.cs)。
- [規則目錄](../../rules/catalog.xml) 中的 `AP-HANDLER-001` 對應 `APDDD1011`。
- [套件安裝驗證](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/eng/Test-PackageConsumer.ps1)

**Rust 候選版**

[判定邏輯](https://github.com/YuChia-Wei/ArchPrecept/blob/main/src/rust/crates/archprecept-analyzers-core/src/boundary.rs) · [測試案例](https://github.com/YuChia-Wei/ArchPrecept/blob/main/src/rust/crates/archprecept-analyzers-core/tests/application.rs)
