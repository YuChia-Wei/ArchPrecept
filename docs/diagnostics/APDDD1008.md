---
title: "APDDD1008：Mapper 不應相依應用或持久化服務"
diagnostic_id: "APDDD1008"
document_version: 0.6
status: "draft"
lang: "zh-TW"
canonical_path: "docs/diagnostics/APDDD1008.md"
---

# APDDD1008：Mapper 不應相依應用或持久化服務

[.NET 的觸發條件與範例](#適用範圍與觸發條件) · [Rust 0.1.0 候選版（部分支援）](#rust-的判定與限制)

## 目的與預設嚴重性

為了在訂單摘要上顯示客戶姓名，能不能直接在 `OrderMapper` 裡查詢客戶資料？

呼叫端看起來只是把訂單轉成摘要，實際上每轉換一筆訂單就會再執行一次查詢。這條規則會指出讓對應器依賴應用流程或儲存庫的型別參考。

`legacy` 和 `core` 規則組都會啟用這條規則，預設嚴重性為警告（`warning`）。

## 設計理由與取捨

在呼叫端先取得資料，就能決定要一次讀取整批客戶，還是使用已經載入的結果。對應器只負責完成欄位轉換，代價是呼叫端必須準備好所需資料，並處理查無客戶等情況。

這裡的 `mapper` 指[純物件對應器](../product/rule-design-rationale.md#mapper)。負責在資料庫和物件之間搬移資料的 Data Mapper 具有持久化責任，請依它的實際用途指定角色。

## 適用範圍與觸發條件

分析器檢查 `mapper` 類別、結構及記錄型別中可解析的型別語法。只要引用了儲存庫（`repository`）、使用案例（`use-case`）或處理常式（`handler`），就可能在各個引用位置收到診斷。

即使只是宣告參數，尚未執行查詢，也會檢查。巢狀型別依自身角色另外判斷。下例使用 `legacy` 預設命名慣例辨識 `OrderMapper` 和 `ICustomerRepository`。

## 違規範例

`ToSummary` 接收儲存庫，再自行讀取姓名。把類別改成 `static` 也無法消除這項相依。

```csharp
public sealed record Order(int Id, int CustomerId);
public sealed record OrderSummary(int Id, string CustomerName);

public interface ICustomerRepository
{
    string GetName(int customerId);
}

public static class OrderMapper
{
    public static OrderSummary ToSummary(Order order, ICustomerRepository customers) =>
        new(order.Id, customers.GetName(order.CustomerId));
}
```

## 合規範例

讓呼叫端準備好客戶姓名，再交給對應器。

```csharp
public sealed record Order(int Id, int CustomerId);
public sealed record OrderSummary(int Id, string CustomerName);

public static class OrderMapper
{
    public static OrderSummary ToSummary(Order order, string customerName) =>
        new(order.Id, customerName);
}
```

## 修正指引

沿著診斷位置找出轉換真正需要的值，把儲存庫查詢、命令派送與使用案例呼叫移到負責安排流程的程式碼。若只是多宣告了一個沒用到的相依參數，移除該參數和呼叫端多傳的引數即可。

## 已知限制與例外

只檢查已辨識的三種角色。未登錄的外部服務、反射、動態呼叫、其他方法的間接副作用和靜態可變狀態都可能無法辨識。工具產生的程式碼會略過。

若停用命名慣例，兩個簡短名稱相同的型別不會因此共用角色。請先排除型別解析錯誤，再透過 [APDDD0002](APDDD0002.md) 核對辨識結果。類別本身是否為靜態則見 [APDDD1007](APDDD1007.md)。

## 設定與 Suppression

在[分析器設定檔](../product/analyzer-policy.md)選用 `legacy` 或 `core`，或以 `<Rule id="APDDD1008" enabled="true" />` 單獨啟用這條規則。

規則啟用後，可在 `.editorconfig` 的 `[*.cs]` 區段設定 `dotnet_diagnostic.APDDD1008.severity`。若只需略過一段程式碼，請依[局部抑制範例](README.md#調整嚴重性與局部抑制)限定範圍並註明原因。

## Rust 的判定與限制

`mapper` 可以對應函式。若 `View` 持有 `Box<dyn Repository>` 且已對應 `repository`，先在使用案例取得資料，再把資料傳給轉換函式。分析器只看已知的相依，無法證明函式沒有其他副作用。

[受檢角色與限制](https://github.com/YuChia-Wei/ArchPrecept/blob/main/docs/rust/diagnostics.md#應用操作儲存與轉換) · [設定與停用規則](https://github.com/YuChia-Wei/ArchPrecept/blob/main/docs/rust/getting-started.md#選取規則與設定嚴重性)

## 對應實作與測試

**.NET 分析器**

- 檢查邏輯見 [MapperComplianceAnalyzer.cs](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/src/Analyzers/ArchPrecept.Analyzers.Core/MapperComplianceAnalyzer.cs)、[RoleClassifier.cs](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/src/Analyzers/ArchPrecept.Analyzers.Core/RoleClassifier.cs)、[AnalyzerConfiguration.cs](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/src/Analyzers/ArchPrecept.Analyzers.Core/AnalyzerConfiguration.cs)。
- 測試案例見 [MapperComplianceAnalyzerTests.cs](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/tests/Analyzers/ArchPrecept.Analyzers.Core.Tests/MapperComplianceAnalyzerTests.cs)、[LocalPredicatePrecisionTests.cs](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/tests/Analyzers/ArchPrecept.Analyzers.Core.Tests/LocalPredicatePrecisionTests.cs)。
- [規則目錄](../../rules/catalog.xml) 中的 `AP-MAPPER-002` 對應 `APDDD1008`。
- [套件安裝驗證](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/eng/Test-PackageConsumer.ps1)

**Rust 候選版**

[判定邏輯](https://github.com/YuChia-Wei/ArchPrecept/blob/main/src/rust/crates/archprecept-analyzers-core/src/diagnostics.rs) · [測試案例](https://github.com/YuChia-Wei/ArchPrecept/blob/main/src/rust/crates/archprecept-analyzers-core/tests/diagnostics.rs)
