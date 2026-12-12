---
title: "APDDD1030：Entity 持有時鐘相依"
diagnostic_id: APDDD1030
document_version: 0.2
status: draft
lang: zh-TW
canonical_path: docs/diagnostics/APDDD1030.md
---

# APDDD1030：Entity 持有時鐘相依

## 目的與預設嚴重性

Entity 將時鐘存入欄位、暴露為屬性或透過建構式接收時鐘，會使其生命週期與時間服務耦合。

| 項目 | 值 |
| --- | --- |
| 預設嚴重性 | `error` |
| 啟用條件 | 官方 Entity 與 Aggregate Root 契約預設啟用。自有契約可選 `ddd` 或個別啟用 |

## 適用範圍與觸發條件

檢查明確宣告的欄位、非索引屬性，以及建構式參數的直接型別。`System.TimeProvider` 及其衍生型別均屬時鐘相依。位置 record 的建構式參數及其自動產生的屬性使用同一個來源位置，只回報一次。

適用於以內建契約、繼承契約或精確角色映射辨識的 Entity 與 Aggregate 類別或結構，包含 record。以下範例假設 `IModel` 已映射為 `entity`。

## 違規範例

```csharp
class Offer : IModel
{
    private readonly TimeProvider clock;
    public Offer(TimeProvider clock) => this.clock = clock;
}
```

唯讀屬性也會暴露時鐘。以下屬性沒有 backing field，Analyzer 仍會在 `Clock` 的宣告處回報一次 APDDD1030。

```csharp
class Offer : IModel
{
    public TimeProvider Clock => TimeProvider.System;
}
```

這個 getter 只回傳時鐘物件。若 Entity 進一步呼叫 `Clock.GetUtcNow()`，該次讀時另屬 [APDDD1029](APDDD1029.md) 的檢查範圍。

## 合規範例

```csharp
class Offer : IModel
{
    public Offer(DateTimeOffset startsAt) => StartsAt = startsAt;
    public DateTimeOffset StartsAt { get; }
}
```

## 修正指引

讓 Use Case 持有時鐘，建立 Entity 時傳入代表生效、建立或截止時間的值。欄位與建構式參數分別是宣告位置，兩者都應改為領域需要的資料。

## 已知限制與例外

規則檢查宣告型別。自有 `IClock` 介面、型別為 `object` 的成員及任意泛型容器內的時鐘超出此範圍。一般方法的時鐘參數另由 APDDD1031 提示。

## 設定與 Suppression

可在 AdditionalFiles 使用 `<Rule id="APDDD1030" enabled="true" />` 個別啟用，或用 `.editorconfig` 調整已啟用規則的嚴重性。臨時例外可在最小範圍使用 `#pragma warning disable APDDD1030` 與 `restore`，並保留理由。 [設定與優先序](../product/analyzer-policy.md)

## 對應實作與測試

`EntityPurityAnalyzer` 執行檢查，`EntityPurityAnalyzerTests` 包含正反例與角色辨識案例。實作與測試檔案位置見[規則目錄](../../rules/catalog.xml)。
