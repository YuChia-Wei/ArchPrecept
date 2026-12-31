---
title: "APDDD1007：Mapper 應為 static 類別"
diagnostic_id: "APDDD1007"
document_version: 0.6
status: "draft"
lang: "zh-TW"
canonical_path: "docs/diagnostics/APDDD1007.md"
---

# APDDD1007：Mapper 應為 static 類別

[.NET 的觸發條件與範例](#適用範圍與觸發條件) · [Rust 0.1.0 候選版（尚未實作）](#rust-的判定與限制)

## 目的與預設嚴重性

把訂單轉成摘要只要複製兩個欄位，每次都得先建立一個 `OrderMapper` 嗎？

若這個型別的工作只是轉換已經取得的資料，ArchPrecept 希望呼叫端直接使用靜態方法。這條規則檢查的是對應器類別本身的宣告。

`legacy` 和 `framework` 規則組都會啟用這條規則，預設嚴重性為警告（`warning`）。

## 設計理由與取捨

[純物件對應器的設計](../product/rule-design-rationale.md#mapper)採用靜態類別，讓轉換不需要執行個體狀態或建構子注入。代價是無法透過不同的執行個體替換轉換策略。若轉換需要查價、讀取使用者資料或依時區選擇策略，應先釐清由誰取得這些輸入。

要求使用 `static` 是 ArchPrecept 選用的寫法。單一職責原則本身並未限定物件轉換的語法。

## 適用範圍與觸發條件

檢查已辨識為 `mapper` 的類別、結構及記錄型別。只要型別本身沒有宣告為 `static`，就會在型別名稱上回報。即使每個方法都是靜態方法，一般類別仍不符合這項規則。

下例使用預設的 `legacy` 命名慣例，`OrderMapper` 因為名稱以 `Mapper` 結尾而受檢查。若關閉命名慣例，要另外設定對應器角色。

## 違規範例

`ToSummary` 沒有讀取執行個體的資料，呼叫端卻必須先建立 `OrderMapper`。

```csharp
public sealed record Order(int Id, decimal Total);
public sealed record OrderSummary(int Id, decimal Total);

public sealed class OrderMapper
{
    public OrderSummary ToSummary(Order order) => new(order.Id, order.Total);
}
```

## 合規範例

將型別與方法都宣告為 `static`，呼叫端便能直接使用 `OrderMapper.ToSummary(order)`。

```csharp
public sealed record Order(int Id, decimal Total);
public sealed record OrderSummary(int Id, decimal Total);

public static class OrderMapper
{
    public static OrderSummary ToSummary(Order order) => new(order.Id, order.Total);
}
```

## 修正指引

先檢查原有的欄位和建構子參數。把轉換需要的資料改由方法參數傳入，將查詢和策略選擇交給呼叫端。接著才調整類別及方法宣告，並移除建立對應器的程式碼。若元件實際負責資料庫讀寫，應重新確認 `mapper` 角色是否合適。

## 已知限制與例外

分析器不會驗證輸出是否完整、相同輸入是否一定產生相同結果，或方法是否改動共用的靜態狀態。請另外測試金額、空值及巢狀集合等實際轉換結果。

工具產生的程式碼會略過。即使對應器已經是靜態類別，若仍引用儲存庫、使用案例或處理常式，還可能觸發 [APDDD1008](APDDD1008.md)。

## 設定與 Suppression

在[分析器設定檔](../product/analyzer-policy.md)選用 `legacy` 或 `framework`，或以 `<Rule id="APDDD1007" enabled="true" />` 單獨啟用這條規則。

規則啟用後，可在 `.editorconfig` 的 `[*.cs]` 區段設定 `dotnet_diagnostic.APDDD1007.severity`。若只需略過一段程式碼，請依[局部抑制範例](README.md#調整嚴重性與局部抑制)限定範圍並註明原因。

## Rust 的判定與限制

Rust 沒有對應的靜態類別宣告，這條規則尚未實作。可將負責轉換的函式對應為 `mapper`，另用 [APDDD1008](APDDD1008.md) 檢查它引用的型別。

[規則組選到這個編號時如何判讀](https://github.com/YuChia-Wei/ArchPrecept/blob/main/docs/rust/diagnostics.md#尚未涵蓋的行為)

## 對應實作與測試

**.NET 分析器**

- 檢查邏輯見 [MapperComplianceAnalyzer.cs](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/src/Analyzers/ArchPrecept.Analyzers.Core/MapperComplianceAnalyzer.cs)、[RoleClassifier.cs](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/src/Analyzers/ArchPrecept.Analyzers.Core/RoleClassifier.cs)、[AnalyzerConfiguration.cs](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/src/Analyzers/ArchPrecept.Analyzers.Core/AnalyzerConfiguration.cs)。
- 測試案例見 [MapperComplianceAnalyzerTests.cs](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/tests/Analyzers/ArchPrecept.Analyzers.Core.Tests/MapperComplianceAnalyzerTests.cs)、[LocalPredicatePrecisionTests.cs](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/tests/Analyzers/ArchPrecept.Analyzers.Core.Tests/LocalPredicatePrecisionTests.cs)。
- [規則目錄](../../rules/catalog.xml) 中的 `AP-MAPPER-001` 對應 `APDDD1007`。
- [套件安裝驗證](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/eng/Test-PackageConsumer.ps1)
