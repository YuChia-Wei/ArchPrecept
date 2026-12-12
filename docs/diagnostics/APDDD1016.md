---
title: "APDDD1016：Use Case 相依項目被禁止"
diagnostic_id: APDDD1016
document_version: 0.5
status: draft
lang: zh-TW
canonical_path: docs/diagnostics/APDDD1016.md
---

# APDDD1016：Use Case 相依項目被禁止

## 目的與預設嚴重性

`APDDD1016` 防止 Use Case 直接依賴 Vendor Bus、傳輸型別或另一個 Use Case，避免
Use Case 邊界重新耦合；Application-owned Domain Event Port 依實際契約判定。Roslyn Descriptor 的正式標題為
`Use Case dependency is forbidden`，分類為 `Architecture`。

| 欄位 | 值 |
|---|---|
| Diagnostic ID | `APDDD1016` |
| 預設 severity | `Error`（`DiagnosticSeverity.Error`） |
| 預設啟用 | 是 |
| 產生位置 | 違規欄位／屬性／參數或直接呼叫位置 |

## 設計理由與取捨

[Clean Architecture 的 Dependency Rule](../product/methodology-references.md#s2)要求原始碼相依指向內層，支持讓 Use Case 透過應用層擁有的 Port 隔離 Vendor Bus 與 Transport。對於同層的流程，ArchPrecept 另行要求 Use Case 不直接依賴另一個 Use Case，以便由單一應用流程負責協調。採用這項限制時，共享行為需要抽到有明確責任的領域服務或窄 Port。[應用流程的設計理由](../product/rule-design-rationale.md#application)

Application-owned 的 Domain Event Dispatcher、Publisher／Outbox 能力應按真實契約評估；名稱不是禁止或豁免的充分理由。混入 Vendor Bus 的介面仍有機制耦合。此版的精確 port 豁免與宣告／直接呼叫檢查不提供 Outbox 原子性、可靠交付或完整相依圖證明。

## 適用範圍與觸發條件

檢查已辨識為 use-case 的 class／record／struct 直接欄位、屬性、constructor／一般方法參數及方法體直接 invocation（包含 abstract 型別中的實際宣告）。相依為另一 use-case、transport 或 bus 時回報。真正 `ArchPrecept.Contracts.Application.IDomainEventDispatcher`、`ArchPrecept.Contracts.Application.Messaging.IIntegrationEventPublisher`，或明確映射的 domain-event-dispatcher／integration-event-publisher／outbox-port 允許注入；其衍生契約若另混入 bus／transport／use-case，仍回報。內建豁免要求完整 metadata＋組件身分及 symbol equality；其他組件／namespace 的同名型別不會取得豁免。

角色由共用 `RoleClassifier` 辨識：明確 mapping → 內建／繼承契約 → 可選命名慣例。所有一般規則略過 generated code。目前未設定時採 `legacy`，以下名稱式範例以此預設為前提；選定 Profile 與規則適用性見 [設定與角色契約](../product/analyzer-policy.md) 與 [唯一 Catalog](../../rules/catalog.xml)。

`Grpc.Core.Api` 編譯參考中 `Grpc.Core` 命名空間的型別也具 `transport` 角色。Use Case 若注入 `ServerCallContext` 會觸發本規則。 [非 HTTP 交付入口](../product/rule-design-rationale.md#delivery)

## 違規範例

```csharp
using System.Threading;
using System.Threading.Tasks;

public interface IMessageBus { }
public interface IReserveInventoryUseCase { }

public sealed class PlaceOrderUseCase
{
    // 每個禁止相依都會產生一個 APDDD1016。
    public PlaceOrderUseCase(
        IMessageBus bus,
        IReserveInventoryUseCase reserveInventoryUseCase) { }

    public Task ExecuteAsync(CancellationToken cancellationToken)
        => Task.CompletedTask;
}
```

## 合規範例

```csharp
using System.Threading;
using System.Threading.Tasks;

public interface IOrderRepository { }

public sealed class PlaceOrderUseCase
{
    public PlaceOrderUseCase(IOrderRepository repository) { }

    public Task ExecuteAsync(CancellationToken cancellationToken)
        => Task.CompletedTask;
}
```

`IOrderRepository` 並不在 `APDDD1016` 的禁止清單中；是否應使用該 Repository 仍須
依其他規則與架構決策判斷。

## 修正指引

1. 將 Vendor Bus、Mediator 或傳輸派送器的使用留在外部 Adapter；Use Case 接收並回傳傳輸中立的資料。應用若需要發布能力，使用 Application-owned 的窄 Port，不能把 Vendor API 換名後直接帶入。
2. 不要由一個 Use Case 直接注入另一個 Use Case。將共用業務行為抽取為適當的
   領域服務、Port 或由上層協調的流程。
3. 將 ASP.NET Core、gRPC、Wolverine 或 MediatR 型別轉換為應用層自己的契約後再進入
   Use Case。
4. 每次移除一個禁止的建構函式參數後重新建置；本規則對每個參數獨立回報。

## 已知限制與例外

不追蹤繼承而未重新宣告的外部 metadata 成員、generic wrapper 內部依賴、反射、動態解析或任意跨方法資料流。合法 domain-event／publisher／outbox port 不提供交易或可靠傳遞。legacy 名稱慣例仍可能誤認其他 Dispatcher；需要精確判定時停用命名並配置角色。合法 port 不豁免混入的 forbidden capability，型別與實際呼叫可各自回報；本規則不驗證 Outbox 實作責任。

診斷 properties 記錄 ruleId、role、roleEvidence、confidence 與型別。命名慣例是低信心證據；零診斷不能當成完整架構合格。需要覆蓋證據時用 `Expected` 明確宣告範圍，未辨識／generated／停用分別由 APDDD0002 回報；載入或設定失敗另處理。

## 設定與 Suppression

可用兩層 AdditionalFiles 設定 Profile、明確角色及單一規則 enabled／severity；設定格式與優先序見 [採用政策](../product/analyzer-policy.md)。標準 Roslyn severity 最後套用，但不會自行啟用被 Profile 排除的規則。

```ini
[*.cs]
dotnet_diagnostic.APDDD1016.severity = error
```

可選 none／silent／suggestion／warning／error。暫時例外可使用最小範圍的 `#pragma warning disable APDDD1016`／restore，並留下理由；不要以改名或整個 repository suppression 代替確認角色。

## 對應實作與測試

- 實作：[UseCaseServiceProviderInjectionAnalyzer.cs](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.0/src/Analyzers/ArchPrecept.Analyzers.Core/UseCaseServiceProviderInjectionAnalyzer.cs)。
- 角色／設定：[RoleClassifier.cs](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.0/src/Analyzers/ArchPrecept.Analyzers.Core/RoleClassifier.cs)、[AnalyzerConfiguration.cs](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.0/src/Analyzers/ArchPrecept.Analyzers.Core/AnalyzerConfiguration.cs)。
- 描述項由 [Catalog](../../rules/catalog.xml) 建立，包含 Rule ID、Profile、機制、來源與 HelpLink；不另維護第二份規則 metadata。
- 語意案例：`UseCaseServiceProviderInjectionAnalyzerTests`；共用能力：`SharedRoleIntegrationTests`、`RoleClassifierTests`、`ConfigurationCoverageAnalyzerTests`。
- 真實套件：現有 [Test-PackageConsumer.ps1](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.0/eng/Test-PackageConsumer.ps1) 的 SDK 8／10 consumer；測試與執行可獨立使用。
