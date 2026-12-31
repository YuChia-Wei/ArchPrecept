---
title: "APDDD1006：Controller 不應直接建立 Handler 或 Use Case（Controller should not construct handlers or use cases）"
diagnostic_id: APDDD1006
document_version: 0.6
status: draft
lang: zh-TW
canonical_path: docs/diagnostics/APDDD1006.md
---

# APDDD1006：Controller 不應直接建立 Handler 或 Use Case

[.NET 的觸發條件與範例](#適用範圍與觸發條件) · [Rust 0.1.0 候選版（部分支援）](#rust-的判定與限制)

## 目的與預設嚴重性

控制器已經把確認訂單的工作交給使用案例，為什麼 `new ConfirmOrderUseCase()` 仍然會出錯？

這個寫法讓控制器同時決定要使用哪一個實作，以及如何建立它。即使應用程式已經註冊了另一個實作，這個端點仍然會自行建立原來的類別。

`legacy` 和 `web-api` 規則組都會啟用這條規則，預設嚴重性為錯誤（`error`）。

## 設計理由與取捨

讓控制器接收組裝好的使用案例，測試時就能替換執行訂單流程的物件。正式執行時，使用案例和相依服務的建立方式也能在應用程式啟動時集中設定。代價是需要維護介面、註冊和生命週期。[交付入口與物件組裝的分工](../product/rule-design-rationale.md#application)

## 適用範圍與觸發條件

檢查已辨識為控制器的非抽象類別及記錄類別。分析器可以透過 ASP.NET Core 的 `ControllerBase`、明確的 `controller` 角色設定，或啟用的命名慣例辨識控制器。

只要控制器直接建立已辨識為處理常式（`handler`）或使用案例（`use-case`）的型別，就會回報。`new ConfirmOrderUseCase()` 會標示型別名稱。若寫成 `ConfirmOrderUseCase operation = new();`，則會標示 `new()`。巢狀型別自行判斷角色。

## 違規範例

這裡用預設的 `legacy` 命名慣例辨識 `ConfirmOrderUseCase`。實際的訂單處理省略，問題在於物件由控制器建立。

```csharp
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;

public sealed class ConfirmOrderUseCase
{
    public Task ExecuteAsync(int orderId, CancellationToken cancellationToken) =>
        Task.CompletedTask;
}

[ApiController]
[Route("orders")]
public sealed class OrdersController : ControllerBase
{
    [HttpPost("{id:int}/confirm")]
    public Task Confirm(int id, CancellationToken cancellationToken)
    {
        ConfirmOrderUseCase operation = new();
        return operation.ExecuteAsync(id, cancellationToken);
    }
}
```

## 合規範例

改由建構子接收使用案例介面，控制器保留參數轉換與呼叫工作。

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

先找出由控制器建立的具體類別。讓它實作代表這個流程的使用案例介面，在應用程式的組裝位置註冊實作，再透過建構子取得介面。若原本建立的是處理常式，請一併檢視 [APDDD1014](APDDD1014.md)，直接注入處理常式仍可能違規。

## 已知限制與例外

可以建立一般輸入、回應或資料傳輸物件，只要它們沒有被辨識為受限角色。分析器不追蹤工廠方法、反射、容器解析和其他方法內部如何建立物件。物件生命週期與實際呼叫順序仍須另外驗證。gRPC 和背景服務的對應檢查見 [APDDD1023](APDDD1023.md)。抽象控制器與工具產生的程式碼會略過。

## 設定與 Suppression

在[分析器設定檔](../product/analyzer-policy.md)選用 `legacy` 或 `web-api`，或以 `<Rule id="APDDD1006" enabled="true" />` 單獨啟用這條規則。

規則啟用後，可在 `.editorconfig` 的 `[*.cs]` 區段設定 `dotnet_diagnostic.APDDD1006.severity`。若只需略過一段程式碼，請依[局部抑制範例](README.md#調整嚴重性與局部抑制)限定範圍並註明原因。

## Rust 的判定與限制

`controller` 內的 `Handler::new(Read)` 可能同時建立 `handler` 與 `use-case`。把建構移到組裝程式，讓入口接收使用案例。單純取得 `Handler::new` 函式值不算呼叫。

[受檢角色與限制](https://github.com/YuChia-Wei/ArchPrecept/blob/main/docs/rust/diagnostics.md#http-與背景服務) · [設定與停用規則](https://github.com/YuChia-Wei/ArchPrecept/blob/main/docs/rust/getting-started.md#選取規則與設定嚴重性)

## 對應實作與測試

**.NET 分析器**

- 檢查邏輯見 [ControllerComplianceAnalyzer.cs](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/src/Analyzers/ArchPrecept.Analyzers.Core/ControllerComplianceAnalyzer.cs)、[DeliveryBoundaryChecks.cs](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/src/Analyzers/ArchPrecept.Analyzers.Core/DeliveryBoundaryChecks.cs)、[RoleClassifier.cs](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/src/Analyzers/ArchPrecept.Analyzers.Core/RoleClassifier.cs)、[AnalyzerConfiguration.cs](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/src/Analyzers/ArchPrecept.Analyzers.Core/AnalyzerConfiguration.cs)。
- 測試案例見 [ControllerComplianceAnalyzerTests.cs](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/tests/Analyzers/ArchPrecept.Analyzers.Core.Tests/ControllerComplianceAnalyzerTests.cs)、[ApplicationBoundaryPrecisionTests.cs](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/tests/Analyzers/ArchPrecept.Analyzers.Core.Tests/ApplicationBoundaryPrecisionTests.cs)。
- [規則目錄](../../rules/catalog.xml) 中的 `AP-HTTP-003` 對應 `APDDD1006`。
- [套件安裝驗證](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/eng/Test-PackageConsumer.ps1)

**Rust 候選版**

[判定邏輯](https://github.com/YuChia-Wei/ArchPrecept/blob/main/src/rust/crates/archprecept-analyzers-core/src/boundary.rs) · [測試案例](https://github.com/YuChia-Wei/ArchPrecept/blob/main/src/rust/crates/archprecept-analyzers-core/tests/application.rs)
