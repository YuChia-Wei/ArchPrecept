---
title: "APDDD1003：Domain 模型不應相依 DbContext（Domain model should not depend on DbContext）"
diagnostic_id: APDDD1003
document_version: 0.6
status: draft
lang: zh-TW
canonical_path: docs/diagnostics/APDDD1003.md
---

# APDDD1003：Domain 模型不應相依 DbContext

[.NET 的觸發條件與範例](#適用範圍與觸發條件) · [Rust 0.1.0 候選版（部分支援）](#rust-的判定與限制)

## 目的與預設嚴重性

取消訂單時，應該由 `Order` 呼叫 `DbContext.SaveChanges()` 嗎？

如果訂單要拿到 `DbContext` 才能改變狀態，就連單獨驗證「已出貨的訂單能不能取消」都得先處理資料庫相依。分析器會在實體或聚合根引用資料庫型別的位置提醒你。

預設為警告（`warning`）。採用 ArchPrecept 的實體或聚合根契約時預設啟用。自訂模型可使用 `legacy`、`core` 規則組或個別啟用。

## 設計理由與取捨

讓訂單負責判斷取消條件，由儲存庫處理資料讀寫，能把領域規則與資料庫的追蹤、交易和連線管理分開。若資料庫結構和領域模型不同，儲存庫還要負責在兩者之間轉換資料。[領域模型的相依方向](../product/rule-design-rationale.md#domain)

## 適用範圍與觸發條件

檢查被辨識為 `aggregate` 或 `entity` 的類別、結構及記錄型別。分析器會逐一解析宣告與方法內的型別語法，包含欄位、屬性、參數、回傳型別及區域變數。每個能辨識為 `db-context` 的位置都可能收到診斷。

可從 Entity Framework Core 的 `Microsoft.EntityFrameworkCore.DbContext` 及其衍生型別、明確的角色設定或啟用的命名慣例辨識資料庫相依。使用預設命名慣例時，名稱以 `DbContext` 結尾的型別也可能符合。

## 違規範例

下例參考 `ArchPrecept.Contracts.Domain` 與 `Microsoft.EntityFrameworkCore`。這段程式碼會標出兩處，分別是參數的 `DbContext` 和 `context.SaveChanges()` 裡的 `context`。即使移除呼叫，參數宣告仍會收到診斷。

```csharp
using ArchPrecept.Contracts.Domain;
using Microsoft.EntityFrameworkCore;

public sealed class Order(int id) : AggregateRoot<int>(id)
{
    public bool IsCancelled { get; private set; }

    public void Cancel(DbContext context)
    {
        IsCancelled = true;
        context.SaveChanges();
    }
}
```

## 合規範例

讓訂單只處理取消，呼叫端完成操作後再透過儲存庫保存結果。

```csharp
using ArchPrecept.Contracts.Domain;

public sealed class Order(int id) : AggregateRoot<int>(id)
{
    public bool IsCancelled { get; private set; }

    public void Cancel() => IsCancelled = true;
}
```

## 修正指引

先分辨哪些程式碼在做領域判斷，哪些在查詢、追蹤或儲存資料。把資料存取移到儲存庫實作，讓應用程式安排讀取、呼叫領域方法與儲存的順序。若判斷需要其他資料，先取得必要的值再傳入實體。

## 已知限制與例外

巢狀型別依自己的角色受檢查。內部類別使用 `DbContext`，不會直接算成外層訂單的相依。關閉命名慣例後，無關的同名型別若沒有契約或設定依據，就不會被辨識。

這條規則不會建立跨專案相依圖，也無法涵蓋所有資料庫程式庫。其他外部服務和非同步操作見 [APDDD1032](APDDD1032.md)。若型別無法解析或發生 [APDDD0001](APDDD0001.md)，請先處理編譯或設定問題，再判讀分析結果。

## 設定與 Suppression

在[分析器設定檔](../product/analyzer-policy.md)選用 `legacy` 或 `core`，或以 `<Rule id="APDDD1003" enabled="true" />` 單獨啟用這條規則。

規則啟用後，可在 `.editorconfig` 的 `[*.cs]` 區段設定 `dotnet_diagnostic.APDDD1003.severity`。若只需略過一段程式碼，請依[局部抑制範例](README.md#調整嚴重性與局部抑制)限定範圍並註明原因。

## Rust 的判定與限制

在 `entity` 或 `aggregate` 中，`Order` 即使用別名 `Db` 宣告欄位，仍可能引用已對應的 `db-context`。把工作階段留在儲存庫，讓實體接收業務資料。同名但位於其他模組的型別要分開判斷。

[受檢角色與限制](https://github.com/YuChia-Wei/ArchPrecept/blob/main/docs/rust/diagnostics.md#實體與值物件) · [設定與停用規則](https://github.com/YuChia-Wei/ArchPrecept/blob/main/docs/rust/getting-started.md#選取規則與設定嚴重性)

## 對應實作與測試

**.NET 分析器**

- 檢查邏輯見 [AggregateInfrastructureDependencyAnalyzer.cs](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/src/Analyzers/ArchPrecept.Analyzers.Core/AggregateInfrastructureDependencyAnalyzer.cs)、[RoleClassifier.cs](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/src/Analyzers/ArchPrecept.Analyzers.Core/RoleClassifier.cs)、[AnalyzerConfiguration.cs](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/src/Analyzers/ArchPrecept.Analyzers.Core/AnalyzerConfiguration.cs)。
- 測試案例見 [AggregateInfrastructureDependencyAnalyzerTests.cs](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/tests/Analyzers/ArchPrecept.Analyzers.Core.Tests/AggregateInfrastructureDependencyAnalyzerTests.cs)、[OfficialContractDefaultsTests.cs](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/tests/Analyzers/ArchPrecept.Analyzers.Core.Tests/OfficialContractDefaultsTests.cs)、[LocalPredicatePrecisionTests.cs](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/tests/Analyzers/ArchPrecept.Analyzers.Core.Tests/LocalPredicatePrecisionTests.cs)。
- [規則目錄](../../rules/catalog.xml) 中的 `AP-DOMAIN-001` 對應 `APDDD1003`。
- [套件安裝驗證](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/eng/Test-PackageConsumer.ps1)

**Rust 候選版**

[判定邏輯](https://github.com/YuChia-Wei/ArchPrecept/blob/main/src/rust/crates/archprecept-analyzers-core/src/diagnostics.rs) · [測試案例](https://github.com/YuChia-Wei/ArchPrecept/blob/main/src/rust/crates/archprecept-analyzers-core/tests/diagnostics.rs)
