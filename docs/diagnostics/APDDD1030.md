---
title: "APDDD1030：Entity 持有時鐘相依"
diagnostic_id: APDDD1030
document_version: 0.3
status: draft
lang: zh-TW
canonical_path: docs/diagnostics/APDDD1030.md
---

# APDDD1030：Entity 持有時鐘相依

[.NET 的觸發條件與範例](#適用範圍與觸發條件) · [Rust 0.1.0 候選版（部分支援）](#rust-的判定與限制)

## 目的與預設嚴重性

把時鐘放進 `readonly` 欄位，就能讓優惠的判斷結果固定下來嗎？

`readonly` 只能防止欄位被重新指派。同一個 `TimeProvider` 仍可在不同時刻傳回不同的時間。這條規則會指出實體用來接收、保存或提供時鐘的宣告。

預設為錯誤（`error`）。採用 ArchPrecept 的實體或聚合根契約時預設啟用。使用自訂契約時，需明確設定 `entity` 或 `aggregate` 角色，再啟用這條規則。

## 設計理由與取捨

若優惠建立時就要記住生效時間，保存當時的時間值就夠了。若保存的是時鐘，從資料庫還原優惠時還得取得一個時鐘物件。改存時間值後，建立與還原的流程都可以直接使用業務資料。需要判斷目前是否生效時，呼叫端再提供判斷時間。[領域模型的時間依據](../product/rule-design-rationale.md#domain)

## 適用範圍與觸發條件

分析器檢查實體和聚合根明確宣告的欄位、非索引屬性及建構子參數。只要型別是 `System.TimeProvider`、它的衍生型別，或可由泛型條件約束確認為時鐘，就會在宣告處回報。檢查不要求成員為公開，也不要求實際呼叫時鐘。

以主要建構子參數宣告 `record` 時，參數與自動產生的同名屬性共用一個位置，只回報一次。

## 違規範例

下例的建構子參數與欄位分別宣告了時鐘，因此會看到兩筆診斷。

```csharp
using System;
using ArchPrecept.Contracts.Domain;

public sealed class Offer : IDomainEntity<int>
{
    private readonly TimeProvider clock;
    public int Id { get; }

    public Offer(int id, TimeProvider clock)
    {
        Id = id;
        this.clock = clock;
    }
}
```

即使改成 `public TimeProvider Clock => TimeProvider.System;`，也會在 `Clock` 上回報。這個屬性沒有另外保存時鐘，卻仍提供了時鐘物件。

## 合規範例

如果只需要生效時間，由建構子接收當時的時間值即可。

```csharp
using System;
using ArchPrecept.Contracts.Domain;

public sealed class Offer(int id, DateTimeOffset startsAt) : IDomainEntity<int>
{
    public int Id { get; } = id;
    public DateTimeOffset StartsAt { get; } = startsAt;
}
```

## 修正指引

逐一確認時鐘的用途。建立後就固定的時間，改由建構子接收並存入屬性。每次操作才決定的時間，改由呼叫端傳值給對應的方法。記得一併移除已無用途的時鐘欄位與建構子參數。

## 已知限制與例外

檢查以宣告型別為準，不展開任意泛型容器，也不推測 `object` 內的物件或自訂 `IClock` 的用途。索引子及工具產生的程式碼會略過。方法接收時鐘由 [APDDD1031](APDDD1031.md) 檢查，實際讀取現在時間則由 [APDDD1029](APDDD1029.md) 檢查。

## 設定與 Suppression

在[分析器設定檔](../product/analyzer-policy.md)選用 `ddd` 規則組，或以 `<Rule id="APDDD1030" enabled="true" />` 單獨啟用這條規則。

規則啟用後，可在 `.editorconfig` 的 `[*.cs]` 區段設定 `dotnet_diagnostic.APDDD1030.severity`。若只需略過一段程式碼，請依[局部抑制範例](README.md#調整嚴重性與局部抑制)限定範圍並註明原因。

## Rust 的判定與限制

先把時鐘型別或 trait 指定為 `clock`。`Order` 持有 `Box<dyn Clock>` 或建構操作接收時鐘時，可改成保存建立當下的時間值。`Result<Order, E>` 的成功值會用來辨識建構操作，只有錯誤型別是 `Order` 則不會。

[受檢角色與限制](https://github.com/YuChia-Wei/ArchPrecept/blob/main/docs/rust/diagnostics.md#實體與值物件) · [設定與停用規則](https://github.com/YuChia-Wei/ArchPrecept/blob/main/docs/rust/getting-started.md#選取規則與設定嚴重性)

## 對應實作與測試

**.NET 分析器**

- 檢查邏輯見 [EntityPurityAnalyzer.cs](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/src/Analyzers/ArchPrecept.Analyzers.Core/EntityPurityAnalyzer.cs)、[EntityRuleFacts.cs](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/src/Analyzers/ArchPrecept.Analyzers.Core/EntityRuleFacts.cs)、[KnownSymbols.cs](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/src/Analyzers/ArchPrecept.Analyzers.Core/KnownSymbols.cs)。
- 測試案例見 [EntityPurityAnalyzerTests.cs](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/tests/Analyzers/ArchPrecept.Analyzers.Core.Tests/EntityPurityAnalyzerTests.cs)。
- [規則目錄](../../rules/catalog.xml) 中的 `AP-ENTITY-006` 對應 `APDDD1030`。
- [套件安裝驗證](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/eng/Test-PackageConsumer.ps1)

**Rust 候選版**

[判定邏輯](https://github.com/YuChia-Wei/ArchPrecept/blob/main/src/rust/crates/archprecept-analyzers-core/src/diagnostics.rs) · [測試案例](https://github.com/YuChia-Wei/ArchPrecept/blob/main/src/rust/crates/archprecept-analyzers-core/tests/diagnostics.rs)
