---
title: "APDDD1018：ValueObject 不得包含可變狀態"
diagnostic_id: APDDD1018
document_version: 0.5
status: draft
lang: zh-TW
canonical_path: docs/diagnostics/APDDD1018.md
---

# APDDD1018：ValueObject 不得包含可變狀態

[.NET 的觸發條件與範例](#適用範圍與觸發條件) · [Rust 0.1.0 候選版（部分支援）](#rust-的判定與限制)

## 目的與預設嚴重性

把 `Price.Amount` 的 setter 改成 `private`，外部程式就不能直接改價格了。為什麼還會看到 `APDDD1018`？

因為 `Price` 自己的方法仍然可以改寫金額。這條規則檢查值物件建立後，執行個體的狀態是否還能改變。採用 ArchPrecept 的值物件契約時預設啟用，預設嚴重性是警告（`warning`）。

## 設計理由與取捨

假設兩筆訂單共用同一個 `Price` 實例。調整其中一筆訂單的價格時，如果直接修改這個實例，另一筆訂單讀到的金額也會跟著變。依照 [Evans 對值語意與不變性的說明](../product/methodology-references.md#s1)，ArchPrecept 也會檢查 `private set` 與 `protected set`。

改用新的 `Price` 取代原本的價格，就能只更新其中一筆訂單。採用這種寫法時，也要考慮如何從資料庫或序列化資料重建值物件。更多取捨見[領域值政策](../product/rule-design-rationale.md#domain)。

## 適用範圍與觸發條件

分析器會辨識實作 `ArchPrecept.Contracts.Domain.IValueObject` 或繼承 `ArchPrecept.Contracts.Domain.ValueObject` 的型別。若使用自己的介面或基底類別，請在設定檔中明確對應值物件角色，再透過 `ddd` 規則組或個別規則啟用檢查。只取相同的名稱並不會生效。

一般 setter、未宣告為 `readonly` 的欄位、陣列與已知可變集合都會觸發診斷。可以使用 `init`，但分析器仍會檢查屬性的型別。繼承的成員也在檢查範圍內，已在辨識出的原始基底類別回報的成員不會在衍生類別重複回報。

同時符合多種角色時，請核對[分析器採用的辨識順序](../product/analyzer-policy.md)。

## 違規範例

```csharp
using ArchPrecept.Contracts.Domain;
public sealed class Price : IValueObject
{
    public decimal Amount { get; private set; }
}
```

## 合規範例

```csharp
using ArchPrecept.Contracts.Domain;
public readonly record struct Price(decimal Amount) : IValueObject;
```

## 修正指引

上例改由建構子提供金額，移除了 `private set`。也可以用 `init` 初始化金額，或把欄位宣告為 `readonly`。若成員是集合，還要檢查集合與元素的型別。即使 `List<T>` 屬性只有 getter，呼叫端仍然可以用 `Add` 加入項目。

## 已知限制與例外

即使使用 `record` 或唯讀集合介面，底層的資料仍可能改變。分析器會繼續檢查已知不可變集合的元素，但無法保證整個物件及其成員都不可變。

遇到 `object`、`dynamic`、無法判定的外部組件參考型別、未加條件約束的泛型、循環參考，或檢查深度達到 16 層上限時，會以 `APDDD0002` 回報未評估。檢查範圍限於執行個體的成員宣告，排除產生的程式碼、靜態成員、方法的副作用、反射，以及執行時透過其他參考修改同一個物件的行為。

## 設定與 Suppression

```xml
<ArchPrecept version="1" profiles="ddd" namingConventions="false">
  <Rule id="APDDD1018" severity="error" />
</ArchPrecept>
```

把設定檔列入 `AdditionalFiles`。這個例子會選用 `ddd` 並將 `APDDD1018` 提高為錯誤。編譯器仍會套用適用的 `dotnet_diagnostic.APDDD1018.severity`。若要停用這條規則，可指定 `<Rule id="APDDD1018" enabled="false" />`。只保留局部例外時，請[限定抑制範圍](README.md#調整嚴重性與局部抑制)並註明原因。

## Rust 的判定與限制

`pub struct Amount(pub u32)` 讓呼叫端直接改寫金額。可改為 `pub struct Amount(u32)`，透過建構操作產生新值。私有欄位若含 `Cell` 等已知內部可變型別，仍可能命中。

[受檢角色與限制](https://github.com/YuChia-Wei/ArchPrecept/blob/main/docs/rust/diagnostics.md#實體與值物件) · [設定與停用規則](https://github.com/YuChia-Wei/ArchPrecept/blob/main/docs/rust/getting-started.md#選取規則與設定嚴重性)

## 對應實作與測試

**.NET 分析器**

- [共用規則目錄](../../rules/catalog.xml) 中的 `AP-VALUEOBJECT-001` 對應 `APDDD1018`。
- 檢查邏輯見 [ValueObjectAnalyzer.cs](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/src/Analyzers/ArchPrecept.Analyzers.Core/ValueObjectAnalyzer.cs) 和 [RoleClassifier.cs](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/src/Analyzers/ArchPrecept.Analyzers.Core/RoleClassifier.cs)。
- 測試案例見 [ValueObjectAnalyzerTests.cs](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/tests/Analyzers/ArchPrecept.Analyzers.Core.Tests/ValueObjectAnalyzerTests.cs) 和 [RoleClassifierTests.cs](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/tests/Analyzers/ArchPrecept.Analyzers.Core.Tests/RoleClassifierTests.cs)。
- [說明連結驗證](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/tests/Analyzers/ArchPrecept.Analyzers.Core.Tests/DiagnosticDocumentationCoverageTests.cs) · [套件安裝驗收](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/eng/Test-PackageConsumer.ps1)

**Rust 候選版**

[判定邏輯](https://github.com/YuChia-Wei/ArchPrecept/blob/main/src/rust/crates/archprecept-analyzers-core/src/model.rs) · [測試案例](https://github.com/YuChia-Wei/ArchPrecept/blob/main/src/rust/crates/archprecept-analyzers-core/tests/model.rs)
