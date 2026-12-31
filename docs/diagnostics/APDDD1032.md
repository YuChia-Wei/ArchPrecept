---
title: "APDDD1032：Entity 相依於 I/O 或宣告非同步方法"
diagnostic_id: APDDD1032
document_version: 0.2
status: draft
lang: zh-TW
canonical_path: docs/diagnostics/APDDD1032.md
---

# APDDD1032：Entity 相依於 I/O 或宣告非同步方法

[.NET 的觸發條件與範例](#適用範圍與觸發條件) · [Rust 0.1.0 候選版（部分支援）](#rust-的判定與限制)

## 目的與預設嚴重性

優惠只需要知道最低成交價，為什麼還得拿到 `HttpClient`？

如果優惠物件自己查價，判斷折扣前就得等待外部服務。這條規則會指出實體直接依賴的外部服務，以及需要進一步檢視的非同步方法。

預設為警告（`warning`）。採用 ArchPrecept 的實體或聚合根契約時預設啟用。使用自訂契約時，需明確設定 `entity` 或 `aggregate` 角色，再啟用這條規則。

## 設計理由與取捨

由呼叫端先查價，就能分開處理「查價逾時」和「出價太低」。測試優惠條件時只要提供不同的金額，也能測出剛好等於最低價時的結果。代價是呼叫端要負責處理外部服務失敗、價格有效期限和重試。[領域模型與外部服務的分工](../product/rule-design-rationale.md#domain)

## 適用範圍與觸發條件

分析器從兩個方向檢查實體與聚合根。

- **宣告的相依物件**。檢查欄位、非索引屬性、建構子與一般方法的參數，以及明確宣告或由編譯器推斷型別的區域變數。會辨識平台的 `System.Net.Http.HttpClient` 及其衍生型別，也會辨識有明確角色依據的儲存庫、訊息匯流排、領域事件分派器、整合事件發布器和寄件匣介面。
- **方法的非同步宣告**。一般方法與明確介面實作若標有 `async`，或回傳平台的 `Task`、`Task<T>`、`ValueTask`、`ValueTask<T>`，會在方法名稱上回報一次。即使同時符合兩個條件，也只會對該方法回報一次。

宣告相依物件與宣告非同步方法會各自回報。

## 違規範例

`client` 參數引入網路用戶端，`AcceptsAsync` 也宣告了非同步操作，所以這裡會有兩筆診斷。

```csharp
using System;
using System.Globalization;
using System.Net.Http;
using System.Threading.Tasks;
using ArchPrecept.Contracts.Domain;

public sealed class Offer(int id) : IDomainEntity<int>
{
    public int Id { get; } = id;

    public async Task<bool> AcceptsAsync(decimal offered, HttpClient client, Uri priceUrl)
    {
        var price = await client.GetStringAsync(priceUrl);
        return offered >= decimal.Parse(price, CultureInfo.InvariantCulture);
    }
}
```

## 合規範例

先在實體外取得並解析最低成交價，再讓優惠判斷是否接受出價。

```csharp
using ArchPrecept.Contracts.Domain;

public sealed class Offer(int id) : IDomainEntity<int>
{
    public int Id { get; } = id;

    public bool Accepts(decimal offered, decimal minimum) => offered >= minimum;
}
```

## 修正指引

看看方法真正用到了外部回應的哪些資料。由應用程式負責查詢、解析和處理失敗，再把決策需要的值交給實體。如果方法只是把計算結果包成 `Task.FromResult`，也可以檢查是否還需要非同步介面。

## 已知限制與例外

非同步宣告本身就能觸發規則，無法據此斷定方法真的存取網路或磁碟。分析器也不會因名稱相似就認定是外部服務，不追蹤任意第三方程式庫、未宣告為區域變數的暫時物件或跨方法資料流。工具產生的程式碼會略過。

只有 `db-context` 角色的相依由 [APDDD1003](APDDD1003.md) 依其適用範圍檢查。若同一個型別也具備明確的儲存庫角色，兩條規則可能各自回報。

## 設定與 Suppression

在[分析器設定檔](../product/analyzer-policy.md)選用 `ddd` 規則組，或以 `<Rule id="APDDD1032" enabled="true" />` 單獨啟用這條規則。

規則啟用後，可在 `.editorconfig` 的 `[*.cs]` 區段設定 `dotnet_diagnostic.APDDD1032.severity`。若只需略過一段程式碼，請依[局部抑制範例](README.md#調整嚴重性與局部抑制)限定範圍並註明原因。

## Rust 的判定與限制

實體的 `async fn read(&self)` 即使沒有實際連線，也可能因非同步宣告而命中。請在應用程式取得資料，再讓實體同步處理。辨識外部相依時只檢查內建清單與已對應的目標。

[受檢角色與限制](https://github.com/YuChia-Wei/ArchPrecept/blob/main/docs/rust/diagnostics.md#實體與值物件) · [設定與停用規則](https://github.com/YuChia-Wei/ArchPrecept/blob/main/docs/rust/getting-started.md#選取規則與設定嚴重性)

## 對應實作與測試

**.NET 分析器**

- 檢查邏輯見 [EntityPurityAnalyzer.cs](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/src/Analyzers/ArchPrecept.Analyzers.Core/EntityPurityAnalyzer.cs)、[EntityRuleFacts.cs](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/src/Analyzers/ArchPrecept.Analyzers.Core/EntityRuleFacts.cs)、[KnownSymbols.cs](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/src/Analyzers/ArchPrecept.Analyzers.Core/KnownSymbols.cs)。
- 測試案例見 [EntityPurityAnalyzerTests.cs](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/tests/Analyzers/ArchPrecept.Analyzers.Core.Tests/EntityPurityAnalyzerTests.cs)。
- [規則目錄](../../rules/catalog.xml) 中的 `AP-ENTITY-008` 對應 `APDDD1032`。
- [套件安裝驗證](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/eng/Test-PackageConsumer.ps1)

**Rust 候選版**

[判定邏輯](https://github.com/YuChia-Wei/ArchPrecept/blob/main/src/rust/crates/archprecept-analyzers-core/src/model.rs) · [測試案例](https://github.com/YuChia-Wei/ArchPrecept/blob/main/src/rust/crates/archprecept-analyzers-core/tests/model.rs)
