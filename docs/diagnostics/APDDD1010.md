---
title: "APDDD1010：Use Case 不應使用 Service Locator 或屬性注入"
diagnostic_id: "APDDD1010"
document_version: 0.5
status: "draft"
lang: "zh-TW"
canonical_path: "docs/diagnostics/APDDD1010.md"
---

# APDDD1010：Use Case 不應使用 Service Locator 或屬性注入

## 目的與預設嚴重性

- **Diagnostic ID**：<code>APDDD1010</code>
- **標題**：Use case should not use service locator or attribute injection
- **預設 severity**：<code>Error</code>（預設啟用）

Use Case 與 Handler 的相依應在建構子中明確宣告。Service Locator 與屬性注入會隱藏相依關係，讓型別的協作需求無法從建構子與簽章直接判讀。

## 設計理由與取捨

[明確相依與高層政策對抽象的依賴](../product/rule-design-rationale.md#application)支持建構時提供必要協作者。產品禁止以 Service Locator 或屬性注入隱藏 Use Case／Handler 所需能力，避免流程依容器當時狀態才決定可用服務。

代價是必須顯式組裝，既有框架自動注入方式也需留在適當 Adapter。此版按已辨識 service-locator 契約與真正平台 attribute 判定；未辨識的動態查找仍不等於合法。

## 適用範圍與觸發條件

檢查已辨識為 use-case 或 handler 的 class／record／struct。直接欄位、屬性、方法／建構函式參數的型別具有 `service-locator` 角色，或屬性使用真正 `Microsoft.AspNetCore.Components.InjectAttribute`／`Microsoft.AspNetCore.Mvc.FromServicesAttribute` 時回報。內建 Locator 是 CommonServiceLocator 組件中的 `CommonServiceLocator.IServiceLocator`；其他實作須明確 mapping 或明選 Convention。普通 ServiceLocator 尾碼或同名 Inject 不再自行觸發。

角色由共用 `RoleClassifier` 辨識：明確 mapping → 內建／繼承契約 → 可選命名慣例。所有一般規則略過 generated code。目前未設定時採 `legacy`，以下名稱式範例以此預設為前提；選定 Profile 與規則適用性見 [設定與角色契約](../product/analyzer-policy.md) 與 [唯一 Catalog](../../rules/catalog.xml)。

## 違規範例

~~~csharp
using Microsoft.AspNetCore.Components;

public interface IOrderRepository
{
}

public sealed class PlaceOrderHandler
{
    [Inject]
    public IOrderRepository Repository { get; set; } = default!; // APDDD1010
}
~~~

## 合規範例

~~~csharp
public interface IOrderRepository
{
}

public sealed class PlaceOrderHandler
{
    private readonly IOrderRepository repository;

    public PlaceOrderHandler(IOrderRepository repository)
    {
        this.repository = repository;
    }
}
~~~

建構子參數清楚列出 Handler 所需的協作項目，組合根則負責提供具體實作。

## 修正指引

1. 將 <code>[Inject]</code>、<code>[FromServices]</code> 等屬性注入改為建構子注入。
2. 以明確的 Port 或服務介面取代 Service Locator 型別，並把取得實作的責任留在 composition root。
3. 對 <code>IServiceProvider</code> 造成的診斷，依 <code>APDDD1002</code> 的要求改為明確建構子相依。
4. 對每個相依重新檢視是否真為 Use Case 或 Handler 的責任，避免只是把 Service Locator 拆成過多相依。

## 已知限制與例外

只檢查上述宣告位置與 attribute，不推論任意方法內的服務解析，也不涵蓋 DI 容器全部功能。自有 Locator 可用完整 metadata name＋assembly 映射 `service-locator`。

診斷 properties 記錄 ruleId、role、roleEvidence、confidence 與型別。命名慣例是低信心證據；零診斷不能當成完整架構合格。需要覆蓋證據時用 `Expected` 明確宣告範圍，未辨識／generated／停用分別由 APDDD0002 回報；載入或設定失敗另處理。

## 設定與 Suppression

可用兩層 AdditionalFiles 設定 Profile、明確角色及單一規則 enabled／severity；設定格式與優先序見 [採用政策](../product/analyzer-policy.md)。標準 Roslyn severity 最後套用，但不會自行啟用被 Profile 排除的規則。

```ini
[*.cs]
dotnet_diagnostic.APDDD1010.severity = error
```

可選 none／silent／suggestion／warning／error。暫時例外可使用最小範圍的 `#pragma warning disable APDDD1010`／restore，並留下理由；不要以改名或整個 repository suppression 代替確認角色。

## 對應實作與測試

- 實作：[UseCaseServiceProviderInjectionAnalyzer.cs](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.1.0/src/Analyzers/ArchPrecept.Analyzers.Core/UseCaseServiceProviderInjectionAnalyzer.cs)。
- 角色／設定：[RoleClassifier.cs](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.1.0/src/Analyzers/ArchPrecept.Analyzers.Core/RoleClassifier.cs)、[AnalyzerConfiguration.cs](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.1.0/src/Analyzers/ArchPrecept.Analyzers.Core/AnalyzerConfiguration.cs)。
- 描述項由 [Catalog](../../rules/catalog.xml) 建立，包含 Rule ID、Profile、機制、來源與 HelpLink；不另維護第二份規則 metadata。
- 語意案例：`UseCaseServiceProviderInjectionAnalyzerTests`；共用能力：`SharedRoleIntegrationTests`、`RoleClassifierTests`、`ConfigurationCoverageAnalyzerTests`。
- 真實套件：現有 [Test-PackageConsumer.ps1](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.1.0/eng/Test-PackageConsumer.ps1) 的 SDK 8／10 consumer；測試與執行可獨立使用。
