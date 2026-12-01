---
title: "APDDD1014：Controller 必須依賴 Use Case 邊界"
diagnostic_id: APDDD1014
document_version: 0.5
status: draft
lang: zh-TW
canonical_path: docs/diagnostics/APDDD1014.md
---

# APDDD1014：Controller 必須依賴 Use Case 邊界

## 目的與預設嚴重性

`APDDD1014` 防止 Controller 直接注入會繞過 Use Case 邊界的相依項目。Roslyn
Descriptor 的正式標題為 `Controller must depend on a Use Case boundary`，分類為
`Architecture`。

| 欄位 | 值 |
|---|---|
| Diagnostic ID | `APDDD1014` |
| 預設 severity | `Error`（`DiagnosticSeverity.Error`） |
| 預設啟用 | 是 |
| 產生位置 | 違規建構函式參數的位置 |

## 設計理由與取捨

[Controller 與應用編排分責](../product/rule-design-rationale.md#http)使 HTTP 入口可重用同一 Use Case。產品預設要求 Controller 經 Use Case，禁止直接注入 Handler、Bus、領域服務與寫入 Port；成本是簡單端點也可能需要一個小型應用邊界。

只有明確選定的純查詢端點可直接用窄 Query Repository／Service，此路徑允許但不鼓勵。此版須用 `PureQuery` 明選精確 Controller 型別／組件，再檢查實際依賴視圖為 query-only。這不是方法層級 endpoint selector，也不證明實際無副作用；帶寫入能力的完整 Adapter 不會因同時有 query 角色而放行。

## 適用範圍與觸發條件

檢查已辨識為 controller 的非抽象 class／record 之 instance constructor parameters。Handler、bus、domain-event-dispatcher、domain-service 一律回報。repository／query-service 相依僅在精確明選 Controller 且 `RepositoryPortView` 證明其宣告能力為 query-only 時例外；混合介面、暴露寫入的 concrete adapter、Entity／Repository 回傳、ref/out 方法或公開可變狀態均不取得例外。

角色由共用 `RoleClassifier` 辨識：明確 mapping → 內建／繼承契約 → 可選命名慣例。所有一般規則略過 generated code。目前未設定時採 `legacy`，以下名稱式範例以此預設為前提；選定 Profile 與規則適用性見 [設定與角色契約](../product/analyzer-policy.md) 與 [唯一 Catalog](../../rules/catalog.xml)。

## 違規範例

```csharp
using Microsoft.AspNetCore.Mvc;
public interface IMessageBus { }

[ApiController]
public sealed class OrdersController
{
    // APDDD1014：IMessageBus 是禁止的 Controller 相依項目。
    public OrdersController(IMessageBus bus) { }
}
```

## 合規範例

```csharp
using Microsoft.AspNetCore.Mvc;
public interface ICreateOrderUseCase { }

[ApiController]
public sealed class OrdersController
{
    public OrdersController(ICreateOrderUseCase useCase) { }
}
```

純查詢 Controller 另須在 AdditionalFiles 明選：

```xml
<ArchPrecept version="1" profiles="web-api,framework">
  <PureQuery type="My.Api.ProductQueryController" assembly="My.Api" enabled="true" />
</ArchPrecept>
```

此選擇不傳遞至衍生 Controller；project 設定可用相同 type／assembly 的 `enabled="false"` 撤回。不存在、不是 Controller 或無法唯一解析的選擇回報 APDDD0001。自有 query service 可明確映射 `query-service`，同樣接受 query-only 宣告能力檢查。

## 修正指引

1. 將 Handler、Bus、Mediator、Dispatcher、Domain Service 或一般 Repository 的
   建構函式相依，替換為代表工作流程的 Use Case 介面。
2. 將訊息派送、處理器協調與領域服務呼叫移入 Use Case 或其下游實作，而不是在
   Controller 直接處理。
3. 若端點確實是純查詢，使用明確的查詢 Repository 契約；不要僅為避開檢查而以
   名稱偽裝寫入 Repository。
4. 修正後重新建置，確認同一個 Controller 不再對每個建構函式多載重複回報。

## 已知限制與例外

這是禁止清單，不保證其餘相依必為 UseCase，也不證明 Controller 實際呼叫 UseCase。Query 例外的適用決策仍由採用者負責；欄位、屬性與 action parameter 注入不在此 constructor 規則範圍。

診斷 properties 記錄 ruleId、role、roleEvidence、confidence 與型別。命名慣例是低信心證據；零診斷不能當成完整架構合格。需要覆蓋證據時用 `Expected` 明確宣告範圍，未辨識／generated／停用分別由 APDDD0002 回報；載入或設定失敗另處理。

## 設定與 Suppression

可用兩層 AdditionalFiles 設定 Profile、明確角色及單一規則 enabled／severity；設定格式與優先序見 [採用政策](../product/analyzer-policy.md)。標準 Roslyn severity 最後套用，但不會自行啟用被 Profile 排除的規則。

```ini
[*.cs]
dotnet_diagnostic.APDDD1014.severity = error
```

可選 none／silent／suggestion／warning／error。暫時例外可使用最小範圍的 `#pragma warning disable APDDD1014`／restore，並留下理由；不要以改名或整個 repository suppression 代替確認角色。

## 對應實作與測試

- HTTP 分析器與共用建構式相依判定。 [ControllerComplianceAnalyzer.cs](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.1.0/src/Analyzers/ArchPrecept.Analyzers.Core/ControllerComplianceAnalyzer.cs) · [DeliveryBoundaryChecks.cs](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.1.0/src/Analyzers/ArchPrecept.Analyzers.Core/DeliveryBoundaryChecks.cs)
- gRPC 與背景服務的對應規則。 [APDDD1024](APDDD1024.md)
- 角色／設定：[RoleClassifier.cs](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.1.0/src/Analyzers/ArchPrecept.Analyzers.Core/RoleClassifier.cs)、[AnalyzerConfiguration.cs](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.1.0/src/Analyzers/ArchPrecept.Analyzers.Core/AnalyzerConfiguration.cs)。
- 描述項由 [Catalog](../../rules/catalog.xml) 建立，包含 Rule ID、Profile、機制、來源與 HelpLink；不另維護第二份規則 metadata。
- 語意案例：`ControllerComplianceAnalyzerTests`；共用能力：`SharedRoleIntegrationTests`、`RoleClassifierTests`、`ConfigurationCoverageAnalyzerTests`。
- 真實套件：現有 [Test-PackageConsumer.ps1](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.1.0/eng/Test-PackageConsumer.ps1) 的 SDK 8／10 consumer；測試與執行可獨立使用。
