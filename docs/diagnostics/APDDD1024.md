---
title: "APDDD1024：非 HTTP 交付入口必須依賴 Use Case 邊界"
diagnostic_id: APDDD1024
document_version: 0.2
status: draft
lang: zh-TW
canonical_path: docs/diagnostics/APDDD1024.md
---

# APDDD1024：非 HTTP 交付入口必須依賴 Use Case 邊界

[.NET 的觸發條件與範例](#適用範圍與觸發條件) · [Rust 0.1.0 候選版（部分支援）](#rust-的判定與限制)

## 目的與預設嚴重性

背景服務已經用建構子接收儲存庫，為什麼還要再加一個使用案例？

改用建構子注入只解決了誰負責建立儲存庫。若背景服務還是直接呼叫 `SaveAsync`，它仍然要知道什麼時候可以保存訂單。這條規則會指出讓入口直接安排業務流程的相依型別。

預設為錯誤（`error`）。需選用 `delivery` 規則組或單獨啟用這條規則。只繼承服務基底類別不會啟用檢查。

## 設計理由與取捨

如果背景服務和 gRPC 服務都能執行相同工作，讓它們呼叫同一個使用案例，就能把驗證、資料存取和事件分派的順序集中在一處。即使流程很短，也要為它定義一個可供入口呼叫的操作。[交付入口的設計理由](../product/rule-design-rationale.md#delivery)

## 適用範圍與觸發條件

適用於已辨識為下列入口的具體類別或記錄類別。

- gRPC 服務（`grpc-service`）的基底類別套用了 `Grpc.Core.Api` 組件的 `Grpc.Core.BindServiceMethodAttribute`。
- 背景服務（`background-service`）繼承 `Microsoft.Extensions.Hosting.Abstractions` 組件的 `Microsoft.Extensions.Hosting.BackgroundService`。
- 專案也可以用 `Role` 指定自己的入口契約，明確填寫型別的完整名稱與組件。

逐一檢查執行個體建構子的參數，包含主要建構子。參數符合下列任一角色時，就會在該參數上回報。

- 處理常式（`handler`）或訊息匯流排（`bus`）。
- 領域事件分派器（`domain-event-dispatcher`）或領域服務（`domain-service`）。
- 儲存庫（`repository`，包含查詢儲存庫）或查詢服務（`query-service`）。

即使內容只有查詢，HTTP 控制器的 [`PureQuery` 例外](APDDD1014.md) 也不適用於這兩種入口。

## 違規範例

下例選用 `delivery` 並保留預設命名慣例。`IOrderRepository` 是儲存庫，診斷會標在主要建構子的 `orders` 參數。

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

入口接收的相依改成儲存訂單的使用案例，至於何時可以寫入，由使用案例協調。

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

把儲存、事件派送與領域服務的呼叫移到對應的使用案例或其協作者。檢查所有建構子，讓入口只接收執行這項工作所需的介面。若改由入口自行建立使用案例，還會受到 [APDDD1023](APDDD1023.md) 檢查。

## 已知限制與例外

只檢查建構子參數直接呈現的角色。屬性注入、任意包裝型別、反射和執行時的服務解析都不在範圍內。沒有診斷也不能據此推知使用案例實際被呼叫了幾次。抽象類別與工具產生的程式碼會略過。

## 設定與 Suppression

上述範例使用的[專案設定](../product/analyzer-policy.md)會啟用三條非 HTTP 入口規則，保留預設的命名慣例。

```xml
<ArchPrecept version="1" profiles="delivery" />
```

若只想開啟本項檢查，可以在現有的 `ArchPrecept` 元素內加入 `<Rule id="APDDD1024" enabled="true" />`。若設定了 `Expected`，可從 [APDDD0002](APDDD0002.md) 核對服務角色與適用條件。

規則啟用後，可在 `.editorconfig` 的 `[*.cs]` 區段設定 `dotnet_diagnostic.APDDD1024.severity`。若只需略過一段程式碼，請依[局部抑制範例](README.md#調整嚴重性與局部抑制)限定範圍並註明原因。

## Rust 的判定與限制

`background-service` 的 `Worker::new(bus, read)` 若接收已對應的 `bus`，請把通訊責任移到轉接器，讓服務接收使用案例。`grpc-service` 同樣檢查建構參數，不會追蹤完整呼叫鏈。

[受檢角色與限制](https://github.com/YuChia-Wei/ArchPrecept/blob/main/docs/rust/diagnostics.md#http-與背景服務) · [設定與停用規則](https://github.com/YuChia-Wei/ArchPrecept/blob/main/docs/rust/getting-started.md#選取規則與設定嚴重性)

## 對應實作與測試

**.NET 分析器**

- 檢查邏輯見 [DeliveryComplianceAnalyzer.cs](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/src/Analyzers/ArchPrecept.Analyzers.Core/DeliveryComplianceAnalyzer.cs)、[DeliveryBoundaryChecks.cs](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/src/Analyzers/ArchPrecept.Analyzers.Core/DeliveryBoundaryChecks.cs)、[RoleClassifier.cs](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/src/Analyzers/ArchPrecept.Analyzers.Core/RoleClassifier.cs)。
- 測試案例見 [DeliveryComplianceAnalyzerTests.cs](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/tests/Analyzers/ArchPrecept.Analyzers.Core.Tests/DeliveryComplianceAnalyzerTests.cs)。
- [規則目錄](../../rules/catalog.xml) 中的 `AP-DELIVERY-003` 對應 `APDDD1024`。
- [套件安裝驗證](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/eng/Test-PackageConsumer.ps1)

**Rust 候選版**

[判定邏輯](https://github.com/YuChia-Wei/ArchPrecept/blob/main/src/rust/crates/archprecept-analyzers-core/src/boundary.rs) · [測試案例](https://github.com/YuChia-Wei/ArchPrecept/blob/main/src/rust/crates/archprecept-analyzers-core/tests/application.rs)
