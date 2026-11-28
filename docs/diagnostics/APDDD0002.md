---
title: "APDDD0002：宣告範圍與未評估狀態"
diagnostic_id: APDDD0002
document_version: 0.4
status: draft
lang: zh-TW
canonical_path: docs/diagnostics/APDDD0002.md
---

# APDDD0002：宣告範圍與未評估狀態

## 目的與預設嚴重性

提供可讀與機器可讀的評估範圍。預設 Info；不是規則通過證明，也不預設阻擋 build。

## 設計理由與取捨

ArchPrecept 透過[覆蓋資訊](../product/rule-design-rationale.md#evidence)說明 Analyzer 能評估哪些型別與規則。APDDD0002 提供 `Expected` 所宣告範圍的摘要。已啟用的 Value Object 規則也會回報無法判定的個別成員，即使省略 `Expected` 亦然。

代價是需保存並合併範圍、違規與載入狀態；Info 也可能需要輸出策略才能留存。applicable 只說明適用條件，不證明規則執行、執行期行為或完整合規；局部 not-evaluated 不能被同一型別的一般 applicable 抵銷。

## 適用範圍與觸發條件

`Expected` 指定的型別無法唯一解析、角色未辨識或設定無效時，Analyzer 對該宣告回報 `not-evaluated` 及原因，Rule ID 留空。型別與角色可辨識、但沒有規則適用於該角色時，則回報 `not-applicable`。

有對應規則時，Analyzer 逐條回報狀態。規則停用時回報 `disabled`。規則已啟用，但型別來自產生碼或只有 metadata 時，回報 `not-evaluated`。宣告形狀不適用時回報 `not-applicable`，符合適用條件時回報 `applicable`。

已啟用的 Value Object 檢查遇到 `object`、`dynamic`、未知 metadata wrapper、無約束泛型、循環或深度上限時，會對無法判定的成員回報 `not-evaluated`。

共同設定、權威與角色優先序見 [Analyzer 採用政策](../product/analyzer-policy.md)。

## 違規範例

```xml
<ArchPrecept version="1" profiles="core" namingConventions="false">
  <Expected type="My.Application.MissingOperation" role="use-case" />
</ArchPrecept>
```

型別不存在會是 not-evaluated，不是成功。

## 合規範例

```xml
<ArchPrecept version="1" profiles="framework" namingConventions="true">
  <Expected type="My.Application.SaveUseCase" role="use-case" />
</ArchPrecept>
```

存在且可辨識的來源型別可回報 applicable，但仍須合併所有違規與編譯結果判讀。

## 修正指引

依 reason 補齊 mapping、修正型別 metadata 名稱，或確認停用／排除是刻意政策。一般 helper 不需要全部列為 Expected。

## 已知限制與例外

applicable 只代表角色、設定及宣告形狀符合規則適用條件，不宣稱規則已執行，不證明 runtime 行為、deep immutability 或完整架構合格。VO 的局部未知結果優先於同一型別的一般 applicable 訊息；必須合併同一 rule/type 的全部結果。命令列建置可能省略 Info，包含 SARIF；如需覆蓋報告，先將 APDDD0002 severity 設為 warning，再產生 SARIF。

## 設定與 Suppression

```ini
[*.cs]
dotnet_diagnostic.APDDD0002.severity = warning
```

用 `dotnet build -p:ErrorLog=diagnostics.sarif` 取得 type、role、ruleId、diagnosticId、status、reason、roleEvidence 與 confidence。停用它會失去覆蓋訊息，不等於修正未評估範圍。

## 對應實作與測試

- 實作：ConfigurationCoverageAnalyzer.cs、ValueObjectAnalyzer.cs（src/Analyzers/ArchPrecept.Analyzers.Core）。
- 語意測試：ConfigurationCoverageAnalyzerTests、ValueObjectAnalyzerTests。
- 實際套件：SDK 8／10 的 [consumer 入口](../../eng/Test-PackageConsumer.ps1)。
- Descriptor／文件連結由 DiagnosticDocumentationCoverageTests 核對；產品規則另由 [唯一 Catalog](../../rules/catalog.xml) 連接來源、實作與測試。
