---
title: "APDDD1019：ValueObject 不得參考 Entity"
diagnostic_id: APDDD1019
document_version: 0.4
status: draft
lang: zh-TW
canonical_path: docs/diagnostics/APDDD1019.md
---

# APDDD1019：ValueObject 不得參考 Entity

## 目的與預設嚴重性

明確選用 ddd Profile 或以單一 Rule enabled=true 啟用後，限制 VO 的宣告 instance 狀態持有 Entity。預設 Warning；與 APDDD1018 分開啟用及調整。

## 設計理由與取捨

[DDD 的值語意](../product/methodology-references.md#s1)支持關注 VO 與可變狀態的關係。產品另選 VO 宣告狀態不持 Entity／Aggregate，以降低 identity、可變狀態與別名對值語意的影響；這是較保守的產品政策，不宣稱作者 Reference 規定了所有 VO 的全面 Entity-reference 禁令。

代價是用 ID、純量或不可變 Snapshot 表達必要資訊，並管理額外模型。此規則需明選 ddd 或單獨啟用；Snapshot 名稱不證明安全，未知 Wrapper 的型別引數也不證明真正持有，須保留未評估。理由與 APDDD1018 的差異見 [領域值政策](../product/rule-design-rationale.md#domain)。

## 適用範圍與觸發條件

VO 與 Entity／Aggregate 必須具有精確內建或明確 mapping 證據。檢查 instance property／field、繼承成員、array、已知 enumerable／collection／dictionary key/value、tuple、nullable、nested container 與 generic constraint。來源內可解析的 wrapper 依實際宣告成員追蹤，診斷包含成員／元素路徑。

共同設定、權威與角色優先序見 [Analyzer 採用政策](../product/analyzer-policy.md)。

## 違規範例

```csharp
using ArchPrecept.Contracts.Domain;
public sealed class Order : AggregateRoot<System.Guid> { }
public sealed record OrderReference(Order Entity) : IValueObject;
```

## 合規範例

```csharp
using ArchPrecept.Contracts.Domain;
public readonly record struct EntityId(System.Guid Value) : IValueObject;
public sealed record OrderSnapshot(string Name, decimal Amount) : IValueObject;
```

## 修正指引

保存 ID、必要純量或不可變 snapshot；不要把 Domain Entity 藏在 List、Dictionary value 或 readonly field 中。若型別其實不是 VO，先檢查 mapping 的適用性。

## 已知限制與例外

未知 generic wrapper 的型別引數不證明實際持有；metadata-only wrapper、object／dynamic、無約束 generic、循環與深度界線回報 APDDD0002。不以名稱含 Entity／Snapshot 推定角色。只分析宣告狀態，不追蹤方法參數、任意 runtime 物件圖或 reflection。generated code 排除。

## 設定與 Suppression

```xml
<ArchPrecept version="1" profiles="ddd">
  <Rule id="APDDD1019" severity="error" />
</ArchPrecept>
```

自有契約可分別設定 value-object、entity、aggregate mapping；Analyzer-only 不需要 Contracts runtime。標準 Roslyn severity 最後套用，Rule enabled=false 可明確停用。

## 對應實作與測試

- 實作：ValueObjectAnalyzer.cs、RoleClassifier.cs（src/Analyzers/ArchPrecept.Analyzers.Core）。
- 語意測試：ValueObjectAnalyzerTests、RoleClassifierTests。
- 實際套件：SDK 8／10 的 [consumer 入口](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.1.0/eng/Test-PackageConsumer.ps1)。
- Descriptor／文件連結由 DiagnosticDocumentationCoverageTests 核對；產品規則另由 [唯一 Catalog](../../rules/catalog.xml) 連接來源、實作與測試。
