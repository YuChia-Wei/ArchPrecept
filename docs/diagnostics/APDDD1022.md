---
title: "APDDD1022：非 HTTP 交付入口不得直接存取持久化"
diagnostic_id: APDDD1022
document_version: 0.2
status: draft
lang: zh-TW
canonical_path: docs/diagnostics/APDDD1022.md
---

# APDDD1022：非 HTTP 交付入口不得直接存取持久化

[.NET 的觸發條件與範例](#適用範圍與觸發條件) · [Rust 0.1.0 候選版（部分支援）](#rust-的判定與限制)

## 目的與預設嚴重性

背景服務要把一批訂單存回資料庫，可以直接在 `ExecuteAsync` 呼叫 `SaveChangesAsync` 嗎？

如果儲存流程放在背景服務內，改由 gRPC 觸發同一個工作時，也得知道哪些資料需要一併保存。這條規則會指出入口直接使用資料庫物件或執行已知寫入操作的位置。

預設為錯誤（`error`）。需選用 `delivery` 規則組或單獨啟用這條規則。只繼承服務基底類別不會啟用檢查。

## 設計理由與取捨

讓背景服務安排何時執行，使用案例決定本次要處理哪些訂單、何時儲存。不同入口才能共用相同的處理順序、失敗處理與交易安排。這需要另外定義應用程式與儲存庫之間的介面。[交付入口的設計理由](../product/rule-design-rationale.md#delivery)

## 適用範圍與觸發條件

適用於已辨識為下列入口的具體類別或記錄類別。

- gRPC 服務（`grpc-service`）的基底類別套用了 `Grpc.Core.Api` 組件的 `Grpc.Core.BindServiceMethodAttribute`。
- 背景服務（`background-service`）繼承 `Microsoft.Extensions.Hosting.Abstractions` 組件的 `Microsoft.Extensions.Hosting.BackgroundService`。
- 專案也可以用 `Role` 指定自己的入口契約，明確填寫型別的完整名稱與組件。

分析器會分開檢查入口對 `db-context` 型別的引用，以及下列執行個體方法的呼叫。

- `db-context` 契約的 `SaveChanges`、`SaveChangesAsync`。
- `db-context` 或 `db-set` 契約的 `Add`、`AddAsync`、`Update`、`Remove`。

判斷時會核對方法宣告、覆寫關係和介面實作。HTTP 控制器對應的檢查是 [APDDD1005](APDDD1005.md)。

## 違規範例

下例選用 `delivery` 規則組，使用 .NET 背景服務與 Entity Framework Core。建構子接收 `DbContext`，執行時又直接用 `store` 呼叫儲存方法，這幾個位置會分別受到檢查。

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

把儲存訂單的工作交給使用案例。背景服務仍然負責傳遞宿主要求停止工作的取消權杖。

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

把資料庫操作移到儲存庫實作，讓使用案例安排資料讀寫。入口只負責處理請求、排程和取消。組裝背景服務時，還要確認使用案例及其相依物件的生命週期適合這項工作。

## 已知限制與例外

只分析入口本身，巢狀型別依自己的角色另外判斷。抽象類別與工具產生的程式碼會略過，手寫的服務實作仍可透過產生的基底類別被辨識。

無關的同名方法、任意 SQL、其他資料存取工具及跨方法的間接寫入都可能超出範圍。分析器無法證明資料已寫入或交易成功。

## 設定與 Suppression

上述範例使用的[專案設定](../product/analyzer-policy.md)會啟用三條非 HTTP 入口規則，保留預設的命名慣例。

```xml
<ArchPrecept version="1" profiles="delivery" />
```

若只想開啟本項檢查，可以在現有的 `ArchPrecept` 元素內加入 `<Rule id="APDDD1022" enabled="true" />`。若設定了 `Expected`，可從 [APDDD0002](APDDD0002.md) 核對服務角色與適用條件。

規則啟用後，可在 `.editorconfig` 的 `[*.cs]` 區段設定 `dotnet_diagnostic.APDDD1022.severity`。若只需略過一段程式碼，請依[局部抑制範例](README.md#調整嚴重性與局部抑制)限定範圍並註明原因。

## Rust 的判定與限制

`grpc-service` 或 `background-service` 中的 `Option<Session>` 也可能引用 `db-context`。請把持久化操作移到儲存庫。Rust 的檢查限於能解析的型別、約束和運算式參考。

[受檢角色與限制](https://github.com/YuChia-Wei/ArchPrecept/blob/main/docs/rust/diagnostics.md#http-與背景服務) · [設定與停用規則](https://github.com/YuChia-Wei/ArchPrecept/blob/main/docs/rust/getting-started.md#選取規則與設定嚴重性)

## 對應實作與測試

**.NET 分析器**

- 檢查邏輯見 [DeliveryComplianceAnalyzer.cs](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/src/Analyzers/ArchPrecept.Analyzers.Core/DeliveryComplianceAnalyzer.cs)、[DeliveryBoundaryChecks.cs](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/src/Analyzers/ArchPrecept.Analyzers.Core/DeliveryBoundaryChecks.cs)、[PersistenceWriteFacts.cs](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/src/Analyzers/ArchPrecept.Analyzers.Core/PersistenceWriteFacts.cs)、[RoleClassifier.cs](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/src/Analyzers/ArchPrecept.Analyzers.Core/RoleClassifier.cs)。
- 測試案例見 [DeliveryComplianceAnalyzerTests.cs](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/tests/Analyzers/ArchPrecept.Analyzers.Core.Tests/DeliveryComplianceAnalyzerTests.cs)。
- [規則目錄](../../rules/catalog.xml) 中的 `AP-DELIVERY-001` 對應 `APDDD1022`。
- [套件安裝驗證](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/eng/Test-PackageConsumer.ps1)

**Rust 候選版**

[判定邏輯](https://github.com/YuChia-Wei/ArchPrecept/blob/main/src/rust/crates/archprecept-analyzers-core/src/diagnostics.rs) · [測試案例](https://github.com/YuChia-Wei/ArchPrecept/blob/main/src/rust/crates/archprecept-analyzers-core/tests/application.rs)
