---
title: "APDDD1029：Entity 讀取目前時間"
diagnostic_id: APDDD1029
document_version: 0.2
status: draft
lang: zh-TW
canonical_path: docs/diagnostics/APDDD1029.md
---

# APDDD1029：Entity 讀取目前時間

[.NET 的觸發條件與範例](#適用範圍與觸發條件) · [Rust 0.1.0 候選版（部分支援）](#rust-的判定與限制)

## 目的與預設嚴重性

同一筆優惠在結帳時還有效，幾秒後重試卻變成已過期。兩次操作用的到底是哪個時間點？

如果 `IsExpired()` 每次都自己讀取現在時間，判斷結果就會受到執行時機影響。這條規則會指出實體內實際讀取時間的位置。

預設為警告（`warning`）。採用 ArchPrecept 的實體或聚合根契約時預設啟用。使用自訂契約時，需明確設定 `entity` 或 `aggregate` 角色，再啟用這條規則。

## 設計理由與取捨

若業務規則以送出訂單的時間為準，重試時就需要當時的時間。讓呼叫端明確提供判斷時間，同一次操作裡的所有優惠就能用同一個基準比較，也能重現剛好到期的情況。呼叫端則要負責決定何時取值，以及重試時要不要重新取值。[領域模型的時間依據](../product/rule-design-rationale.md#domain)

## 適用範圍與觸發條件

分析器會在實體及聚合根中檢查下列讀取操作，包含透過型別別名存取的情況。

- `DateTime.Now`、`DateTime.UtcNow`、`DateTime.Today`。
- `DateTimeOffset.Now`、`DateTimeOffset.UtcNow`。
- `TimeProvider.GetUtcNow()`、`TimeProvider.GetLocalNow()`，以及沿著覆寫關係可追溯到這兩個方法的呼叫。

方法接收時鐘本身另由 [APDDD1031](APDDD1031.md) 檢查。

## 違規範例

每次呼叫 `IsExpired()` 都會重新取得時間，診斷會標在 `DateTimeOffset.UtcNow`。

```csharp
using System;
using ArchPrecept.Contracts.Domain;

public sealed class Offer(int id, DateTimeOffset deadline) : IDomainEntity<int>
{
    public int Id { get; } = id;

    public bool IsExpired() => DateTimeOffset.UtcNow >= deadline;
}
```

## 合規範例

呼叫端提供這次結帳採用的時間。下例約定時間剛好等於到期時間時，優惠就已經失效。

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

找出讀取時間的程式碼，先確認要比較的是下單、付款或實際處理的時間。由負責這次操作的呼叫端取得時間，再將該值傳給實體。測試時可以分別傳入到期前、剛好到期和到期後的時間。

## 已知限制與例外

`nameof(DateTime.UtcNow)` 只取得成員名稱。建立時間值、比較時間或呼叫 `AddDays` 都不會觸發診斷。分析器不會從同名成員推測時間來源，也不追蹤自訂時鐘、委派或其他型別的方法內部是否讀取現在時間。工具產生的程式碼會略過。

## 設定與 Suppression

在[分析器設定檔](../product/analyzer-policy.md)選用 `ddd` 規則組，或以 `<Rule id="APDDD1029" enabled="true" />` 單獨啟用這條規則。

規則啟用後，可在 `.editorconfig` 的 `[*.cs]` 區段設定 `dotnet_diagnostic.APDDD1029.severity`。若只需略過一段程式碼，請依[局部抑制範例](README.md#調整嚴重性與局部抑制)限定範圍並註明原因。

## Rust 的判定與限制

`Order::run` 裡的 `SystemTime::now()` 會讀取時鐘，單純取得 `SystemTime::now` 函式值不會。將 `SystemTime` 值當成參數傳入，可用[同一個型別的架構測試](https://github.com/YuChia-Wei/ArchPrecept/blob/main/docs/rust/getting-started.md#從-cargo-test-執行)確認修正。

[受檢角色與限制](https://github.com/YuChia-Wei/ArchPrecept/blob/main/docs/rust/diagnostics.md#實體與值物件) · [設定與停用規則](https://github.com/YuChia-Wei/ArchPrecept/blob/main/docs/rust/getting-started.md#選取規則與設定嚴重性)

## 對應實作與測試

**.NET 分析器**

- 檢查邏輯見 [EntityPurityAnalyzer.cs](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/src/Analyzers/ArchPrecept.Analyzers.Core/EntityPurityAnalyzer.cs)、[EntityRuleFacts.cs](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/src/Analyzers/ArchPrecept.Analyzers.Core/EntityRuleFacts.cs)、[KnownSymbols.cs](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/src/Analyzers/ArchPrecept.Analyzers.Core/KnownSymbols.cs)。
- 測試案例見 [EntityPurityAnalyzerTests.cs](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/tests/Analyzers/ArchPrecept.Analyzers.Core.Tests/EntityPurityAnalyzerTests.cs)。
- [規則目錄](../../rules/catalog.xml) 中的 `AP-ENTITY-005` 對應 `APDDD1029`。
- [套件安裝驗證](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/eng/Test-PackageConsumer.ps1)

**Rust 候選版**

[判定邏輯](https://github.com/YuChia-Wei/ArchPrecept/blob/main/src/rust/crates/archprecept-analyzers-core/src/diagnostics.rs) · [測試案例](https://github.com/YuChia-Wei/ArchPrecept/blob/main/src/rust/crates/archprecept-analyzers-core/tests/diagnostics.rs)
