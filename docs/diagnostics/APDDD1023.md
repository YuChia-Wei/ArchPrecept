---
title: "APDDD1023：非 HTTP 交付入口不得直接建立 Handler 或 Use Case"
diagnostic_id: APDDD1023
document_version: 0.1
status: draft
lang: zh-TW
canonical_path: docs/diagnostics/APDDD1023.md
---

# APDDD1023：非 HTTP 交付入口不得直接建立 Handler 或 Use Case

## 目的與預設嚴重性

gRPC 服務與背景服務接收已組裝的 Use Case 介面。Composition Root 決定實作及依賴生命週期。

| 項目 | 值 |
| --- | --- |
| Diagnostic ID | `APDDD1023` |
| Descriptor 標題 | `Delivery entry point must not construct handlers or Use Cases` |
| 類別 | `Architecture` |
| 預設嚴重性 | `error` |
| 啟用條件 | 選用 `delivery` 或個別啟用規則 |
| 回報位置 | 物件建構的型別名稱或目標型別推斷的 `new()` 位置 |

## 設計理由與取捨

入口自行建構具體 Use Case 或 Handler 會固定應用實作及其協作者，讓容器註冊與測試替換失去作用。顯式注入增加介面與註冊步驟，也讓同一流程可由 HTTP、gRPC 或背景工作呼叫。此規則和 HTTP 的 APDDD1006 共用判定。 [交付入口的設計理由](../product/rule-design-rationale.md#delivery) · [APDDD1006](APDDD1006.md)

## 適用範圍與觸發條件

適用於取得 `grpc-service` 或 `background-service` 角色的具體 class／record。gRPC 服務繼承具 `Grpc.Core.Api` 中 `Grpc.Core.BindServiceMethodAttribute` 的基底。背景服務繼承 `Microsoft.Extensions.Hosting.Abstractions` 中的 `Microsoft.Extensions.Hosting.BackgroundService`。自有入口可在 `Role` 指定精確 metadata name 與 assembly。抽象類別及 generated code 排除。

由物件建構運算式的 Roslyn 型別辨識 `handler` 和 `use-case`，包含顯式 `new T(...)` 與目標型別推斷的 `new()`。輸入 DTO、傳輸回覆或其他未取得上述角色的型別可以建構。

## 違規範例

以下範例選用 `delivery`，並保留預設名稱慣例。

```csharp
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Hosting;

public sealed class FlushUseCase
{
    public Task ExecuteAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}

public sealed class OrderWorker : BackgroundService
{
    protected override Task ExecuteAsync(CancellationToken stoppingToken)
    {
        FlushUseCase useCase = new();
        return useCase.ExecuteAsync(stoppingToken);
    }
}
```

## 合規範例

```csharp
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Hosting;

public interface IFlushUseCase
{
    Task ExecuteAsync(CancellationToken cancellationToken);
}

public sealed class OrderWorker(IFlushUseCase useCase) : BackgroundService
{
    protected override Task ExecuteAsync(CancellationToken stoppingToken) =>
        useCase.ExecuteAsync(stoppingToken);
}
```

## 修正指引

在 Composition Root 組裝具體 Use Case，入口由建構式接收其介面。背景工作若使用有範圍的服務，確保協作者在實際工作 scope 內建立及釋放。

## 已知限制與例外

反射、動態工廠、容器解析及外部方法內部建構超出此規則的物件建構判定。生命週期與實際派送另由執行期驗證。

使用 `Expected` 時，可從 APDDD0002 檢視宣告的適用、停用或未評估狀態。`applicable` 表示符合角色與宣告適用條件。 [評估範圍手冊](APDDD0002.md)

## 設定與 Suppression

在送入編譯器的 AdditionalFiles 設定 `profiles="delivery"`，或在 XML 用 `<Rule id="APDDD1023" enabled="true" />` 啟用個別規則。`.editorconfig` 可設定已啟用規則的嚴重性。臨時例外可在最小範圍使用 `#pragma warning disable APDDD1023` 與 `#pragma warning restore APDDD1023` 並記錄理由。 [設定與優先序](../product/analyzer-policy.md)

```ini
[*.cs]
dotnet_diagnostic.APDDD1023.severity = error
```

## 對應實作與測試

- [規則目錄](../../rules/catalog.xml)
- [DeliveryComplianceAnalyzer.cs](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.0/src/Analyzers/ArchPrecept.Analyzers.Core/DeliveryComplianceAnalyzer.cs) · [DeliveryBoundaryChecks.cs](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.0/src/Analyzers/ArchPrecept.Analyzers.Core/DeliveryBoundaryChecks.cs)
- [DeliveryComplianceAnalyzerTests.cs](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.0/tests/Analyzers/ArchPrecept.Analyzers.Core.Tests/DeliveryComplianceAnalyzerTests.cs) · [套件 consumer 驗證](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.0/eng/Test-PackageConsumer.ps1)
