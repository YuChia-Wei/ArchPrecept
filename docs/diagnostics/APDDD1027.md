---
title: "APDDD1027：由 Entity 自己維護成員狀態"
diagnostic_id: APDDD1027
document_version: 0.1
status: draft
lang: zh-TW
canonical_path: docs/diagnostics/APDDD1027.md
---

# APDDD1027：由 Entity 自己維護成員狀態

## 目的與預設嚴重性

當外部程式碼直接改寫 Entity 或 Aggregate 的執行個體欄位或屬性，`APDDD1027` 在寫入目標回報 `warning`。對官方 Entity 與 Aggregate Root 契約預設啟用。

## 適用範圍與觸發條件

Analyzer 以接收物件的編譯期型別辨識 Entity，包括精確映射的自有契約、內建 Entity／Aggregate 契約及其繼承鏈。泛型限制也可提供角色證據。即使成員宣告在一般基底類別，透過已辨識 Entity 寫入時仍受檢查。

直接指派、複合指派、`??=`、`++`、`--` 及解構指派都會檢查。Entity 自身、其衍生類別及這些型別內的巢狀型別可以寫入。Aggregate Root 持有另一個 Entity 時，直接改寫該子實體仍會回報。Repository、Mapper 及測試專案也須遵守既有實例的寫入邊界。

在 `Order` 內透過 `((IEntity)this).State` 寫入時，一般參考轉型保留原物件身分。若參數有 `where T : Order` 的類別限制，也可確認它屬於這個 Entity 的繼承鏈。單憑兩個實體共用的介面，無法取得此豁免。自訂轉型可能傳回另一個物件，也不沿用來源的身分。

## 違規範例

假設 `OrderLine` 已由契約辨識為 Entity，以下 Aggregate Root 直接寫入其數量，會在 `line.Quantity` 回報。

```csharp
public void AddUnits(OrderLine line, int units)
{
    line.Quantity += units;
}
```

## 合規範例

由 `OrderLine` 的行為檢查數量並維護狀態。Aggregate Root 可呼叫 `line.AddUnits(units)`。

```csharp
public void AddUnits(int units)
{
    if (units <= 0) throw new ArgumentOutOfRangeException(nameof(units));
    Quantity = checked(Quantity + units);
}
```

## 修正指引

把合法狀態變更與不變條件放回持有該狀態的型別。檢查外部呼叫點是否應使用既有 Entity 方法，並縮小欄位或 setter 的可見性。

## 已知限制與例外

物件建立時，初始化器直接指定新實例成員的部分由 APDDD1028 處理。停用 APDDD1028 後，APDDD1027 仍會檢查初始化器右側對其他 Entity 的寫入，例如 `new Row { Count = ++line.Quantity }`。對既有子實體使用 `new Row { Line = { Quantity = 3 } }` 也會在內層指派處回報。 [Entity 初始化器](APDDD1028.md)

檢查範圍限於有編譯期 Entity 證據的接收物件。一般基底或介面若未帶此證據，Analyzer 無法從執行期型別推知 Entity 身分。陣列元素寫入、集合方法、`ref` 別名、反射、`dynamic` 成員查找及 `with` 複製時的成員設定不在這項直接寫入檢查內。Generated code 也略過。

## 設定與 Suppression

自有契約可以 `profiles="ddd"` 或 `<Rule id="APDDD1027" enabled="true" />` 選用。已啟用的規則可以 `.editorconfig` 設定嚴重性。若特定寫入經專案核准，可用成對的 `#pragma warning disable APDDD1027` 與 `#pragma warning restore APDDD1027` 限縮例外範圍。 [Analyzer 設定](../product/analyzer-policy.md)

## 對應實作與測試

`EntityWriteAnalyzer` 分析寫入目標與接收物件。`EntityWriteAnalyzerTests` 涵蓋繼承成員、泛型限制、解構、Aggregate 修改子實體、內部寫入及初始化器的責任範圍。 [規則目錄](../../rules/catalog.xml)
