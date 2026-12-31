---
title: "APDDD1009：事件溯源 Aggregate 的狀態應透過事件轉換變更"
diagnostic_id: "APDDD1009"
document_version: 0.6
status: "draft"
lang: "zh-TW"
canonical_path: "docs/diagnostics/APDDD1009.md"
---

# APDDD1009：事件溯源 Aggregate 的狀態應透過事件轉換變更

[.NET 的觸發條件與範例](#適用範圍與觸發條件) · [Rust 0.1.0 候選版（部分支援）](#rust-的判定與限制)

## 目的與預設嚴重性

執行 `Confirm()` 後，訂單顯示已確認。把同一筆訂單從事件歷史重建，卻又變成未確認。少了什麼？

如果命令只做了 `IsConfirmed = true`，重播時就沒有「訂單已確認」這筆事件可以套用。這條規則會指出事件轉換方法以外直接改寫聚合根狀態的位置。

預設為警告（`warning`）。繼承 ArchPrecept 的 `EsAggregateRoot<TId>` 時預設啟用。自訂事件溯源契約可選用 `legacy`、`event-sourcing` 或個別啟用。

## 設計理由與取捨

新事件與歷史事件共用同一段轉換邏輯，才有辦法比較即時執行與重播的結果。採用這種設計也要處理事件格式演進、重播和儲存確認。一般聚合根無須因此改用事件溯源。[事件溯源的設計取捨](../product/rule-design-rationale.md#domain)

## 適用範圍與觸發條件

分析器檢查 `event-sourced-aggregate` 角色的方法，找出對目前實例欄位或屬性的直接指派、複合指派（含 `>>>=` 和 `??=`）、遞增與遞減。明寫 `this`、省略 `this` 或透過 `base` 存取繼承成員都會檢查。

**哪些方法可以直接改寫狀態？**

分析器會沿著覆寫關係確認 `When` 來自內建或明確對應的事件溯源根型別。該契約必須宣告可覆寫的執行個體方法 `void When(TEvent)`，只有一個按值傳入的參數。直接覆寫或經過中間基底類別覆寫都適用。僅靠命名慣例可讓型別受到檢查，卻無法讓同名方法取得這項例外。

`IESAggregateRoot<TId>` 提供儲存端需要的讀取與確認能力，繼承了一般聚合根契約，沒有宣告 `When`。若自行實作此介面，請將實際宣告轉換方法的基底類別對應到 `event-sourced-aggregate`，並啟用本規則。詳見[事件溯源契約](../product/event-sourcing-contract.md)。

## 違規範例

雖然 `When` 已經知道如何套用確認事件，`Confirm()` 卻直接修改屬性，沒有留下待儲存的事件。

```csharp
using System;
using ArchPrecept.Contracts.Domain;
using ArchPrecept.Contracts.Domain.EventSourcing;

public sealed record OrderConfirmed(Guid EventId, DateTime OccurredOn) : IDomainEvent;

public sealed class Order(int id) : EsAggregateRoot<int>(id)
{
    public bool IsConfirmed { get; private set; }

    public void Confirm() => IsConfirmed = true;

    protected override void When(IDomainEvent change)
    {
        if (change is OrderConfirmed)
            IsConfirmed = true;
        else
            throw new ArgumentException("無法辨識的訂單事件。", nameof(change));
    }
}
```

## 合規範例

讓呼叫端提供事件識別碼和發生時間。`Confirm()` 透過 `Apply` 套用事件，狀態變更集中在真正覆寫的 `When`。

```csharp
using System;
using ArchPrecept.Contracts.Domain;
using ArchPrecept.Contracts.Domain.EventSourcing;

public sealed record OrderConfirmed(Guid EventId, DateTime OccurredOn) : IDomainEvent;

public sealed class Order(int id) : EsAggregateRoot<int>(id)
{
    public bool IsConfirmed { get; private set; }

    public void Confirm(Guid eventId, DateTime occurredOn) =>
        Apply(new OrderConfirmed(eventId, occurredOn));

    protected override void When(IDomainEvent change)
    {
        if (change is OrderConfirmed)
            IsConfirmed = true;
        else
            throw new ArgumentException("無法辨識的訂單事件。", nameof(change));
    }
}
```

## 修正指引

找出每次直接寫入所代表的事實，建立能重現這次變更的領域事件。使用 `EsAggregateRoot<TId>` 時，由命令呼叫 `Apply`。它會先呼叫 `When`，成功後才將事件加入待提交集合。重播歷史則透過 `LoadFromHistory` 呼叫 `When`，不應因此新增待提交事件。

若使用自己的契約，可以在[設定檔](../product/analyzer-policy.md)指定基底類別的完整型別名稱和組件，不必改用 ArchPrecept 的基底類別。

## 已知限制與例外

把一般輔助方法改名成 `When`、新增多載或隱藏基底方法，都不會自動取得例外。`When` 內的匿名函式和區域函式會分開檢查。即使輔助方法只被 `When` 呼叫，其中直接改寫自身狀態的程式碼仍會收到診斷。

建構子、方法外的初始化器、其他實例、靜態成員、集合的 `Add` 操作、反射與動態呼叫，都不屬於這項直接寫入檢查。分析器也不追蹤其他方法的間接副作用。

請另外測試重播結果、事件附加和儲存失敗時的處理。`MarkChangesAsCommitted` 只核對本機版本並清除待提交事件，無法證明外部儲存已成功或交易具備原子性。

## 設定與 Suppression

在[分析器設定檔](../product/analyzer-policy.md)選用 `legacy` 或 `event-sourcing`，或以 `<Rule id="APDDD1009" enabled="true" />` 單獨啟用這條規則。

規則啟用後，可在 `.editorconfig` 的 `[*.cs]` 區段設定 `dotnet_diagnostic.APDDD1009.severity`。若只需略過一段程式碼，請依[局部抑制範例](README.md#調整嚴重性與局部抑制)限定範圍並註明原因。

## Rust 的判定與限制

將 `Account` 對應為 `event-sourced-aggregate`，把自訂轉換 trait 對應為 `event-state`。把 `reset` 裡的直接指派移到該 trait 的單一事件參數 `when`。一般同名方法裡的 `self.balance += value` 仍會命中。

[受檢角色與限制](https://github.com/YuChia-Wei/ArchPrecept/blob/main/docs/rust/diagnostics.md#實體與值物件) · [設定與停用規則](https://github.com/YuChia-Wei/ArchPrecept/blob/main/docs/rust/getting-started.md#選取規則與設定嚴重性)

## 對應實作與測試

**.NET 分析器**

- 檢查邏輯見 [EventSourcedAggregateMutationAnalyzer.cs](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/src/Analyzers/ArchPrecept.Analyzers.Core/EventSourcedAggregateMutationAnalyzer.cs)、[RoleClassifier.cs](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/src/Analyzers/ArchPrecept.Analyzers.Core/RoleClassifier.cs)、[AnalyzerConfiguration.cs](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/src/Analyzers/ArchPrecept.Analyzers.Core/AnalyzerConfiguration.cs)。
- 測試案例見 [EventSourcedAggregateMutationAnalyzerTests.cs](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/tests/Analyzers/ArchPrecept.Analyzers.Core.Tests/EventSourcedAggregateMutationAnalyzerTests.cs)、[OfficialContractDefaultsTests.cs](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/tests/Analyzers/ArchPrecept.Analyzers.Core.Tests/OfficialContractDefaultsTests.cs)、[LocalPredicatePrecisionTests.cs](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/tests/Analyzers/ArchPrecept.Analyzers.Core.Tests/LocalPredicatePrecisionTests.cs)。
- [規則目錄](../../rules/catalog.xml) 中的 `AP-EVENTSOURCING-001` 對應 `APDDD1009`。
- [套件安裝驗證](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/eng/Test-PackageConsumer.ps1)

**Rust 候選版**

[判定邏輯](https://github.com/YuChia-Wei/ArchPrecept/blob/main/src/rust/crates/archprecept-analyzers-core/src/mutation.rs) · [測試案例](https://github.com/YuChia-Wei/ArchPrecept/blob/main/src/rust/crates/archprecept-analyzers-core/tests/mutation.rs)
