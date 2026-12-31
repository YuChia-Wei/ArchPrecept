---
title: "APDDD1005：Controller 不應直接存取持久化（Controller should not access persistence directly）"
diagnostic_id: APDDD1005
document_version: 0.6
status: draft
lang: zh-TW
canonical_path: docs/diagnostics/APDDD1005.md
---

# APDDD1005：Controller 不應直接存取持久化

[.NET 的觸發條件與範例](#適用範圍與觸發條件) · [Rust 0.1.0 候選版（部分支援）](#rust-的判定與限制)

## 目的與預設嚴重性

控制器只呼叫了一次 `SaveChangesAsync`，為什麼會收到好幾筆診斷？

控制器接收 `DbContext`、在方法內使用它，以及呼叫寫入方法，都可能分別被標出來。把同步儲存改成非同步，資料庫操作仍留在控制器內。

`legacy` 和 `web-api` 規則組都會啟用這條規則，預設嚴重性為錯誤（`error`）。

## 設計理由與取捨

如果確認訂單必須先檢查付款，再保存結果，把這個順序寫在控制器裡，背景服務要確認訂單時就得再實作一次。將流程交給使用案例，能讓兩個入口共用同一套規則。代價是要另外定義輸入和儲存介面。[控制器與應用流程的分工](../product/rule-design-rationale.md#http)

## 適用範圍與觸發條件

檢查已辨識為控制器的非抽象類別及記錄類別。分析器可以透過 ASP.NET Core 的 `ControllerBase`、明確的 `controller` 角色設定，或啟用的命名慣例辨識控制器。

下列兩種情況會分開回報。

- 控制器自己的宣告或方法內引用了已辨識為 `db-context` 的型別，例如 Entity Framework Core 的 `DbContext` 或衍生類別。
- 呼叫 `db-context` 契約宣告的 `SaveChanges`、`SaveChangesAsync`，或 `db-context`、`db-set` 契約宣告的 `Add`、`AddAsync`、`Update`、`Remove`。

分析器會核對方法宣告、覆寫關係及介面實作，巢狀型別則依自己的角色另行判斷。

## 違規範例

下例需要 ASP.NET Core 和 Entity Framework Core。為了看清楚寫入位置，範例省略訂單狀態的實際變更。這裡會收到三筆診斷，分別指向參數型別 `DbContext`、方法內的 `store` 及 `SaveChangesAsync` 呼叫。

```csharp
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

[ApiController]
[Route("orders")]
public sealed class OrdersController(DbContext store) : ControllerBase
{
    [HttpPost("{id:int}/confirm")]
    public Task Confirm(int id, CancellationToken cancellationToken) =>
        store.SaveChangesAsync(cancellationToken);
}
```

## 合規範例

控制器只讀取訂單識別碼並傳遞取消要求。由確認訂單的使用案例安排讀取、變更與儲存。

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

沿著診斷找出控制器接收的資料庫物件與呼叫的寫入方法。將資料存取交給儲存庫實作，讓使用案例安排操作順序和交易範圍，再移除控制器對 `DbContext` 的相依。若把儲存庫直接注入控制器，還要檢查 [APDDD1014](APDDD1014.md)。

## 已知限制與例外

一般清單的 `Add`、無關的同名方法都不會因為方法名稱就被當成資料庫寫入。分析器無法涵蓋任意 SQL、其他程式庫、跨方法的間接呼叫或執行時的交易結果。

抽象控制器及工具產生的程式碼會略過。若參考缺失導致編譯器無法解析呼叫，請先修正編譯錯誤。gRPC 與背景服務有對應的 [APDDD1022](APDDD1022.md)。

## 設定與 Suppression

在[分析器設定檔](../product/analyzer-policy.md)選用 `legacy` 或 `web-api`，或以 `<Rule id="APDDD1005" enabled="true" />` 單獨啟用這條規則。

規則啟用後，可在 `.editorconfig` 的 `[*.cs]` 區段設定 `dotnet_diagnostic.APDDD1005.severity`。若只需略過一段程式碼，請依[局部抑制範例](README.md#調整嚴重性與局部抑制)限定範圍並註明原因。

## Rust 的判定與限制

`controller` 的 `route` 若接收已對應為 `db-context` 的 `Session`，光是參數型別就可能命中。把查詢交給使用案例。Rust 這條規則只追蹤已辨識的型別參考，不會套用下方 C# 的寫入方法清單。

[受檢角色與限制](https://github.com/YuChia-Wei/ArchPrecept/blob/main/docs/rust/diagnostics.md#http-與背景服務) · [設定與停用規則](https://github.com/YuChia-Wei/ArchPrecept/blob/main/docs/rust/getting-started.md#選取規則與設定嚴重性)

## 對應實作與測試

**.NET 分析器**

- 檢查邏輯見 [ControllerComplianceAnalyzer.cs](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/src/Analyzers/ArchPrecept.Analyzers.Core/ControllerComplianceAnalyzer.cs)、[DeliveryBoundaryChecks.cs](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/src/Analyzers/ArchPrecept.Analyzers.Core/DeliveryBoundaryChecks.cs)、[PersistenceWriteFacts.cs](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/src/Analyzers/ArchPrecept.Analyzers.Core/PersistenceWriteFacts.cs)、[RoleClassifier.cs](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/src/Analyzers/ArchPrecept.Analyzers.Core/RoleClassifier.cs)、[AnalyzerConfiguration.cs](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/src/Analyzers/ArchPrecept.Analyzers.Core/AnalyzerConfiguration.cs)。
- 測試案例見 [ControllerComplianceAnalyzerTests.cs](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/tests/Analyzers/ArchPrecept.Analyzers.Core.Tests/ControllerComplianceAnalyzerTests.cs)、[LocalPredicatePrecisionTests.cs](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/tests/Analyzers/ArchPrecept.Analyzers.Core.Tests/LocalPredicatePrecisionTests.cs)。
- [規則目錄](../../rules/catalog.xml) 中的 `AP-HTTP-002` 對應 `APDDD1005`。
- [套件安裝驗證](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/eng/Test-PackageConsumer.ps1)

**Rust 候選版**

[判定邏輯](https://github.com/YuChia-Wei/ArchPrecept/blob/main/src/rust/crates/archprecept-analyzers-core/src/diagnostics.rs) · [測試案例](https://github.com/YuChia-Wei/ArchPrecept/blob/main/src/rust/crates/archprecept-analyzers-core/tests/application.rs)
