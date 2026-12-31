---
title: "APDDD1014：Controller 必須依賴 Use Case 邊界"
diagnostic_id: APDDD1014
document_version: 0.6
status: draft
lang: zh-TW
canonical_path: docs/diagnostics/APDDD1014.md
---

# APDDD1014：Controller 必須依賴 Use Case 邊界

[.NET 的觸發條件與範例](#適用範圍與觸發條件) · [Rust 0.1.0 候選版（部分支援）](#rust-的判定與限制)

## 目的與預設嚴重性

已經把 `new` 移出控制器，改成從建構子接收 `IOrderRepository`，為什麼還是會出錯？

呼叫端雖然不用再建立儲存庫，卻仍然要由控制器決定先載入哪筆訂單、何時確認和儲存。這條規則會指出建構子中讓控制器直接接手這些工作的相依物件。

`legacy` 和 `framework` 規則組都會啟用這條規則，預設嚴重性為錯誤（`error`）。

## 設計理由與取捨

若網頁和背景工作都能確認訂單，透過同一個使用案例，就能共用檢查、變更與儲存的順序。代價是只有一行查詢的端點也可能需要一個使用案例。對確實只讀取資料的控制器，ArchPrecept 另提供需要明確啟用的純查詢例外。[控制器與應用流程的分工](../product/rule-design-rationale.md#http)

## 適用範圍與觸發條件

檢查已辨識為控制器的非抽象類別及記錄類別。分析器可以透過 ASP.NET Core 的 `ControllerBase`、明確的 `controller` 角色設定，或啟用的命名慣例辨識控制器。

分析器逐一檢查執行個體建構子的參數，包含主要建構子。以下角色會收到診斷。

- 處理常式（`handler`）、訊息匯流排（`bus`）、領域事件分派器（`domain-event-dispatcher`）及領域服務（`domain-service`）。
- 儲存庫（`repository`）與查詢服務（`query-service`）。只有這一組能在符合下列條件時取得例外。

**純查詢例外怎麼判斷？**

控制器必須由 `PureQuery` 明確指定，且注入的型別必須是可辨識的查詢儲存庫或查詢服務。分析器會檢查建構子實際接收的型別，包含繼承的公開成員。

- 不能混入聚合根儲存庫、相容儲存庫、泛型儲存庫、整合事件發布器或寄件匣角色。
- 公開方法不能是靜態方法、以參考傳遞參數或回傳結果，也不能使用[規則認定的寫入名稱](APDDD1001.md)，例如 `Save`、`Update`。
- 公開事件、可改寫欄位、可公開設定的屬性、靜態屬性及以參考回傳的屬性，都會使例外失效。
- 若回傳值、欄位或屬性讓呼叫端取得實體、儲存庫或其他已辨識的服務能力，也無法取得例外。陣列元素與泛型引數會繼續檢查。相關型別無法解析時，分析器不會放行。

因此，同一個實作若同時提供讀取與寫入，注入只提供查詢的介面，和注入完整的具體類別，可能得到不同結果。

## 違規範例

在預設的 `legacy` 命名慣例下，`IOrderRepository` 會被辨識為儲存庫。即使還沒寫端點方法，建構子參數就會收到診斷。

```csharp
using Microsoft.AspNetCore.Mvc;

public interface IOrderRepository
{
    void Save(int orderId);
}

[ApiController]
[Route("orders")]
public sealed class OrdersController : ControllerBase
{
    private readonly IOrderRepository orders;

    public OrdersController(IOrderRepository orders) => this.orders = orders;
}
```

## 合規範例

控制器接收處理確認訂單流程的介面，儲存庫由使用案例或其協作者使用。

```csharp
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;

public interface IConfirmOrderUseCase
{
    Task ExecuteAsync(int orderId, CancellationToken cancellationToken);
}

[ApiController]
[Route("orders")]
public sealed class OrdersController(IConfirmOrderUseCase confirmOrder) : ControllerBase
{
    [HttpPost("{id:int}/confirm")]
    public Task Confirm(int id, CancellationToken cancellationToken) =>
        confirmOrder.ExecuteAsync(id, cancellationToken);
}
```

## 修正指引

先依端點的目的決定要呼叫什麼操作，例如確認訂單或取消訂單。將領域判斷、資料讀寫與事件派送移到應用流程，再將控制器建構子的相依改為對應的使用案例介面。若只有查詢需求，可依下方設定檢查是否適用例外。

## 已知限制與例外

這條規則針對指定角色的建構子參數。沒有診斷，仍然可能完全沒有注入或呼叫使用案例。欄位、屬性、端點方法參數、執行時的容器解析及查詢方法內部的副作用都不在這項檢查內。抽象控制器和工具產生的程式碼會略過。

`PureQuery` 不會免除直接操作資料庫的 [APDDD1005](APDDD1005.md)，也不適用於 gRPC 與背景服務的 [APDDD1024](APDDD1024.md)。

## 設定與 Suppression

使用 `legacy`、`framework` 規則組或單獨啟用 `APDDD1014`。若 `My.Api` 組件中的 `My.Api.ProductQueryController` 確實只負責讀取資料，可在[分析器設定檔](../product/analyzer-policy.md)加入以下選擇。

```xml
<ArchPrecept version="1" profiles="web-api,framework">
  <PureQuery type="My.Api.ProductQueryController" assembly="My.Api" enabled="true" />
</ArchPrecept>
```

此設定只適用於指定的控制器，不會延伸至衍生類別，也無法只指定某個端點方法。若要撤回共用設定，可在專案設定檔使用相同的 `type` 與 `assembly`，將 `enabled` 改成 `false`。無法唯一解析或選到非控制器型別時會收到 [APDDD0001](APDDD0001.md)。

規則啟用後，可在 `.editorconfig` 的 `[*.cs]` 區段設定 `dotnet_diagnostic.APDDD1014.severity`。若只需略過一段程式碼，請依[局部抑制範例](README.md#調整嚴重性與局部抑制)限定範圍並註明原因。

## Rust 的判定與限制

`controller` 的建構操作若接收 `Handler` 或 `Store`，改成接收對應的使用案例。這裡檢查的是建構參數，沒有套用 .NET 的 `PureQuery` 設定，也無法由此推論實際呼叫順序。

[受檢角色與限制](https://github.com/YuChia-Wei/ArchPrecept/blob/main/docs/rust/diagnostics.md#http-與背景服務) · [設定與停用規則](https://github.com/YuChia-Wei/ArchPrecept/blob/main/docs/rust/getting-started.md#選取規則與設定嚴重性)

## 對應實作與測試

**.NET 分析器**

- 檢查邏輯見 [ControllerComplianceAnalyzer.cs](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/src/Analyzers/ArchPrecept.Analyzers.Core/ControllerComplianceAnalyzer.cs)、[DeliveryBoundaryChecks.cs](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/src/Analyzers/ArchPrecept.Analyzers.Core/DeliveryBoundaryChecks.cs)、[RepositoryPortView.cs](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/src/Analyzers/ArchPrecept.Analyzers.Core/RepositoryPortView.cs)、[RoleClassifier.cs](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/src/Analyzers/ArchPrecept.Analyzers.Core/RoleClassifier.cs)、[AnalyzerConfiguration.cs](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/src/Analyzers/ArchPrecept.Analyzers.Core/AnalyzerConfiguration.cs)。
- 測試案例見 [ControllerComplianceAnalyzerTests.cs](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/tests/Analyzers/ArchPrecept.Analyzers.Core.Tests/ControllerComplianceAnalyzerTests.cs)、[RepositoryPortViewTests.cs](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/tests/Analyzers/ArchPrecept.Analyzers.Core.Tests/RepositoryPortViewTests.cs)、[ApplicationBoundaryPrecisionTests.cs](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/tests/Analyzers/ArchPrecept.Analyzers.Core.Tests/ApplicationBoundaryPrecisionTests.cs)。
- [規則目錄](../../rules/catalog.xml) 中的 `AP-HTTP-004` 對應 `APDDD1014`。
- [套件安裝驗證](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/eng/Test-PackageConsumer.ps1)

**Rust 候選版**

[判定邏輯](https://github.com/YuChia-Wei/ArchPrecept/blob/main/src/rust/crates/archprecept-analyzers-core/src/boundary.rs) · [測試案例](https://github.com/YuChia-Wei/ArchPrecept/blob/main/src/rust/crates/archprecept-analyzers-core/tests/application.rs)
