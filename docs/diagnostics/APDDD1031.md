---
title: "APDDD1031：Entity 方法接收時鐘參數"
diagnostic_id: APDDD1031
document_version: 0.3
status: draft
lang: zh-TW
canonical_path: docs/diagnostics/APDDD1031.md
---

# APDDD1031：Entity 方法接收時鐘參數

[.NET 的觸發條件與範例](#適用範圍與觸發條件) · [Rust 0.1.0 候選版（部分支援）](#rust-的判定與限制)

## 目的與預設嚴重性

把時鐘從建構子移到 `IsExpired(TimeProvider clock)`，實體就沒保存時鐘了。為什麼還有一筆提示？

判斷優惠是否到期只需要一個時間點。方法若接收整個時鐘，呼叫端仍無法從參數看出優惠會在何時取得時間，或會取幾次。

預設為資訊（`info`）。採用 ArchPrecept 的實體或聚合根契約時預設啟用。使用自訂契約時，需明確設定 `entity` 或 `aggregate` 角色，再啟用這條規則。

## 設計理由與取捨

讓方法接收 `DateTimeOffset`，可以明確指定這筆訂單採用的判斷時間。若同一個流程要檢查多筆優惠，呼叫端就能選擇要共用一個時間點，還是逐筆重新取值。這條規則以資訊提示提醒開發者檢視方法需要的輸入。[領域模型的時間依據](../product/rule-design-rationale.md#domain)

## 適用範圍與觸發條件

檢查實體與聚合根自行宣告的一般方法，包含明確介面實作。若參數的型別為 `System.TimeProvider`、它的衍生型別，或有足以辨識時鐘的泛型條件約束，就會在參數宣告處回報。即使方法沒有呼叫該參數，仍會檢查。

## 違規範例

這裡有兩件事值得分開看。`clock` 參數會收到 `APDDD1031` 提示，`clock.GetUtcNow()` 讀取現在時間則會收到 [APDDD1029](APDDD1029.md) 警告。

```csharp
using System;
using ArchPrecept.Contracts.Domain;

public sealed class Offer(int id, DateTimeOffset deadline) : IDomainEntity<int>
{
    public int Id { get; } = id;

    public bool IsExpired(TimeProvider clock) => clock.GetUtcNow() >= deadline;
}
```

## 合規範例

把取值移到呼叫端，讓 `IsExpired` 專心比較兩個時間。

```csharp
using System;
using ArchPrecept.Contracts.Domain;

public sealed class Offer(int id, DateTimeOffset deadline) : IDomainEntity<int>
{
    public int Id { get; } = id;

    public bool IsExpired(DateTimeOffset observedAt) => observedAt >= deadline;
}
```

## 修正指引

先決定何時取值，再將呼叫改成 `offer.IsExpired(observedAt)`。若這個方法實作了介面，記得同步檢查介面宣告、所有實作及呼叫端，讓它們對時間的意義有一致的理解。

## 已知限制與例外

只檢查方法參數的型別、繼承關係和泛型條件約束。自訂的 `IClock`、區域變數、包裝物件內的時鐘及工具產生的程式碼都不在範圍內。建構子參數由 [APDDD1030](APDDD1030.md) 檢查。

若已用 `Expected` 指定實體或聚合根，還可在 [APDDD0002 的方法檢查紀錄](APDDD0002.md#apddd1031-方法檢查)查看個別方法參數是否完成評估。`evaluated` 代表完成檢查，方法仍可能同時收到這條提示。

## 設定與 Suppression

在[分析器設定檔](../product/analyzer-policy.md)選用 `ddd` 規則組，或以 `<Rule id="APDDD1031" enabled="true" />` 單獨啟用這條規則。

規則啟用後，可在 `.editorconfig` 的 `[*.cs]` 區段設定 `dotnet_diagnostic.APDDD1031.severity`。若只需略過一段程式碼，請依[局部抑制範例](README.md#調整嚴重性與局部抑制)限定範圍並註明原因。

## Rust 的判定與限制

`run(&self, clock: &dyn Clock)` 直接接收已對應為 `clock` 的時鐘。改由呼叫端讀取後傳入時間值。沒有接收者的關聯函式不在本條範圍，建立實體的情況另看 [APDDD1030](APDDD1030.md)。

[受檢角色與限制](https://github.com/YuChia-Wei/ArchPrecept/blob/main/docs/rust/diagnostics.md#實體與值物件) · [設定與停用規則](https://github.com/YuChia-Wei/ArchPrecept/blob/main/docs/rust/getting-started.md#選取規則與設定嚴重性)

## 對應實作與測試

**.NET 分析器**

- 檢查邏輯見 [EntityPurityAnalyzer.cs](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/src/Analyzers/ArchPrecept.Analyzers.Core/EntityPurityAnalyzer.cs)、[EntityRuleFacts.cs](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/src/Analyzers/ArchPrecept.Analyzers.Core/EntityRuleFacts.cs)、[KnownSymbols.cs](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/src/Analyzers/ArchPrecept.Analyzers.Core/KnownSymbols.cs)。
- 測試案例見 [EntityPurityAnalyzerTests.cs](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/tests/Analyzers/ArchPrecept.Analyzers.Core.Tests/EntityPurityAnalyzerTests.cs)。
- [規則目錄](../../rules/catalog.xml) 中的 `AP-ENTITY-007` 對應 `APDDD1031`。
- [套件安裝驗證](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/eng/Test-PackageConsumer.ps1)

**Rust 候選版**

[判定邏輯](https://github.com/YuChia-Wei/ArchPrecept/blob/main/src/rust/crates/archprecept-analyzers-core/src/diagnostics.rs) · [測試案例](https://github.com/YuChia-Wei/ArchPrecept/blob/main/src/rust/crates/archprecept-analyzers-core/tests/diagnostics.rs)
