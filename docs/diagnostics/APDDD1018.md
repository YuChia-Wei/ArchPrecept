---
title: "APDDD1018：ValueObject 不得包含可變狀態"
diagnostic_id: APDDD1018
document_version: 0.4
status: draft
lang: zh-TW
canonical_path: docs/diagnostics/APDDD1018.md
---

# APDDD1018：ValueObject 不得包含可變狀態

## 目的與預設嚴重性

明確選用 ddd Profile 或以單一 Rule enabled=true 啟用後，檢查 VO 的 instance 狀態不變意圖。預設 Warning；legacy 預設不啟用此規則。

## 設計理由與取捨

[Evans 的值語意與不變性](../product/methodology-references.md#s1)支持避免值共用後被修改。產品選擇比外部唯讀更嚴的 instance 狀態政策，連 private／protected setter 也限制，避免內部變更或集合別名使同一值悄悄改變。

代價是以建立新值表達變化，並安排符合需求的持久化／序列化方式；允許 init 仍須檢查成員型別。此規則需明選 ddd 或單獨啟用；read-only、record 或唯讀集合介面不證明深層不可變，未知路徑保持未評估，完整理由見 [領域值政策](../product/rule-design-rationale.md#domain)。

## 適用範圍與觸發條件

VO 必須由真正 IValueObject／ValueObject 或明確自有 mapping 辨識；單純同名不算。一般 setter（包含 private／protected）、非 readonly field、陣列或已知可變集合命中。init 本身允許，但仍檢查型別。繼承成員會納入；同一被辨識來源基底已處理的成員不在衍生型別重複診斷。

共同設定、權威與角色優先序見 [Analyzer 採用政策](../product/analyzer-policy.md)。

## 違規範例

```csharp
using ArchPrecept.Contracts.Domain;
public sealed class Price : IValueObject
{
    public decimal Amount { get; private set; }
}
```

## 合規範例

```csharp
using ArchPrecept.Contracts.Domain;
public readonly record struct Price(decimal Amount) : IValueObject;
```

## 修正指引

移除一般 setter，以 constructor 或 init 初始化純量。欄位使用 `readonly`，集合使用符合需求的不可變結構，並檢查元素型別。只有 getter 的 `List<T>` 仍允許呼叫端修改集合內容。

## 已知限制與例外

不是 deep immutability 證明；object／dynamic、未知 metadata reference type、無約束泛型、循環或深度 16 上限以 APDDD0002 回報未評估。已知不可變集合仍檢查元素；read-only collection interface 不證明其 backing state 不可變。靜態成員、方法副作用、反射及 runtime alias 行為不在此 instance 宣告範圍。generated code 排除。

## 設定與 Suppression

```xml
<ArchPrecept version="1" profiles="ddd" namingConventions="false">
  <Rule id="APDDD1018" severity="error" />
</ArchPrecept>
```

以 AdditionalFiles 加入設定。可用標準 `dotnet_diagnostic.APDDD1018.severity` 最後覆寫 severity；不選 ddd 時須另用 Rule enabled=true 才會啟用。必要例外只在最小範圍 pragma 並附理由。

## 對應實作與測試

- 實作：ValueObjectAnalyzer.cs、RoleClassifier.cs（src/Analyzers/ArchPrecept.Analyzers.Core）。
- 語意測試：ValueObjectAnalyzerTests、RoleClassifierTests。
- 實際套件：SDK 8／10 的 [consumer 入口](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.1.0/eng/Test-PackageConsumer.ps1)。
- Descriptor／文件連結由 DiagnosticDocumentationCoverageTests 核對；產品規則另由 [唯一 Catalog](../../rules/catalog.xml) 連接來源、實作與測試。
