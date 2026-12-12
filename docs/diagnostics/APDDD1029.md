---
title: "APDDD1029：Entity 讀取目前時間"
diagnostic_id: APDDD1029
document_version: 0.1
status: draft
lang: zh-TW
canonical_path: docs/diagnostics/APDDD1029.md
---

# APDDD1029：Entity 讀取目前時間

## 目的與預設嚴重性

Entity 的同一筆狀態和輸入，可能因為執行時間不同而得到不同結果。此規則提示呼叫端取得業務時間，再把該時間傳給 Entity。

| 項目 | 值 |
| --- | --- |
| 預設嚴重性 | `warning` |
| 啟用條件 | 官方 Entity 與 Aggregate Root 契約預設啟用。自有契約可選 `ddd` 或個別啟用 |

## 適用範圍與觸發條件

檢查 Entity 內對 `System.DateTime.Now`、`UtcNow`、`Today`，以及 `System.DateTimeOffset.Now`、`UtcNow` 的實際讀取，也檢查 `System.TimeProvider.GetUtcNow()`、`GetLocalNow()` 的呼叫。透過別名存取或呼叫衍生類別的覆寫方法都會回報。

適用於以內建契約、繼承契約或精確角色映射辨識的 Entity 與 Aggregate 類別或結構，包含 record。以下範例假設 `IModel` 已映射為 `entity`。

## 違規範例

```csharp
class Offer : IModel
{
    public bool IsExpired(DateTimeOffset deadline) => DateTimeOffset.UtcNow >= deadline;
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

把讀時移到 Application Use Case；同一筆判斷若需要一致的時間點，讀取一次並傳入該值。

## 已知限制與例外

`nameof(DateTime.UtcNow)` 只取得名稱。`DateTimeOffset` 的一般建構、比較及 `AddDays` 等值運算也均可使用。未追蹤自有時鐘 API、委派呼叫或外部方法內部是否讀時。

## 設定與 Suppression

可在 AdditionalFiles 使用 `<Rule id="APDDD1029" enabled="true" />` 個別啟用，或用 `.editorconfig` 調整已啟用規則的嚴重性。臨時例外可在最小範圍使用 `#pragma warning disable APDDD1029` 與 `restore`，並保留理由。 [設定與優先序](../product/analyzer-policy.md)

## 對應實作與測試

`EntityPurityAnalyzer` 執行檢查，`EntityPurityAnalyzerTests` 包含正反例與角色辨識案例。實作與測試檔案位置見[規則目錄](../../rules/catalog.xml)。
