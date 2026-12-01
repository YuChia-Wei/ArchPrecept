---
title: "APDDD1007：Mapper 應為 static 類別"
diagnostic_id: "APDDD1007"
document_version: 0.5
status: "draft"
lang: "zh-TW"
canonical_path: "docs/diagnostics/APDDD1007.md"
---

# APDDD1007：Mapper 應為 static 類別

## 目的與預設嚴重性

- **Diagnostic ID**：<code>APDDD1007</code>
- **標題**：Mapper should be static
- **預設 severity**：<code>Warning</code>（預設啟用）

此規則將 Mapper 選定為無執行個體狀態的純物件轉換角色。以 <code>static</code> 類別表達形式限制，可避免 Mapper 形成建構子注入圖或保存執行個體狀態；此檢查本身不證明決定性。

## 設計理由與取捨

[純物件 Mapper 的角色及取捨](../product/rule-design-rationale.md#mapper)以責任分離原則為基礎，再由產品選定 `static` 類別，讓此角色沒有執行個體狀態與注入圖。DDD、Clean Architecture 或 SOLID 並沒有要求所有轉換器使用相同語法。

代價是純 Mapper 不以執行個體多型或服務注入完成轉換；需要補資料、時鐘或策略的元件須按其實際責任另行設計。現版只檢查 IsStatic；靜態可變狀態、I/O、決定性及資料完整性仍須另外驗證，不能只加 `static` 就宣稱純轉換。

## 適用範圍與觸發條件

檢查已辨識為 mapper 的 class／record／struct；非 `static` 時回報。這是 `framework` Profile 選定的靜態 Mapper 慣例，不是所有 CA／HexArch 專案的通用必要條件。

角色由共用 `RoleClassifier` 辨識：明確 mapping → 內建／繼承契約 → 可選命名慣例。所有一般規則略過 generated code。目前未設定時採 `legacy`，以下名稱式範例以此預設為前提；選定 Profile 與規則適用性見 [設定與角色契約](../product/analyzer-policy.md) 與 [唯一 Catalog](../../rules/catalog.xml)。

## 違規範例

~~~csharp
public sealed record Order(string Id);
public sealed record OrderDto(string Id);

public sealed class OrderMapper
{
    public OrderDto ToDto(Order order) => new(order.Id);
}
~~~

<code>OrderMapper</code> 名稱符合 Mapper 辨識條件，但類別不是 <code>static</code>，因此會回報 <code>APDDD1007</code>。

## 合規範例

~~~csharp
public sealed record Order(string Id);
public sealed record OrderDto(string Id);

public static class OrderMapper
{
    public static OrderDto ToDto(Order order) => new(order.Id);
}
~~~

## 修正指引

1. 若型別確實只負責資料轉換，將類別及其操作改為 <code>static</code>。
2. 將需要查詢 Repository、呼叫 Use Case 或保存狀態的工作移至呼叫端或應用服務；Mapper 只接收已備妥的輸入資料。
3. 若型別不是 Mapper，請改用能正確表達角色的名稱，而非以 <code>Mapper</code> 結尾。

## 已知限制與例外

不證明 Mapper 是純函式、deterministic 或沒有靜態可變狀態。static Mapper 若使用 Repository，仍由 APDDD1008 回報；若只修改 static counter 或呼叫未識別 I/O，APDDD1007 可能不報，但不得據此宣稱純轉換。需要查詢／時鐘／使用者資料的 Enricher 或 persistence Data Mapper 是另一責任，須按真實角色命名／映射。停用規則只是不執行本政策，並非新增合法 instance Mapper 模式。

診斷 properties 記錄 ruleId、role、roleEvidence、confidence 與型別。命名慣例是低信心證據；零診斷不能當成完整架構合格。需要覆蓋證據時用 `Expected` 明確宣告範圍，未辨識／generated／停用分別由 APDDD0002 回報；載入或設定失敗另處理。

## 設定與 Suppression

可用兩層 AdditionalFiles 設定 Profile、明確角色及單一規則 enabled／severity；設定格式與優先序見 [採用政策](../product/analyzer-policy.md)。標準 Roslyn severity 最後套用，但不會自行啟用被 Profile 排除的規則。

```ini
[*.cs]
dotnet_diagnostic.APDDD1007.severity = warning
```

可選 none／silent／suggestion／warning／error。暫時例外可使用最小範圍的 `#pragma warning disable APDDD1007`／restore，並留下理由；不要以改名或整個 repository suppression 代替確認角色。

## 對應實作與測試

- 實作：[MapperComplianceAnalyzer.cs](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.1.0/src/Analyzers/ArchPrecept.Analyzers.Core/MapperComplianceAnalyzer.cs)。
- 角色／設定：[RoleClassifier.cs](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.1.0/src/Analyzers/ArchPrecept.Analyzers.Core/RoleClassifier.cs)、[AnalyzerConfiguration.cs](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.1.0/src/Analyzers/ArchPrecept.Analyzers.Core/AnalyzerConfiguration.cs)。
- 描述項由 [Catalog](../../rules/catalog.xml) 建立，包含 Rule ID、Profile、機制、來源與 HelpLink；不另維護第二份規則 metadata。
- 語意案例：`MapperComplianceAnalyzerTests`；共用能力：`SharedRoleIntegrationTests`、`RoleClassifierTests`、`ConfigurationCoverageAnalyzerTests`。
- 真實套件：現有 [Test-PackageConsumer.ps1](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.1.0/eng/Test-PackageConsumer.ps1) 的 SDK 8／10 consumer；測試與執行可獨立使用。
