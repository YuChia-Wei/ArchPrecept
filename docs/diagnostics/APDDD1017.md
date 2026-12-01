---
title: "APDDD1017：派送 Handler 必須轉接至一個 Use Case"
diagnostic_id: APDDD1017
document_version: 0.5
status: draft
lang: zh-TW
canonical_path: docs/diagnostics/APDDD1017.md
---

# APDDD1017：派送 Handler 必須轉接至一個 Use Case

## 目的與預設嚴重性

`APDDD1017` 限制 Command／Query 派送 Handler 的相依邊界：它必須辨識到剛好一個
Use Case，且不可直接依賴 Repository 或 Domain Service。Roslyn Descriptor 的正式
標題為 `Dispatch Handler must adapt to one Use Case`，分類為 `Architecture`。

| 欄位 | 值 |
|---|---|
| Diagnostic ID | `APDDD1017` |
| 預設 severity | `Error`（`DiagnosticSeverity.Error`） |
| 預設啟用 | 是 |
| 產生位置 | Handler 類別的宣告位置 |

## 設計理由與取捨

[Interface Adapter 與 Use Case 分責](../product/rule-design-rationale.md#application)支持派送 Handler 做交付資料轉換，讓業務編排由可跨入口重用的 Use Case 擁有。產品選定一個 Use Case 目標，並禁止 Handler 直接持有 Repository／Domain Service 編排業務。

代價是多一個薄轉接類型與轉換程式；若確有多步協調，須由一個明確的應用流程擁有。此版只數宣告依賴中的不同 Use Case 型別；同一目標被呼叫零次、兩次或在不同分支執行，都不能僅由此判定，故不宣稱「恰好執行一次」已驗證。

## 適用範圍與觸發條件

檢查已辨識為 dispatch-handler 的 class／record／struct（包含 abstract）。彙整直接欄位、屬性、instance constructor 與方法參數，依 symbol identity 計算不同 use-case 型別，必須剛好一個；相依亦不得為 repository 或 domain-service。每個條件獨立回報；一般 handler 若未辨識為 dispatch-handler，則不套用此薄 adapter 慣例。

角色由共用 `RoleClassifier` 辨識：明確 mapping → 內建／繼承契約 → 可選命名慣例。所有一般規則略過 generated code。目前未設定時採 `legacy`，以下名稱式範例以此預設為前提；選定 Profile 與規則適用性見 [設定與角色契約](../product/analyzer-policy.md) 與 [唯一 Catalog](../../rules/catalog.xml)。

## 違規範例

```csharp
using System.Threading;
using System.Threading.Tasks;

public interface IPlaceOrderUseCase
{
    Task ExecuteAsync(CancellationToken cancellationToken);
}

public interface IOrderRepository { }

public sealed class PlaceOrderCommandHandler
{
    // APDDD1017：雖有一個 Use Case，仍不可直接依賴 Repository。
    public PlaceOrderCommandHandler(
        IPlaceOrderUseCase useCase,
        IOrderRepository repository) { }
}
```

## 合規範例

```csharp
using System.Threading;
using System.Threading.Tasks;

public interface IPlaceOrderUseCase
{
    Task ExecuteAsync(CancellationToken cancellationToken);
}

public sealed class PlaceOrderCommandHandler
{
    public PlaceOrderCommandHandler(IPlaceOrderUseCase useCase) { }
}
```

## 修正指引

1. 將 Handler 調整為恰好辨識一個 `*UseCase` 相依，並將 Command／Query 的輸入
   轉為該 Use Case 所需的輸入。
2. 移除 Handler 直接注入的 `*Repository` 與 `*DomainService`；將資料與領域工作
   放入 Use Case 及其下游協作者。
3. 若一個 Handler 同時協調多個 Use Case，將整個應用流程交給單一 Use Case，由它依責任使用 Port／領域服務，或重新拆分派送邊界。不要改成一個 Use Case 再注入多個 Use Case。
4. 修正後確認不只存在一個欄位，而是 constructor／方法 parameter／field／property 來源中剛好有
   一個不同的 `*UseCase` 型別。

## 已知限制與例外

參數存在不證明真的呼叫 UseCase，也不證明恰好執行一次；不分析方法呼叫順序、任意控制流程或 DI 執行期解析。可有其他不在禁止清單的參數。

診斷 properties 記錄 ruleId、role、roleEvidence、confidence 與型別。命名慣例是低信心證據；零診斷不能當成完整架構合格。需要覆蓋證據時用 `Expected` 明確宣告範圍，未辨識／generated／停用分別由 APDDD0002 回報；載入或設定失敗另處理。

## 設定與 Suppression

可用兩層 AdditionalFiles 設定 Profile、明確角色及單一規則 enabled／severity；設定格式與優先序見 [採用政策](../product/analyzer-policy.md)。標準 Roslyn severity 最後套用，但不會自行啟用被 Profile 排除的規則。

```ini
[*.cs]
dotnet_diagnostic.APDDD1017.severity = error
```

可選 none／silent／suggestion／warning／error。暫時例外可使用最小範圍的 `#pragma warning disable APDDD1017`／restore，並留下理由；不要以改名或整個 repository suppression 代替確認角色。

## 對應實作與測試

- 實作：[UseCaseServiceProviderInjectionAnalyzer.cs](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.1.0/src/Analyzers/ArchPrecept.Analyzers.Core/UseCaseServiceProviderInjectionAnalyzer.cs)。
- 角色／設定：[RoleClassifier.cs](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.1.0/src/Analyzers/ArchPrecept.Analyzers.Core/RoleClassifier.cs)、[AnalyzerConfiguration.cs](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.1.0/src/Analyzers/ArchPrecept.Analyzers.Core/AnalyzerConfiguration.cs)。
- 描述項由 [Catalog](../../rules/catalog.xml) 建立，包含 Rule ID、Profile、機制、來源與 HelpLink；不另維護第二份規則 metadata。
- 語意案例：`UseCaseServiceProviderInjectionAnalyzerTests`；共用能力：`SharedRoleIntegrationTests`、`RoleClassifierTests`、`ConfigurationCoverageAnalyzerTests`。
- 真實套件：現有 [Test-PackageConsumer.ps1](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.1.0/eng/Test-PackageConsumer.ps1) 的 SDK 8／10 consumer；測試與執行可獨立使用。
