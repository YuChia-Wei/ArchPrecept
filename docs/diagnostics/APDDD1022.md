---
title: "APDDD1022：非 HTTP 交付入口不得直接存取持久化"
diagnostic_id: APDDD1022
document_version: 0.1
status: draft
lang: zh-TW
canonical_path: docs/diagnostics/APDDD1022.md
---

# APDDD1022：非 HTTP 交付入口不得直接存取持久化

## 目的與預設嚴重性

gRPC 服務與背景服務透過應用邊界觸發工作，將資料存取與交易安排交給 Use Case 及其下游 Port／Adapter。

| 項目 | 值 |
| --- | --- |
| Diagnostic ID | `APDDD1022` |
| Descriptor 標題 | `Delivery entry point must not access persistence directly` |
| 類別 | `Architecture` |
| 預設嚴重性 | `error` |
| 啟用條件 | 選用 `delivery` 或個別啟用規則 |
| 回報位置 | `DbContext` 型別使用或持久化寫入 API 呼叫 |

## 設計理由與取捨

入口若自行持有 `DbContext` 或保存資料，從另一宿主重用同一流程時容易漏掉必要的交易及資料操作。經由 Use Case 讓流程與持久化協作可以從不同入口重用，代價是需要應用契約、儲存 Port 與資料轉換。此規則和 HTTP 的 APDDD1005 共用判定。 [交付入口的設計理由](../product/rule-design-rationale.md#delivery) · [APDDD1005](APDDD1005.md)

## 適用範圍與觸發條件

適用於取得 `grpc-service` 或 `background-service` 角色的具體 class／record。gRPC 服務繼承具 `Grpc.Core.Api` 中 `Grpc.Core.BindServiceMethodAttribute` 的基底。背景服務繼承 `Microsoft.Extensions.Hosting.Abstractions` 中的 `Microsoft.Extensions.Hosting.BackgroundService`。自有入口可在 `Role` 指定精確 metadata name 與 assembly。抽象類別及 generated code 排除。

檢查入口自身語法中對已辨識 `db-context` 型別的使用，以及呼叫相應契約宣告的 `SaveChanges`／`SaveChangesAsync`。另檢查 `db-context`／`db-set` 契約宣告的 `Add`／`AddAsync`／`Update`／`Remove`。判定依方法符號、真正的 override 或相應介面實作。

## 違規範例

以下範例選用 `delivery`，並保留預設名稱慣例。

```csharp
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Hosting;

public sealed class OrderWorker(DbContext store) : BackgroundService
{
    protected override Task ExecuteAsync(CancellationToken stoppingToken) =>
        store.SaveChangesAsync(stoppingToken);
}
```

## 合規範例

```csharp
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Hosting;

public interface IFlushOrdersUseCase
{
    Task ExecuteAsync(CancellationToken cancellationToken);
}

public sealed class OrderWorker(IFlushOrdersUseCase useCase) : BackgroundService
{
    protected override Task ExecuteAsync(CancellationToken stoppingToken) =>
        useCase.ExecuteAsync(stoppingToken);
}
```

## 修正指引

將資料庫寫入移入負責該流程的 Use Case 所使用的 Repository／Unit of Work。入口只傳入必要的資料與取消參數。自有儲存抽象可精確映射 `db-context` 或 `db-set` 角色。

## 已知限制與例外

檢查入口宣告自身，巢狀型別依自身角色判定。自訂 SQL、其他 I/O 機制、任意跨方法資料流及交易結果需要各自的驗證。

使用 `Expected` 時，可從 APDDD0002 檢視宣告的適用、停用或未評估狀態。`applicable` 表示符合角色與宣告適用條件。 [評估範圍手冊](APDDD0002.md)

## 設定與 Suppression

在送入編譯器的 AdditionalFiles 設定 `profiles="delivery"`，或在 XML 用 `<Rule id="APDDD1022" enabled="true" />` 啟用個別規則。`.editorconfig` 可設定已啟用規則的嚴重性。臨時例外可在最小範圍使用 `#pragma warning disable APDDD1022` 與 `#pragma warning restore APDDD1022` 並記錄理由。 [設定與優先序](../product/analyzer-policy.md)

```ini
[*.cs]
dotnet_diagnostic.APDDD1022.severity = error
```

## 對應實作與測試

- [規則目錄](../../rules/catalog.xml)
- [DeliveryComplianceAnalyzer.cs](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.1.0/src/Analyzers/ArchPrecept.Analyzers.Core/DeliveryComplianceAnalyzer.cs) · [DeliveryBoundaryChecks.cs](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.1.0/src/Analyzers/ArchPrecept.Analyzers.Core/DeliveryBoundaryChecks.cs)
- [DeliveryComplianceAnalyzerTests.cs](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.1.0/tests/Analyzers/ArchPrecept.Analyzers.Core.Tests/DeliveryComplianceAnalyzerTests.cs) · [套件 consumer 驗證](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.1.0/eng/Test-PackageConsumer.ps1)
