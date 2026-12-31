---
title: "APDDD1025：Entity 應封裝一般 setter"
diagnostic_id: APDDD1025
document_version: 0.2
status: draft
lang: zh-TW
canonical_path: docs/diagnostics/APDDD1025.md
---

# APDDD1025：Entity 應封裝一般 setter

[.NET 的觸發條件與範例](#適用範圍與觸發條件) · [Rust 0.1.0 候選版（部分支援）](#rust-的判定與限制)

## 目的與預設嚴重性

把 `Order.IsCancelled` 改成 `internal set` 之後，其他組件就不能直接取消訂單了。為什麼還會收到警告？

同一個組件裡的其他類別仍能寫入 `order.IsCancelled = true`，跳過 `Cancel()` 裡的檢查。

預設為警告（`warning`）。採用 ArchPrecept 的實體或聚合根契約時預設啟用。使用自訂契約時，需明確設定 `entity` 或 `aggregate` 角色，再啟用這條規則。

## 設計理由與取捨

如果已出貨的訂單不能取消，把判斷寫在 `Cancel()` 裡，呼叫端就能共用這項限制。這也表示匯入舊訂單或從資料庫重建物件時，得另外安排初始化方式。[實體的封裝設計](../product/rule-design-rationale.md#domain)

## 適用範圍與觸發條件

檢查已辨識為實體或聚合根的類別、結構與記錄型別（`record`）。只要執行個體屬性或索引子的寫入存取子（`set`）符合以下任一條件，就會回報。

- 宣告為 `public`。
- 宣告為 `internal` 或 `protected internal`，而實體所在的組件可以使用這項內部存取權。這包含基底組件透過 `InternalsVisibleTo` 開放存取的情況。

繼承的屬性也會檢查。能取得原始碼時，通常會標示成員宣告。若只能從參考組件得知該成員，則會標示實體宣告。

## 違規範例

在宣告 `Order` 的組件中，任何能取得這筆訂單的程式碼都能直接更改取消狀態。

```csharp
using ArchPrecept.Contracts.Domain;

public sealed class Order(int id) : IDomainEntity<int>
{
    public int Id { get; } = id;
    public bool IsCancelled { get; internal set; }
}
```

## 合規範例

讓呼叫端透過 `Cancel()` 取消訂單，並由訂單檢查是否已出貨。

```csharp
using System;
using ArchPrecept.Contracts.Domain;

public sealed class Order(int id, bool shipped) : IDomainEntity<int>
{
    public int Id { get; } = id;
    public bool IsCancelled { get; private set; }

    public void Cancel()
    {
        if (shipped)
            throw new InvalidOperationException("訂單已出貨，無法取消。");

        IsCancelled = true;
    }
}
```

## 修正指引

查出哪些地方會改寫屬性，再依意圖改成具名操作，例如取消訂單或確認出貨。建立物件時就能決定的值，可以交給建構子或 `init` 設定。

## 已知限制與例外

`init`、`private set`、`protected set` 和 `private protected set` 不會觸發這條規則。若跨組件繼承後只剩衍生類別能使用 `protected internal set`，也不會回報。

檢查限於存取子，略過靜態成員與工具產生的程式碼。方法有沒有正確執行取消條件，仍須驗證實際行為。沒有寫入存取子的集合仍可能讓人修改內容，請參考 [APDDD1026](APDDD1026.md)。

## 設定與 Suppression

在[分析器設定檔](../product/analyzer-policy.md)選用 `ddd` 規則組，或以 `<Rule id="APDDD1025" enabled="true" />` 單獨啟用這條規則。

規則啟用後，可在 `.editorconfig` 的 `[*.cs]` 區段設定 `dotnet_diagnostic.APDDD1025.severity`。若只需略過一段程式碼，請依[局部抑制範例](README.md#調整嚴重性與局部抑制)限定範圍並註明原因。

## Rust 的判定與限制

外部可見的 `Order` 如果宣告 `pub id: u64`，呼叫端就能直接寫入欄位。改用私有欄位並提供讀取方法。只要已暴露寫入能力就會回報，不要求已有寫入呼叫。

[受檢角色與限制](https://github.com/YuChia-Wei/ArchPrecept/blob/main/docs/rust/diagnostics.md#實體與值物件) · [設定與停用規則](https://github.com/YuChia-Wei/ArchPrecept/blob/main/docs/rust/getting-started.md#選取規則與設定嚴重性)

## 對應實作與測試

**.NET 分析器**

- 檢查邏輯見 [EntityEncapsulationAnalyzer.cs](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/src/Analyzers/ArchPrecept.Analyzers.Core/EntityEncapsulationAnalyzer.cs)、[EntityRuleFacts.cs](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/src/Analyzers/ArchPrecept.Analyzers.Core/EntityRuleFacts.cs)。
- 測試案例見 [EntityEncapsulationAnalyzerTests.cs](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/tests/Analyzers/ArchPrecept.Analyzers.Core.Tests/EntityEncapsulationAnalyzerTests.cs)、[OfficialContractDefaultsTests.cs](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/tests/Analyzers/ArchPrecept.Analyzers.Core.Tests/OfficialContractDefaultsTests.cs)。
- [規則目錄](../../rules/catalog.xml) 中的 `AP-ENTITY-001` 對應 `APDDD1025`。
- [套件安裝驗證](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/eng/Test-PackageConsumer.ps1)

**Rust 候選版**

[判定邏輯](https://github.com/YuChia-Wei/ArchPrecept/blob/main/src/rust/crates/archprecept-analyzers-core/src/model.rs) · [測試案例](https://github.com/YuChia-Wei/ArchPrecept/blob/main/src/rust/crates/archprecept-analyzers-core/tests/model.rs)
