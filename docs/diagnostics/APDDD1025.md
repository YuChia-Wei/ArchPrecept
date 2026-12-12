---
title: "APDDD1025：Entity 應封裝一般 setter"
diagnostic_id: APDDD1025
document_version: 0.1
status: draft
lang: zh-TW
canonical_path: docs/diagnostics/APDDD1025.md
---

# APDDD1025：Entity 應封裝一般 setter

## 目的與預設嚴重性

Entity 將狀態轉移封裝在具名領域操作中，讓驗證與更新在同一處執行。官方 Entity 與 Aggregate Root 契約預設啟用，嚴重性為 Warning。 [領域模型設計理由](../product/rule-design-rationale.md#domain)

## 適用範圍與觸發條件

適用於透過內建契約或精確 `Role` 映射辨識的 Entity 與 Aggregate 類別、結構及 record。屬性與索引子的執行個體 `set` 存取子具有 `public`、`internal` 或 `protected internal` 可見性時回報。繼承的 setter 依 Entity 所在組件可用的公開或 internal 存取權判斷。跨組件基底的 setter 若只對衍生型別可見，符合此規則。

程式碼內的違規定位在成員宣告。繼承自 metadata 的違規定位在 Entity 宣告。

## 違規範例

```csharp
using ArchPrecept.Contracts.Domain;

public sealed class Order(int id) : IDomainEntity<int>
{
    public int Id { get; } = id;
    public bool IsCancelled { get; internal set; }
}
```

## 合規範例

```csharp
using ArchPrecept.Contracts.Domain;

public sealed class Order(int id) : IDomainEntity<int>
{
    public int Id { get; } = id;
    public bool IsCancelled { get; private set; }

    public void Cancel() => IsCancelled = true;
}
```

## 修正指引

縮小 setter 的可見性，透過具名領域方法執行狀態轉移。建立時提供的值可用建構式或 `init` 初始化。

## 已知限制與例外

規則允許 `init` 與 `private`、`protected`、`private protected` 的一般 setter。靜態成員與 generated code 排除。規則範圍是存取子宣告，領域方法是否維持不變條件須依其行為驗證。可變集合由 [APDDD1026](APDDD1026.md) 判斷。

## 設定與 Suppression

自有契約可透過 AdditionalFiles 選用 `ddd` 或以 `<Rule id="APDDD1025" enabled="true" />` 啟用。已啟用規則的嚴重性可在 `.editorconfig` 設定 `dotnet_diagnostic.APDDD1025.severity`。需要例外時，在最小範圍 suppression 並記錄理由。 [設定與優先序](../product/analyzer-policy.md)

## 對應實作與測試

- `EntityEncapsulationAnalyzer.cs` 與 `EntityEncapsulationAnalyzerTests.cs`。 [規則目錄](../../rules/catalog.xml)
