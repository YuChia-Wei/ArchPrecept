---
title: "APDDD1023：非 HTTP 交付入口不得直接建立 Handler 或 Use Case"
diagnostic_id: APDDD1023
document_version: 0.2
status: draft
lang: zh-TW
canonical_path: docs/diagnostics/APDDD1023.md
---

# APDDD1023：非 HTTP 交付入口不得直接建立 Handler 或 Use Case

[.NET 的觸發條件與範例](#適用範圍與觸發條件) · [Rust 0.1.0 候選版（部分支援）](#rust-的判定與限制)

## 目的與預設嚴重性

`FlushUseCase useCase = new();` 沒有在 `new` 後面寫型別名稱，分析器怎麼知道背景服務建立了使用案例？

編譯器能從左邊的宣告推斷要建立的型別。即使省略名稱，背景服務仍然直接選定並建立了這個實作。

預設為錯誤（`error`）。需選用 `delivery` 規則組或單獨啟用這條規則。只繼承服務基底類別不會啟用檢查。

## 設計理由與取捨

若同一個使用案例由背景服務和 gRPC 共用，讓各自的入口建立具體實作，兩邊就得分別管理建構子相依。改由應用程式統一組裝，入口便能接收已準備好的使用案例，測試也能替換實作。代價是需要維護介面和註冊設定。[交付入口的設計理由](../product/rule-design-rationale.md#delivery)

## 適用範圍與觸發條件

適用於已辨識為下列入口的具體類別或記錄類別。

- gRPC 服務（`grpc-service`）的基底類別套用了 `Grpc.Core.Api` 組件的 `Grpc.Core.BindServiceMethodAttribute`。
- 背景服務（`background-service`）繼承 `Microsoft.Extensions.Hosting.Abstractions` 組件的 `Microsoft.Extensions.Hosting.BackgroundService`。
- 專案也可以用 `Role` 指定自己的入口契約，明確填寫型別的完整名稱與組件。

當入口直接建立處理常式（`handler`）或使用案例（`use-case`）時，分析器會標示 `new FlushUseCase()` 的型別名稱，或由目標型別推斷的 `new()` 運算式。角色可以來自契約設定或已啟用的命名慣例。HTTP 控制器對應的檢查是 [APDDD1006](APDDD1006.md)。

## 違規範例

下例選用 `delivery` 並保留預設命名慣例。`FlushUseCase` 的名稱符合使用案例角色，診斷會標在 `new()`。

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

由背景服務的建構子接收 `IFlushUseCase`，執行時把取消權杖傳入。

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

確認入口真正要執行的工作，將具體實作與相依物件交由應用程式組裝。背景服務和 gRPC 服務各自保留啟動、取消和資料轉換的處理。若原本建立的是處理常式，直接改成建構子注入仍可能觸發 [APDDD1024](APDDD1024.md)。

## 已知限制與例外

一般輸入資料或傳輸回覆只要沒有上述角色，就可以直接建立。分析器不追蹤反射、動態工廠、容器解析和其他方法內的建構操作。巢狀型別另行判斷，抽象類別與工具產生的程式碼會略過。物件生命週期和方法是否真的被執行，仍須另外確認。

## 設定與 Suppression

上述範例使用的[專案設定](../product/analyzer-policy.md)會啟用三條非 HTTP 入口規則，保留預設的命名慣例。

```xml
<ArchPrecept version="1" profiles="delivery" />
```

若只想開啟本項檢查，可以在現有的 `ArchPrecept` 元素內加入 `<Rule id="APDDD1023" enabled="true" />`。若設定了 `Expected`，可從 [APDDD0002](APDDD0002.md) 核對服務角色與適用條件。

規則啟用後，可在 `.editorconfig` 的 `[*.cs]` 區段設定 `dotnet_diagnostic.APDDD1023.severity`。若只需略過一段程式碼，請依[局部抑制範例](README.md#調整嚴重性與局部抑制)限定範圍並註明原因。

## Rust 的判定與限制

`background-service` 裡直接使用 `Handler(Read)` 會同時建立處理常式與使用案例，應由外部組裝後傳入。`grpc-service` 也適用。只有傳遞建構函式值時不會命中。

[受檢角色與限制](https://github.com/YuChia-Wei/ArchPrecept/blob/main/docs/rust/diagnostics.md#http-與背景服務) · [設定與停用規則](https://github.com/YuChia-Wei/ArchPrecept/blob/main/docs/rust/getting-started.md#選取規則與設定嚴重性)

## 對應實作與測試

**.NET 分析器**

- 檢查邏輯見 [DeliveryComplianceAnalyzer.cs](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/src/Analyzers/ArchPrecept.Analyzers.Core/DeliveryComplianceAnalyzer.cs)、[DeliveryBoundaryChecks.cs](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/src/Analyzers/ArchPrecept.Analyzers.Core/DeliveryBoundaryChecks.cs)、[RoleClassifier.cs](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/src/Analyzers/ArchPrecept.Analyzers.Core/RoleClassifier.cs)。
- 測試案例見 [DeliveryComplianceAnalyzerTests.cs](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/tests/Analyzers/ArchPrecept.Analyzers.Core.Tests/DeliveryComplianceAnalyzerTests.cs)。
- [規則目錄](../../rules/catalog.xml) 中的 `AP-DELIVERY-002` 對應 `APDDD1023`。
- [套件安裝驗證](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/eng/Test-PackageConsumer.ps1)

**Rust 候選版**

[判定邏輯](https://github.com/YuChia-Wei/ArchPrecept/blob/main/src/rust/crates/archprecept-analyzers-core/src/boundary.rs) · [測試案例](https://github.com/YuChia-Wei/ArchPrecept/blob/main/src/rust/crates/archprecept-analyzers-core/tests/application.rs)
