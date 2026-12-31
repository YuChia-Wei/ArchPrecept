---
title: "APDDD1016：Use Case 相依項目被禁止"
diagnostic_id: APDDD1016
document_version: 0.6
status: draft
lang: zh-TW
canonical_path: docs/diagnostics/APDDD1016.md
---

# APDDD1016：Use Case 相依項目被禁止

[.NET 的觸發條件與範例](#適用範圍與觸發條件) · [Rust 0.1.0 候選版（部分支援）](#rust-的判定與限制)

## 目的與預設嚴重性

下單和補貨都需要預留庫存，為什麼 `PlaceOrderUseCase` 不能直接注入 `IReserveInventoryUseCase`？

若直接呼叫另一個完整的使用案例，下單流程也會跟著執行對方負責的步驟。兩邊真正需要共用的，可能只有「替這筆訂單預留庫存」這個操作。

`legacy` 和 `framework` 規則組都會啟用這條規則，預設嚴重性為錯誤（`error`）。

## 設計理由與取捨

依[相依方向](../product/methodology-references.md#s2)，應用程式可以透過自己定義的介面表達需要的能力，把傳輸和訊息框架留在外層。ArchPrecept 也限制使用案例直接依賴其他使用案例，讓一個流程有明確的協調者。

為了重用預留庫存的行為，需要另外劃分領域服務或專用介面的責任，避免把另一個流程原封不動地搬過來。[應用流程的設計理由](../product/rule-design-rationale.md#application)

## 適用範圍與觸發條件

分析器檢查使用案例的類別、結構及記錄型別，包含抽象類別中實際宣告的成員。下列相依會受到檢查。

- 其他使用案例（`use-case`）。
- 傳輸框架型別（`transport`）。內建辨識會核對組件及命名空間，涵蓋 ASP.NET Core、Wolverine、MediatR，以及來自 `Grpc.Core.Api` 的 `Grpc.Core` 型別。
- 訊息匯流排（`bus`），例如 `Wolverine.IMessageBus` 或 `MediatR.IMediator`。啟用命名慣例時，也可能依名稱辨識。

欄位、屬性、建構子、一般方法與明確介面實作的參數，會依直接宣告的型別檢查。方法呼叫會另外檢查接收物件的型別，或靜態方法所屬的型別。呼叫自己型別的方法會略過。因此，相依宣告和實際呼叫可能各收到一筆診斷。

## 違規範例

下例採用預設命名慣例。`PlaceOrderUseCase` 直接接收另一個使用案例，又在 `ExecuteAsync` 裡呼叫它。這兩個位置都會收到診斷。

```csharp
using System.Threading;
using System.Threading.Tasks;

public interface IReserveInventoryUseCase
{
    Task ExecuteAsync(int orderId, CancellationToken cancellationToken);
}

public sealed class PlaceOrderUseCase(IReserveInventoryUseCase reserveInventory)
{
    public Task ExecuteAsync(int orderId, CancellationToken cancellationToken) =>
        reserveInventory.ExecuteAsync(orderId, cancellationToken);
}
```

## 合規範例

將共用的預留庫存操作定義成專用介面。下例只展示下單流程如何使用這項能力，其他步驟省略。

```csharp
using System.Threading;
using System.Threading.Tasks;

public interface IInventoryReservation
{
    Task ReserveAsync(int orderId, CancellationToken cancellationToken);
}

public sealed class PlaceOrderUseCase(IInventoryReservation inventory)
{
    public Task ExecuteAsync(int orderId, CancellationToken cancellationToken) =>
        inventory.ReserveAsync(orderId, cancellationToken);
}
```

## 修正指引

先確認相依物件實際提供的是哪個操作。若是共用的領域判斷，交給合適的領域服務。若是外部服務，讓應用程式定義所需介面，外層再負責串接。HTTP 與 gRPC 資料請先在[交付入口](../product/rule-design-rationale.md#delivery)轉換，避免把框架型別傳入使用案例。

需要分派領域事件或發布整合事件時，可使用 `ArchPrecept.Contracts.Application.IDomainEventDispatcher`、`ArchPrecept.Contracts.Application.Messaging.IIntegrationEventPublisher`，或明確指定 `domain-event-dispatcher`、`integration-event-publisher`、`outbox-port` 角色。

## 已知限制與例外

具備明確應用程式契約的事件分派器，不會單純因為名稱以 `Dispatcher` 結尾就被當成訊息匯流排。若同一型別又混入匯流排、傳輸框架或其他使用案例契約，仍可能違規。同名的自訂型別也不會自動取得官方契約的待遇。

分析器不會展開任意泛型包裝、追蹤反射或執行時服務解析，也不會重查外部基底類別未在本型別重新宣告的成員。工具產生的程式碼會略過。符合事件介面並不能保證交易成功、訊息可靠送達，或寄件匣實作正確。

## 設定與 Suppression

在[分析器設定檔](../product/analyzer-policy.md)選用 `legacy` 或 `framework`，或以 `<Rule id="APDDD1016" enabled="true" />` 單獨啟用這條規則。

規則啟用後，可在 `.editorconfig` 的 `[*.cs]` 區段設定 `dotnet_diagnostic.APDDD1016.severity`。若只需略過一段程式碼，請依[局部抑制範例](README.md#調整嚴重性與局部抑制)限定範圍並註明原因。

## Rust 的判定與限制

若 `use-case` 的欄位或方法參數引用另一個使用案例、`bus` 或 `transport`，請把傳輸資料留在入口，將共用行為移到適當的服務。只有已辨識的目標才會參與判定。

[受檢角色與限制](https://github.com/YuChia-Wei/ArchPrecept/blob/main/docs/rust/diagnostics.md#應用操作儲存與轉換) · [設定與停用規則](https://github.com/YuChia-Wei/ArchPrecept/blob/main/docs/rust/getting-started.md#選取規則與設定嚴重性)

## 對應實作與測試

**.NET 分析器**

- 檢查邏輯見 [UseCaseServiceProviderInjectionAnalyzer.cs](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/src/Analyzers/ArchPrecept.Analyzers.Core/UseCaseServiceProviderInjectionAnalyzer.cs)、[RoleClassifier.cs](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/src/Analyzers/ArchPrecept.Analyzers.Core/RoleClassifier.cs)、[AnalyzerConfiguration.cs](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/src/Analyzers/ArchPrecept.Analyzers.Core/AnalyzerConfiguration.cs)。
- 測試案例見 [UseCaseServiceProviderInjectionAnalyzerTests.cs](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/tests/Analyzers/ArchPrecept.Analyzers.Core.Tests/UseCaseServiceProviderInjectionAnalyzerTests.cs)、[DeliveryComplianceAnalyzerTests.cs](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/tests/Analyzers/ArchPrecept.Analyzers.Core.Tests/DeliveryComplianceAnalyzerTests.cs)、[SharedRoleIntegrationTests.cs](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/tests/Analyzers/ArchPrecept.Analyzers.Core.Tests/SharedRoleIntegrationTests.cs)、[ApplicationBoundaryPrecisionTests.cs](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/tests/Analyzers/ArchPrecept.Analyzers.Core.Tests/ApplicationBoundaryPrecisionTests.cs)。
- [規則目錄](../../rules/catalog.xml) 中的 `AP-USECASE-002` 對應 `APDDD1016`。
- [套件安裝驗證](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/eng/Test-PackageConsumer.ps1)

**Rust 候選版**

[判定邏輯](https://github.com/YuChia-Wei/ArchPrecept/blob/main/src/rust/crates/archprecept-analyzers-core/src/boundary.rs) · [測試案例](https://github.com/YuChia-Wei/ArchPrecept/blob/main/src/rust/crates/archprecept-analyzers-core/tests/application.rs)
