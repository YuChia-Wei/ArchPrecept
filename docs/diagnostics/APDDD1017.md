---
title: "APDDD1017：派送 Handler 必須轉接至一個 Use Case"
diagnostic_id: APDDD1017
document_version: 0.6
status: draft
lang: zh-TW
canonical_path: docs/diagnostics/APDDD1017.md
---

# APDDD1017：派送 Handler 必須轉接至一個 Use Case

[.NET 的觸發條件與範例](#適用範圍與觸發條件) · [Rust 0.1.0 候選版（部分支援）](#rust-的判定與限制)

## 目的與預設嚴重性

建構子接收一個 `IConfirmOrderUseCase`，再把它存進同型別的欄位，這樣會被當成兩個使用案例嗎？

不會。分析器計算的是不同的使用案例型別。即使只依賴一種使用案例，派送處理常式如果還直接接收儲存庫或領域服務，仍然會收到診斷。

`legacy` 和 `framework` 規則組都會啟用這條規則，預設嚴重性為錯誤（`error`）。

## 設計理由與取捨

讓派送處理常式把命令轉成應用程式需要的資料，再交給一個使用案例協調業務流程。同樣的訂單確認邏輯就可以從 HTTP、訊息或排程入口重用。代價是需要另外定義使用案例，並維護訊息與輸入之間的轉換。[派送入口與使用案例的分工](../product/rule-design-rationale.md#application)

## 適用範圍與觸發條件

檢查已辨識為 `dispatch-handler` 的類別、結構和記錄型別，包含抽象類別。使用預設命名慣例時，名稱以 `CommandHandler` 或 `QueryHandler` 結尾的型別符合此角色。單純以 `Handler` 結尾不一定符合。

分析器彙整型別自行宣告的欄位、屬性、建構子及方法參數，分別判斷兩件事。

1. 依編譯器辨識的型別計算，必須剛好有一種使用案例相依。相同介面出現在多處只算一次，兩種不同的介面仍分開計算。
2. 不能直接依賴儲存庫（`repository`）或領域服務（`domain-service`）。

若兩項都不符合，同一個型別會收到兩筆診斷。

## 違規範例

這個處理常式只接收儲存庫。它缺少使用案例，又直接依賴了儲存庫，因此兩項都會回報。

```csharp
using System.Threading;
using System.Threading.Tasks;

public sealed record ConfirmOrder(int OrderId);

public interface IOrderRepository
{
    Task SaveAsync(int orderId, CancellationToken cancellationToken);
}

public sealed class ConfirmOrderCommandHandler(IOrderRepository orders)
{
    public Task HandleAsync(ConfirmOrder command, CancellationToken cancellationToken) =>
        orders.SaveAsync(command.OrderId, cancellationToken);
}
```

## 合規範例

在建構子和欄位都使用相同的 `IConfirmOrderUseCase`，處理常式只負責取出訂單識別碼及傳遞取消要求。

```csharp
using System.Threading;
using System.Threading.Tasks;

public sealed record ConfirmOrder(int OrderId);

public interface IConfirmOrderUseCase
{
    Task ExecuteAsync(int orderId, CancellationToken cancellationToken);
}

public sealed class ConfirmOrderCommandHandler
{
    private readonly IConfirmOrderUseCase confirmOrder;

    public ConfirmOrderCommandHandler(IConfirmOrderUseCase confirmOrder) =>
        this.confirmOrder = confirmOrder;

    public Task HandleAsync(ConfirmOrder command, CancellationToken cancellationToken) =>
        confirmOrder.ExecuteAsync(command.OrderId, cancellationToken);
}
```

## 修正指引

若沒有使用案例，就先整理出這則訊息要完成的工作。若目前依賴多個使用案例，請釐清它們是否屬於同一個應用流程。可以把共同工作交給領域服務或專用介面，再由一個使用案例協調。若本來就是兩種不同工作，也可以拆分派送入口。直接改成由使用案例注入其他使用案例，還會受到 [APDDD1016](APDDD1016.md) 檢查。

## 已知限制與例外

宣告中只有一種使用案例型別，無法證明它真的被呼叫、只執行一次或按正確順序執行。這項檢查不追蹤執行時的容器解析、跨方法流程或工具產生的程式碼，也不禁止所有其他參數。命令與查詢混在同一個處理常式時，另見 [APDDD1011](APDDD1011.md)。

## 設定與 Suppression

在[分析器設定檔](../product/analyzer-policy.md)選用 `legacy` 或 `framework`，或以 `<Rule id="APDDD1017" enabled="true" />` 單獨啟用這條規則。

規則啟用後，可在 `.editorconfig` 的 `[*.cs]` 區段設定 `dotnet_diagnostic.APDDD1017.severity`。若只需略過一段程式碼，請依[局部抑制範例](README.md#調整嚴重性與局部抑制)限定範圍並註明原因。

## Rust 的判定與限制

`dispatch-handler` 同時持有 `Read`、`Write` 和 `Store` 時，請拆成各自轉交一種使用案例的處理常式，將儲存交回使用案例。同一個使用案例型別出現多次只計一次，缺少 `use-case` 映射時無法計數。

[受檢角色與限制](https://github.com/YuChia-Wei/ArchPrecept/blob/main/docs/rust/diagnostics.md#應用操作儲存與轉換) · [設定與停用規則](https://github.com/YuChia-Wei/ArchPrecept/blob/main/docs/rust/getting-started.md#選取規則與設定嚴重性)

## 對應實作與測試

**.NET 分析器**

- 檢查邏輯見 [UseCaseServiceProviderInjectionAnalyzer.cs](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/src/Analyzers/ArchPrecept.Analyzers.Core/UseCaseServiceProviderInjectionAnalyzer.cs)、[RoleClassifier.cs](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/src/Analyzers/ArchPrecept.Analyzers.Core/RoleClassifier.cs)、[AnalyzerConfiguration.cs](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/src/Analyzers/ArchPrecept.Analyzers.Core/AnalyzerConfiguration.cs)。
- 測試案例見 [UseCaseServiceProviderInjectionAnalyzerTests.cs](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/tests/Analyzers/ArchPrecept.Analyzers.Core.Tests/UseCaseServiceProviderInjectionAnalyzerTests.cs)、[ApplicationBoundaryPrecisionTests.cs](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/tests/Analyzers/ArchPrecept.Analyzers.Core.Tests/ApplicationBoundaryPrecisionTests.cs)。
- [規則目錄](../../rules/catalog.xml) 中的 `AP-HANDLER-002` 對應 `APDDD1017`。
- [套件安裝驗證](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/eng/Test-PackageConsumer.ps1)

**Rust 候選版**

[判定邏輯](https://github.com/YuChia-Wei/ArchPrecept/blob/main/src/rust/crates/archprecept-analyzers-core/src/boundary.rs) · [測試案例](https://github.com/YuChia-Wei/ArchPrecept/blob/main/src/rust/crates/archprecept-analyzers-core/tests/application.rs)
