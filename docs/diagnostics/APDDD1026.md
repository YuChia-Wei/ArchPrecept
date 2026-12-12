---
title: "APDDD1026：Entity 應封裝可變集合"
diagnostic_id: APDDD1026
document_version: 0.1
status: draft
lang: zh-TW
canonical_path: docs/diagnostics/APDDD1026.md
---

# APDDD1026：Entity 應封裝可變集合

## 目的與預設嚴重性

Entity 的集合由領域操作維護。公開可變集合會讓呼叫端直接新增、刪除或替換元素，繞過領域驗證。官方 Entity 與 Aggregate Root 契約預設啟用，嚴重性為 Warning。 [領域模型設計理由](../product/rule-design-rationale.md#domain)

## 適用範圍與觸發條件

適用於透過內建契約或精確 `Role` 映射辨識的 Entity 與 Aggregate 類別、結構及 record。公開執行個體欄位與具有公開 getter 的執行個體屬性，宣告型別為陣列或已知可變集合時回報。例子包括 `List<T>`、`ICollection<T>`、`IList<T>`、`IDictionary<TKey, TValue>`、`HashSet<T>`、`ISet<T>` 及其衍生型別或實作。`readonly`、只有 getter 或只有 `init` 仍可暴露可變集合。繼承與具現化後的集合型別也納入檢查。

來源成員的違規定位在成員宣告。繼承自 metadata 或只在具現化型別可確認的違規定位在 Entity 宣告。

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

將可變集合保留在 Entity 內部，透過領域操作維護內容。依呼叫端需求提供唯讀包裝或不可變快照。選擇唯讀包裝時，呼叫端仍可讀到 Entity 後續更新的內容。

## 已知限制與例外

唯讀介面、已知唯讀包裝與不可變集合可通過這項宣告檢查。此規則檢查外露成員的型別表面，集合實際回傳值、轉型、別名、任意自訂 API 與元素的不變性超出範圍。靜態成員與 generated code 排除。一般 setter 由 [APDDD1025](APDDD1025.md) 判斷。

## 設定與 Suppression

自有契約可透過 AdditionalFiles 選用 `ddd` 或以 `<Rule id="APDDD1026" enabled="true" />` 啟用。已啟用規則的嚴重性可在 `.editorconfig` 設定 `dotnet_diagnostic.APDDD1026.severity`。需要例外時，在最小範圍 suppression 並記錄理由。 [設定與優先序](../product/analyzer-policy.md)

## 對應實作與測試

- `EntityEncapsulationAnalyzer.cs`、`CollectionTypeFacts.cs` 與 `EntityEncapsulationAnalyzerTests.cs`。 [規則目錄](../../rules/catalog.xml)
