---
title: "APDDD1026：Entity 應封裝可變集合"
diagnostic_id: APDDD1026
document_version: 0.2
status: draft
lang: zh-TW
canonical_path: docs/diagnostics/APDDD1026.md
---

# APDDD1026：Entity 應封裝可變集合

[.NET 的觸發條件與範例](#適用範圍與觸發條件) · [Rust 0.1.0 候選版（部分支援）](#rust-的判定與限制)

## 目的與預設嚴重性

`Order.ItemIds` 明明只有 `get`，為什麼外部仍然能刪掉所有品項？

`get` 傳回的是 `List<int>`。呼叫端只要執行 `order.ItemIds.Clear()`，就能清空訂單，不需要重新指派屬性。

預設為警告（`warning`）。採用 ArchPrecept 的實體或聚合根契約時預設啟用。使用自訂契約時，需明確設定 `entity` 或 `aggregate` 角色，再啟用這條規則。

## 設計理由與取捨

若訂單不允許重複加入相同品項，只有 `AddItem()` 會檢查重複，公開清單就讓呼叫端有機會繞過檢查。把集合留在實體內部之後，還要依讀取需求選擇提供唯讀檢視，或複製一份當下的資料。[實體的封裝設計](../product/rule-design-rationale.md#domain)

## 適用範圍與觸發條件

分析器檢查實體與聚合根的公開執行個體欄位，以及具有公開讀取存取子的執行個體屬性和索引子。只要宣告型別是陣列或已知可變集合，就會回報。即使欄位標有 `readonly`，或屬性只有 `get` 或 `init`，也會檢查。

常見的型別包括 `List<T>`、`ICollection<T>`、`IList<T>`、`IDictionary<TKey, TValue>`、`HashSet<T>` 和 `ISet<T>`。分析器也會比對繼承關係、實作的介面與泛型條件約束。若基底類別的成員在代入泛型引數後才成為可變集合，或宣告只存在於參考組件中，診斷可能會標在實體宣告上。

## 違規範例

```csharp
using System.Collections.Generic;
using ArchPrecept.Contracts.Domain;

public sealed class Order(int id) : IDomainEntity<int>
{
    public int Id { get; } = id;
    public List<int> ItemIds { get; } = new();
}
```

## 合規範例

把清單留在訂單內，讓 `AddItem()` 負責避免重複加入同一個品項。呼叫端透過 `AsReadOnly()` 取得唯讀檢視。

```csharp
using System.Collections.Generic;
using ArchPrecept.Contracts.Domain;

public sealed class Order(int id) : IDomainEntity<int>
{
    private readonly List<int> itemIds = new();

    public int Id { get; } = id;
    public IReadOnlyList<int> ItemIds => itemIds.AsReadOnly();

    public void AddItem(int itemId)
    {
        if (!itemIds.Contains(itemId))
            itemIds.Add(itemId);
    }
}
```

## 修正指引

先把外部的 `Add`、`Remove` 和 `Clear` 呼叫改成對應的領域操作。若呼叫端需要隨時看到最新內容，可以像範例一樣提供唯讀檢視。若要保留結帳當下的內容，則應建立獨立的快照。

## 已知限制與例外

檢查以公開的宣告型別為準。唯讀介面、已知唯讀包裝與不可變集合可以通過。若實際傳回的是原本的清單，呼叫端仍可能轉型後修改資料。即使容器不可變，元素本身也可能改變。

分析器不追蹤執行時的物件參考，也不推測任意自訂方法能否修改集合。靜態成員與工具產生的程式碼會略過。屬性能否被重新指派，另見 [APDDD1025](APDDD1025.md)。

## 設定與 Suppression

在[分析器設定檔](../product/analyzer-policy.md)選用 `ddd` 規則組，或以 `<Rule id="APDDD1026" enabled="true" />` 單獨啟用這條規則。

規則啟用後，可在 `.editorconfig` 的 `[*.cs]` 區段設定 `dotnet_diagnostic.APDDD1026.severity`。若只需略過一段程式碼，請依[局部抑制範例](README.md#調整嚴重性與局部抑制)限定範圍並註明原因。

## Rust 的判定與限制

公開的 `edit(&mut self) -> &mut Vec<u8>` 會把集合的修改權交給外部。若只需要讀取，改回傳 `&[u8]`。回傳一份獨立持有的 `Vec<u8>` 不屬於這種可變借用。

[受檢角色與限制](https://github.com/YuChia-Wei/ArchPrecept/blob/main/docs/rust/diagnostics.md#實體與值物件) · [設定與停用規則](https://github.com/YuChia-Wei/ArchPrecept/blob/main/docs/rust/getting-started.md#選取規則與設定嚴重性)

## 對應實作與測試

**.NET 分析器**

- 檢查邏輯見 [EntityEncapsulationAnalyzer.cs](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/src/Analyzers/ArchPrecept.Analyzers.Core/EntityEncapsulationAnalyzer.cs)、[EntityRuleFacts.cs](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/src/Analyzers/ArchPrecept.Analyzers.Core/EntityRuleFacts.cs)、[CollectionTypeFacts.cs](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/src/Analyzers/ArchPrecept.Analyzers.Core/CollectionTypeFacts.cs)。
- 測試案例見 [EntityEncapsulationAnalyzerTests.cs](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/tests/Analyzers/ArchPrecept.Analyzers.Core.Tests/EntityEncapsulationAnalyzerTests.cs)、[OfficialContractDefaultsTests.cs](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/tests/Analyzers/ArchPrecept.Analyzers.Core.Tests/OfficialContractDefaultsTests.cs)。
- [規則目錄](../../rules/catalog.xml) 中的 `AP-ENTITY-002` 對應 `APDDD1026`。
- [套件安裝驗證](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/eng/Test-PackageConsumer.ps1)

**Rust 候選版**

[判定邏輯](https://github.com/YuChia-Wei/ArchPrecept/blob/main/src/rust/crates/archprecept-analyzers-core/src/model.rs) · [測試案例](https://github.com/YuChia-Wei/ArchPrecept/blob/main/src/rust/crates/archprecept-analyzers-core/tests/model.rs)
