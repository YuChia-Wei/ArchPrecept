---
title: "APDDD1024：非 HTTP 交付入口必須依賴 Use Case 邊界"
diagnostic_id: APDDD1024
document_version: 0.1
status: draft
lang: zh-TW
canonical_path: docs/diagnostics/APDDD1024.md
---

# APDDD1024：非 HTTP 交付入口必須依賴 Use Case 邊界

## 目的與預設嚴重性

gRPC 服務與背景服務將業務操作委派給 Use Case。此規則檢查建構式相依中會繞過該邊界的已辨識能力。

| 項目 | 值 |
| --- | --- |
| Diagnostic ID | `APDDD1024` |
| Descriptor 標題 | `Delivery entry point must depend on a Use Case boundary` |
| 類別 | `Architecture` |
| 預設嚴重性 | `error` |
| 啟用條件 | 選用 `delivery` 或個別啟用規則 |
| 回報位置 | 禁止相依的執行個體建構式參數 |

## 設計理由與取捨

直接注入 Handler、Bus、Domain Service、Dispatcher 或 Repository 會讓宿主自行決定業務順序、資料取得或事件派送。Use Case 介面讓這些決策集中於可重用流程，代價是簡單入口也可能需要小型 Use Case。現有 `PureQuery` 設定只適用於 HTTP Controller。 [交付入口的設計理由](../product/rule-design-rationale.md#delivery) · [APDDD1014](APDDD1014.md)

## 適用範圍與觸發條件

適用於取得 `grpc-service` 或 `background-service` 角色的具體 class／record。gRPC 服務繼承具 `Grpc.Core.Api` 中 `Grpc.Core.BindServiceMethodAttribute` 的基底。背景服務繼承 `Microsoft.Extensions.Hosting.Abstractions` 中的 `Microsoft.Extensions.Hosting.BackgroundService`。自有入口可在 `Role` 指定精確 metadata name 與 assembly。抽象類別及 generated code 排除。

執行個體建構式的參數若符合 `handler`、`bus`、`domain-event-dispatcher`、`domain-service`、`repository` 或 `query-service` 角色，即回報。包括 C# primary constructor。參數角色依精確契約及設定啟用的角色慣例辨識。Use Case 介面可注入。

## 違規範例

以下範例選用 `delivery`，並保留預設名稱慣例。

```csharp
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Hosting;

public interface IOrderRepository
{
    Task SaveAsync(CancellationToken cancellationToken);
}

public sealed class OrderWorker(IOrderRepository orders) : BackgroundService
{
    protected override Task ExecuteAsync(CancellationToken stoppingToken) =>
        orders.SaveAsync(stoppingToken);
}
```

## 合規範例

```csharp
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Hosting;

public interface ISaveOrdersUseCase
{
    Task ExecuteAsync(CancellationToken cancellationToken);
}

public sealed class OrderWorker(ISaveOrdersUseCase useCase) : BackgroundService
{
    protected override Task ExecuteAsync(CancellationToken stoppingToken) =>
        useCase.ExecuteAsync(stoppingToken);
}
```

## 修正指引

在入口與已辨識 Port 之間建立代表該流程的 Use Case。把持久化、領域操作和事件派送移到 Use Case 或其協作者，將宿主保留在輸入轉換、取消傳遞及執行排程。

## 已知限制與例外

此規則檢查已知禁止角色的直接建構式參數。Property injection、反射、任意 Wrapper、執行期服務解析與實際 Use Case 呼叫次數超出檢查範圍。

使用 `Expected` 時，可從 APDDD0002 檢視宣告的適用、停用或未評估狀態。`applicable` 表示符合角色與宣告適用條件。 [評估範圍手冊](APDDD0002.md)

## 設定與 Suppression

在送入編譯器的 AdditionalFiles 設定 `profiles="delivery"`，或在 XML 用 `<Rule id="APDDD1024" enabled="true" />` 啟用個別規則。`.editorconfig` 可設定已啟用規則的嚴重性。臨時例外可在最小範圍使用 `#pragma warning disable APDDD1024` 與 `#pragma warning restore APDDD1024` 並記錄理由。 [設定與優先序](../product/analyzer-policy.md)

```ini
[*.cs]
dotnet_diagnostic.APDDD1024.severity = error
```

## 對應實作與測試

- [規則目錄](../../rules/catalog.xml)
- [DeliveryComplianceAnalyzer.cs](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.0/src/Analyzers/ArchPrecept.Analyzers.Core/DeliveryComplianceAnalyzer.cs) · [DeliveryBoundaryChecks.cs](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.0/src/Analyzers/ArchPrecept.Analyzers.Core/DeliveryBoundaryChecks.cs)
- [DeliveryComplianceAnalyzerTests.cs](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.0/tests/Analyzers/ArchPrecept.Analyzers.Core.Tests/DeliveryComplianceAnalyzerTests.cs) · [套件 consumer 驗證](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.0/eng/Test-PackageConsumer.ps1)
