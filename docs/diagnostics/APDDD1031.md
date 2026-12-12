---
title: "APDDD1031：Entity 方法接收時鐘參數"
diagnostic_id: APDDD1031
document_version: 0.2
status: draft
lang: zh-TW
canonical_path: docs/diagnostics/APDDD1031.md
---

# APDDD1031：Entity 方法接收時鐘參數

## 目的與預設嚴重性

當 Entity 只需要某個時間點時，接收該時間值可直接表達領域行為所需的輸入。預設的 Info 提示保留檢視 API 設計的空間。

| 項目 | 值 |
| --- | --- |
| 預設嚴重性 | `info` |
| 啟用條件 | 官方 Entity 與 Aggregate Root 契約預設啟用。自有契約可選 `ddd` 或個別啟用 |

## 適用範圍與觸發條件

檢查 Entity 的一般方法（含明確介面實作）是否以 `System.TimeProvider` 或其衍生型別作為參數。診斷位置為參數宣告；同一方法若呼叫標準讀時 API，該次呼叫另由 APDDD1029 回報。

適用於以內建契約、繼承契約或精確角色映射辨識的 Entity 與 Aggregate 類別或結構，包含 record。以下範例假設 `IModel` 已映射為 `entity`。

## 違規範例

```csharp
class Offer : IModel
{
    public bool IsExpired(DateTimeOffset deadline, TimeProvider clock) => clock.GetUtcNow() >= deadline;
}
```

## 合規範例

```csharp
class Offer : IModel
{
    public bool IsExpired(DateTimeOffset deadline, DateTimeOffset observedAt) => observedAt >= deadline;
}
```

## 修正指引

由呼叫端讀取時鐘，將結果作為具業務意義的參數。若時間是輸入事件已記錄的發生時間，可直接使用事件的時間值。

0.3.0 可透過 `Expected` 和 [APDDD0002](APDDD0002.md#apddd1031-方法檢查) 取得方法層級的執行證據。以上兩個 `IsExpired` 都會留下參數檢查紀錄，只有接收 `TimeProvider` 的版本會觸發 APDDD1031。預設嚴重性為 Info，需要讓該違規中斷建置時由採用端調整。

## 已知限制與例外

只檢查方法參數的直接型別及其繼承或泛型限制。自有 `IClock` 介面與區域時鐘變數超出此範圍。建構式參數屬於 APDDD1030。

## 設定與 Suppression

可在 AdditionalFiles 使用 `<Rule id="APDDD1031" enabled="true" />` 個別啟用，或用 `.editorconfig` 調整已啟用規則的嚴重性。臨時例外可在最小範圍使用 `#pragma warning disable APDDD1031` 與 `restore`，並保留理由。 [設定與優先序](../product/analyzer-policy.md)

## 對應實作與測試

`EntityPurityAnalyzer` 執行檢查，`EntityPurityAnalyzerTests` 包含正反例與角色辨識案例。實作與測試檔案位置見[規則目錄](../../rules/catalog.xml)。
