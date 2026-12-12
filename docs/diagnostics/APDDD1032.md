---
title: "APDDD1032：Entity 相依於 I/O 或宣告非同步方法"
diagnostic_id: APDDD1032
document_version: 0.1
status: draft
lang: zh-TW
canonical_path: docs/diagnostics/APDDD1032.md
---

# APDDD1032：Entity 相依於 I/O 或宣告非同步方法

## 目的與預設嚴重性

Entity 的決策可由已取得的資料完成。此規則找出已辨識的外部依賴，並指出需要重新檢視的非同步方法簽章。

| 項目 | 值 |
| --- | --- |
| 預設嚴重性 | `warning` |
| 啟用條件 | 官方 Entity 與 Aggregate Root 契約預設啟用。自有契約可選 `ddd` 或個別啟用 |

## 適用範圍與觸發條件

檢查欄位、非索引屬性、建構式與一般方法的參數，以及直接宣告或推斷出的區域變數型別。辨識 `System.Net.Http.HttpClient` 及其衍生型別，也辨識具有明確契約證據的 Repository、bus、Domain Event Dispatcher、Integration Event Publisher 與 outbox port。一般方法（含明確介面實作）若標示 `async`，或回傳標準 `Task`、`Task<T>`、`ValueTask`、`ValueTask<T>`，會在方法名稱回報一次。

適用於以內建契約、繼承契約或精確角色映射辨識的 Entity 與 Aggregate 類別或結構，包含 record。以下範例假設 `IModel` 已映射為 `entity`。

## 違規範例

```csharp
class Offer : IModel
{
    public async System.Threading.Tasks.Task<string> FetchAsync(System.Net.Http.HttpClient client) =>
        await client.GetStringAsync("https://example.com/price");
}
```

## 合規範例

```csharp
class Offer : IModel
{
    public bool Accepts(decimal offered, decimal minimum) => offered >= minimum;
}
```

## 修正指引

在 Application／Infrastructure 查詢外部資料、投遞訊息或協調等待，取得決策需要的值後再呼叫 Entity。若需記錄領域事件，可先建立事件值，再由外層負責派送。

## 已知限制與例外

非同步簽章本身足以觸發此項政策，實際是否存取網路、執行磁碟 I/O 或等待外部回應，仍須檢視實作。規則只辨識列出的相依和方法形狀；純名稱、任意 SDK、未宣告成區域變數的臨時物件及跨方法資料流都不在推論範圍。只有 `db-context` 角色的相依由 APDDD1003 處理。若同一型別也實作明確認定的 Repository 等契約，兩條規則各自回報對應的相依。

## 設定與 Suppression

可在 AdditionalFiles 使用 `<Rule id="APDDD1032" enabled="true" />` 個別啟用，或用 `.editorconfig` 調整已啟用規則的嚴重性。臨時例外可在最小範圍使用 `#pragma warning disable APDDD1032` 與 `restore`，並保留理由。 [設定與優先序](../product/analyzer-policy.md)

## 對應實作與測試

`EntityPurityAnalyzer` 執行檢查，`EntityPurityAnalyzerTests` 包含正反例與角色辨識案例。實作與測試檔案位置見[規則目錄](../../rules/catalog.xml)。
