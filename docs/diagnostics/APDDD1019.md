---
title: "APDDD1019：ValueObject 不得參考 Entity"
diagnostic_id: APDDD1019
document_version: 0.5
status: draft
lang: zh-TW
canonical_path: docs/diagnostics/APDDD1019.md
---

# APDDD1019：ValueObject 不得參考 Entity

[.NET 的觸發條件與範例](#適用範圍與觸發條件) · [Rust 0.1.0 候選版（部分支援）](#rust-的判定與限制)

## 目的與預設嚴重性

把訂單放進唯讀的 `OrderReference`，就能保留當時的訂單資料嗎？

如果成員保存的是同一個 `Order` 實例，訂單取消後，從 `OrderReference` 讀到的狀態也會變。這條規則會找出值物件中直接或間接持有的實體參考。

預設為警告（`warning`）。採用 ArchPrecept 的值物件契約時預設啟用，可與[可變狀態檢查](APDDD1018.md)分開調整。

## 設計理由與取捨

依[領域驅動設計的值語意](../product/methodology-references.md#s1)，判斷兩個值物件是否相等時，應該看它們表達的值。ArchPrecept 進一步限制值物件持有實體或聚合根，以免這個值受另一個物件的生命週期影響。

若只保留訂單識別碼，日後要知道最新狀態就得再查一次。若要保留當時的金額，則須決定何時建立快照、保存哪些欄位。這是本產品採用的[領域值政策](../product/rule-design-rationale.md#domain)。

## 適用範圍與觸發條件

值物件與實體兩端都要有內建契約或明確的角色設定。分析器從執行個體屬性和欄位開始檢查，包含私用、唯讀及繼承的成員。即使只提供 `get` 或 `init`，也會繼續檢查成員型別。

遇到陣列、元組、可為空值的型別或已知集合時，會檢查元素、索引鍵和值。泛型參數的條件約束若已能辨識出實體，也會回報。對於能讀取原始碼的自訂包裝型別，會沿著實際宣告的成員尋找，並在診斷中指出路徑。

## 違規範例

`OrderReference.Order` 保存整筆訂單，即使不重新指派這個屬性，也讀得到後續的變更。此例還會收到 [APDDD1018](APDDD1018.md)，因為 `IsCancelled` 有一般的寫入存取子。即使把訂單改成只能讀取，值物件持有實體的問題仍然存在。

```csharp
using ArchPrecept.Contracts.Domain;

public sealed class Order(int id) : IDomainEntity<int>
{
    public int Id { get; } = id;
    public bool IsCancelled { get; private set; }

    public void Cancel() => IsCancelled = true;
}

public sealed record OrderReference(Order Order) : IValueObject;
```

## 合規範例

只需要辨識訂單時，保留識別碼即可。若用途是保存當時的狀態，可以另外建立快照。

```csharp
using ArchPrecept.Contracts.Domain;

public readonly record struct OrderReference(int OrderId) : IValueObject;
public sealed record OrderSnapshot(int OrderId, bool IsCancelled) : IValueObject;
```

## 修正指引

依診斷中的路徑找到保存實體的成員，再依使用目的改存識別碼或快照。即使把 `Order` 放進不可變集合，集合內的每筆訂單仍是實體，也要一併處理。

## 已知限制與例外

只檢查宣告的狀態。方法收到的參數、反射、執行時的物件關係、靜態成員及工具產生的程式碼都不在範圍內。型別名稱含有 `Entity` 或 `Snapshot`，也無法單憑名稱判斷它保存了什麼。

只有外部組件資訊的未知包裝型別，即使帶有 `Order` 型別引數，也可能根本沒保存訂單。遇到這種情況、`object`、`dynamic`、無法判定的泛型參數、循環參考或達到 16 層檢查上限時，分析器會透過 [APDDD0002](APDDD0002.md) 說明未評估的原因。

## 設定與 Suppression

自訂契約請在[設定檔](../product/analyzer-policy.md)中分別指定 `value-object` 與 `entity` 或 `aggregate` 角色，再選用 `ddd` 規則組或單獨啟用 `APDDD1019`。下例將持有實體的診斷調高為錯誤。

```xml
<ArchPrecept version="1" profiles="ddd">
  <Rule id="APDDD1019" severity="error" />
</ArchPrecept>
```

規則啟用後，可在 `.editorconfig` 的 `[*.cs]` 區段設定 `dotnet_diagnostic.APDDD1019.severity`。若只需略過一段程式碼，請依[局部抑制範例](README.md#調整嚴重性與局部抑制)限定範圍並註明原因。

## Rust 的判定與限制

`Snapshot(Option<Order>)` 在 `Snapshot` 為 `value-object`、`Order` 為已辨識的實體時會命中。若只需要關聯，改存 `OrderId`。型別分析無法穿透任意自訂容器。

[受檢角色與限制](https://github.com/YuChia-Wei/ArchPrecept/blob/main/docs/rust/diagnostics.md#實體與值物件) · [設定與停用規則](https://github.com/YuChia-Wei/ArchPrecept/blob/main/docs/rust/getting-started.md#選取規則與設定嚴重性)

## 對應實作與測試

**.NET 分析器**

- 檢查邏輯見 [ValueObjectAnalyzer.cs](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/src/Analyzers/ArchPrecept.Analyzers.Core/ValueObjectAnalyzer.cs)、[RoleClassifier.cs](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/src/Analyzers/ArchPrecept.Analyzers.Core/RoleClassifier.cs)、[CollectionTypeFacts.cs](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/src/Analyzers/ArchPrecept.Analyzers.Core/CollectionTypeFacts.cs)。
- 測試案例見 [ValueObjectAnalyzerTests.cs](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/tests/Analyzers/ArchPrecept.Analyzers.Core.Tests/ValueObjectAnalyzerTests.cs)、[OfficialContractDefaultsTests.cs](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/tests/Analyzers/ArchPrecept.Analyzers.Core.Tests/OfficialContractDefaultsTests.cs)。
- [規則目錄](../../rules/catalog.xml) 中的 `AP-VALUEOBJECT-002` 對應 `APDDD1019`。
- [套件安裝驗證](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/eng/Test-PackageConsumer.ps1)

**Rust 候選版**

[判定邏輯](https://github.com/YuChia-Wei/ArchPrecept/blob/main/src/rust/crates/archprecept-analyzers-core/src/model.rs) · [測試案例](https://github.com/YuChia-Wei/ArchPrecept/blob/main/src/rust/crates/archprecept-analyzers-core/tests/model.rs)
