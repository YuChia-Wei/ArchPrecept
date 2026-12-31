---
title: "APDDD1027：由 Entity 自己維護成員狀態"
diagnostic_id: APDDD1027
document_version: 0.2
status: draft
lang: zh-TW
canonical_path: docs/diagnostics/APDDD1027.md
---

# APDDD1027：由 Entity 自己維護成員狀態

[.NET 的觸發條件與範例](#適用範圍與觸發條件) · [Rust 0.1.0 候選版（部分支援）](#rust-的判定與限制)

## 目的與預設嚴重性

訂單是聚合根，可以直接改寫明細的數量嗎？

執行 `line.Quantity += units` 時，被改寫的是 `OrderLine`。即使這行程式碼寫在 `Order` 裡，對 `OrderLine` 來說仍是外部寫入。這條規則會標出實際被改寫的成員。

預設為警告（`warning`）。採用 ArchPrecept 的實體或聚合根契約時預設啟用。使用自訂契約時，需明確設定 `entity` 或 `aggregate` 角色，再啟用這條規則。

## 設計理由與取捨

如果增加數量前必須檢查件數是否大於零，將檢查與狀態變更一起放在訂單明細中，呼叫端就不必各自維護一份判斷。聚合根仍可決定訂單是否允許修改，再請明細執行這次變更。[領域模型的責任分工](../product/rule-design-rationale.md#domain)

## 適用範圍與觸發條件

分析器依寫入目標所屬物件的編譯期型別、繼承關係與泛型條件約束辨識實體。直接指派、複合指派、`??=`、`++`、`--` 及解構指派都在範圍內。即使欄位或屬性宣告在一般基底類別，只要透過已辨識的實體寫入，就會檢查。

實體本身、它的衍生類別，以及這些型別內的巢狀型別可以寫入。一般參考轉型仍可追溯原本的物件。若寫入目標是泛型參數，`where T : OrderLine` 這類具體類別約束也能提供判斷依據。單純共用一個實體介面，無法讓兩種實體彼此改寫成員。

## 違規範例

為了看清楚寫入發生的位置，這裡刻意把 `Quantity` 宣告成公開欄位。診斷會標在 `line.Quantity`。

```csharp
using ArchPrecept.Contracts.Domain;

public sealed class OrderLine(int id) : IDomainEntity<int>
{
    public int Id { get; } = id;
    public int Quantity;
}

public sealed class Order(int id) : AggregateRoot<int>(id)
{
    public void AddUnits(OrderLine line, int units) => line.Quantity += units;
}
```

## 合規範例

由明細驗證數量並完成加總。即使未來有其他地方需要加購，也會走過相同的檢查。

```csharp
using System;
using ArchPrecept.Contracts.Domain;

public sealed class OrderLine(int id) : IDomainEntity<int>
{
    public int Id { get; } = id;
    public int Quantity { get; private set; }

    public void AddUnits(int units)
    {
        if (units <= 0)
            throw new ArgumentOutOfRangeException(nameof(units));

        Quantity = checked(Quantity + units);
    }
}

public sealed class Order(int id) : AggregateRoot<int>(id)
{
    public void AddUnits(OrderLine line, int units) => line.AddUnits(units);
}
```

## 修正指引

先確認寫入的是哪一個實體，再找出該型別已有的操作。若沒有合適的方法，就把變更所需的檢查一起移回實體，並縮小欄位或寫入存取子的可見性。儲存庫、資料對應器與測試專案改寫既有實體時，也適用這項限制。

## 已知限制與例外

建立物件時，直接指定新實例成員的操作由 [APDDD1028](APDDD1028.md) 檢查。即使停用該規則，`new Row { Count = ++line.Quantity }` 仍會改寫既有明細。`new Row { Line = { Quantity = 3 } }` 若設定的是既有的明細物件，內層指派也會受檢查。

若只看得到沒有實體角色的一般基底類別或介面，分析器無法推知執行時的型別。自訂轉型可能傳回另一個物件，因此不沿用轉型前的身分。陣列元素、集合方法、`ref` 別名、反射、`dynamic` 成員查找、`with` 複製時直接設定的成員和工具產生的程式碼，都不在這項檢查範圍內。

## 設定與 Suppression

在[分析器設定檔](../product/analyzer-policy.md)選用 `ddd` 規則組，或以 `<Rule id="APDDD1027" enabled="true" />` 單獨啟用這條規則。

規則啟用後，可在 `.editorconfig` 的 `[*.cs]` 區段設定 `dotnet_diagnostic.APDDD1027.severity`。若只需略過一段程式碼，請依[局部抑制範例](README.md#調整嚴重性與局部抑制)限定範圍並註明原因。

## Rust 的判定與限制

外部函式接收 `account: &mut Account` 後直接執行 `account.balance += 1` 會命中。改為呼叫帳戶的入帳方法。檢查限於能確認型別的參數和直接寫入，不追蹤區域變數的所有別名。

[受檢角色與限制](https://github.com/YuChia-Wei/ArchPrecept/blob/main/docs/rust/diagnostics.md#實體與值物件) · [設定與停用規則](https://github.com/YuChia-Wei/ArchPrecept/blob/main/docs/rust/getting-started.md#選取規則與設定嚴重性)

## 對應實作與測試

**.NET 分析器**

- 檢查邏輯見 [EntityWriteAnalyzer.cs](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/src/Analyzers/ArchPrecept.Analyzers.Core/EntityWriteAnalyzer.cs)、[EntityRuleFacts.cs](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/src/Analyzers/ArchPrecept.Analyzers.Core/EntityRuleFacts.cs)。
- 測試案例見 [EntityWriteAnalyzerTests.cs](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/tests/Analyzers/ArchPrecept.Analyzers.Core.Tests/EntityWriteAnalyzerTests.cs)。
- [規則目錄](../../rules/catalog.xml) 中的 `AP-ENTITY-003` 對應 `APDDD1027`。
- [套件安裝驗證](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/eng/Test-PackageConsumer.ps1)

**Rust 候選版**

[判定邏輯](https://github.com/YuChia-Wei/ArchPrecept/blob/main/src/rust/crates/archprecept-analyzers-core/src/mutation.rs) · [測試案例](https://github.com/YuChia-Wei/ArchPrecept/blob/main/src/rust/crates/archprecept-analyzers-core/tests/mutation.rs)
