---
title: "APDDD1015：Use Case 契約形狀無效"
diagnostic_id: APDDD1015
document_version: 0.6
status: draft
lang: zh-TW
canonical_path: docs/diagnostics/APDDD1015.md
---

# APDDD1015：Use Case 契約形狀無效

[.NET 的觸發條件與範例](#適用範圍與觸發條件) · [Rust 0.1.0 候選版（部分支援）](#rust-的判定與限制)

## 目的與預設嚴重性

下單成功後，使用案例可不可以直接回傳 `IActionResult`？

如果 `ExecuteAsync` 回傳的是 HTTP 回應，背景工作想重用同一個流程，就得先知道如何解讀控制器的回傳值。這條規則會指出使用案例的操作、參數或回傳型別哪裡不符合約定。

`legacy` 和 `framework` 規則組都會啟用這條規則，預設嚴重性為錯誤（`error`）。

## 設計理由與取捨

使用案例負責說明下單結果，控制器再決定要回傳哪一種 HTTP 狀態。讓不同入口共用同一份應用程式輸入和結果，就不必把 HTTP 請求、訊息確認或傳輸框架的型別帶進流程。

ArchPrecept 另外選用單一 `ExecuteAsync` 操作和必要的取消權杖。代價是既有同步方法、多個輸入參數與框架回應都可能需要調整。[使用案例契約的設計取捨](../product/rule-design-rationale.md#application)

## 適用範圍與觸發條件

分析器檢查已辨識為 `use-case` 的介面，以及非抽象的類別、結構和記錄型別。使用預設命名慣例時，名稱以 `UseCase` 結尾就可能受檢查。

| 檢查項目 | 契約要求 |
| --- | --- |
| 介面 | 只提供一個 `ExecuteAsync` 公開一般方法，包含繼承而來的操作。 |
| 具體實作 | 剛好有一個有效的 `ExecuteAsync`，不能同時公開或明確實作 `Handle`、`HandleAsync` 入口。私用輔助方法不算公開入口。 |
| 方法 | 必須是非泛型的執行個體方法，參數按值傳入，不能使用 `ref`、`in` 或 `out`。 |
| 回傳值 | 使用 .NET 的 `Task` 或 `Task<T>`。`ValueTask` 不在本規則接受的範圍內。 |
| 最後一個參數 | 必須是 .NET 的 `CancellationToken`，不能設為選填或提供預設值。 |
| 業務輸入 | 取消權杖前可以沒有參數，也可以有一個標準純量或名稱以 `Input` 結尾的輸入型別。多個值請合併成一個專用輸入物件。 |
| 傳輸型別 | 業務輸入與 `Task<T>` 的 `T` 不能帶入已辨識的傳輸型別。 |

可直接使用的純量包括 `bool`、`byte`、`sbyte`、`short`、`ushort`、`int`、`uint`、`long`、`ulong`、`float`、`double`、`decimal`、`char`、`string`、`Guid`、`DateTime`、`DateTimeOffset`、`DateOnly` 與 `TimeOnly`。例如單一訂單識別碼可直接使用 `int`，若還要傳入商品清單，就可以定義 `PlaceOrderInput`。

## 違規範例

下例需要 ASP.NET Core。方法名稱和取消權杖都符合約定，但結果帶有 HTTP 專用的 `IActionResult`。

```csharp
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;

public interface IPlaceOrderUseCase
{
    Task<IActionResult> ExecuteAsync(CancellationToken cancellationToken);
}
```

下面是另一個獨立的例子。即使拿掉 HTTP 回應，介面仍只提供 `HandleAsync`，缺少使用案例的 `ExecuteAsync`。

```csharp
using System.Threading;
using System.Threading.Tasks;

public interface IPlaceOrderUseCase
{
    Task HandleAsync(CancellationToken cancellationToken);
}
```

## 合規範例

介面與實作共用應用程式自己的輸入與輸出。這裡只示範方法簽章，省略實際下單與儲存流程。

```csharp
using System.Threading;
using System.Threading.Tasks;

public sealed record PlaceOrderInput(string OrderId);
public sealed record PlaceOrderOutput(string OrderId);

public interface IPlaceOrderUseCase
{
    Task<PlaceOrderOutput> ExecuteAsync(
        PlaceOrderInput input,
        CancellationToken cancellationToken);
}

public sealed class PlaceOrderUseCase : IPlaceOrderUseCase
{
    public Task<PlaceOrderOutput> ExecuteAsync(
        PlaceOrderInput input,
        CancellationToken cancellationToken)
        => Task.FromResult(new PlaceOrderOutput(input.OrderId));
}
```

## 修正指引

先檢查介面與實作各自提供了幾個操作，包括繼承的多載。再依診斷訊息核對回傳型別、最後一個參數及輸入資料。依[入口與使用案例的分工](../product/rule-design-rationale.md#delivery)，將傳輸資料轉成應用程式的輸入，把結果交回入口組成回應。若還需要接收派送命令，可另外建立[派送處理常式](APDDD1017.md)。

## 已知限制與例外

分析器會考慮泛型引數替換、繼承、覆寫和明確介面實作。若衍生類別用相同簽章隱藏公開基底方法，實作端只計算衍生方法。參數不同的多載仍分別計算。

傳輸角色依明確設定或平台組件和命名空間辨識。輸入名稱以 `Command`、`Query` 或 `Request` 結尾，可能不符合 `Input` 命名約定，單憑名稱無法認定它來自傳輸框架。

分析器會檢查陣列元素、泛型引數及一層公開執行個體欄位或屬性，包含繼承成員，走訪深度上限為 8。更深的物件內容、私用狀態、反射、工具產生的程式碼以及方法是否真的遵守取消要求，都無法由這項檢查證明。

## 設定與 Suppression

在[分析器設定檔](../product/analyzer-policy.md)選用 `legacy` 或 `framework`，或以 `<Rule id="APDDD1015" enabled="true" />` 單獨啟用這條規則。

規則啟用後，可在 `.editorconfig` 的 `[*.cs]` 區段設定 `dotnet_diagnostic.APDDD1015.severity`。若只需略過一段程式碼，請依[局部抑制範例](README.md#調整嚴重性與局部抑制)限定範圍並註明原因。

## Rust 的判定與限制

`use-case` 必須能辨識出一個公開的 `execute`。例如，將只有私有 `execute` 的型別改為公開提供 `execute(&self, input: Query)`，並移出額外的 `handle` 入口。Rust 不要求 `ExecuteAsync` 或 `CancellationToken`。

[受檢角色與限制](https://github.com/YuChia-Wei/ArchPrecept/blob/main/docs/rust/diagnostics.md#應用操作儲存與轉換) · [設定與停用規則](https://github.com/YuChia-Wei/ArchPrecept/blob/main/docs/rust/getting-started.md#選取規則與設定嚴重性)

## 對應實作與測試

**.NET 分析器**

- 檢查邏輯見 [UseCaseServiceProviderInjectionAnalyzer.cs](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/src/Analyzers/ArchPrecept.Analyzers.Core/UseCaseServiceProviderInjectionAnalyzer.cs)、[RepositoryPortView.cs](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/src/Analyzers/ArchPrecept.Analyzers.Core/RepositoryPortView.cs)、[KnownSymbols.cs](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/src/Analyzers/ArchPrecept.Analyzers.Core/KnownSymbols.cs)、[RoleClassifier.cs](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/src/Analyzers/ArchPrecept.Analyzers.Core/RoleClassifier.cs)、[AnalyzerConfiguration.cs](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/src/Analyzers/ArchPrecept.Analyzers.Core/AnalyzerConfiguration.cs)。
- 測試案例見 [UseCaseServiceProviderInjectionAnalyzerTests.cs](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/tests/Analyzers/ArchPrecept.Analyzers.Core.Tests/UseCaseServiceProviderInjectionAnalyzerTests.cs)、[DeliveryComplianceAnalyzerTests.cs](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/tests/Analyzers/ArchPrecept.Analyzers.Core.Tests/DeliveryComplianceAnalyzerTests.cs)、[ApplicationBoundaryPrecisionTests.cs](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/tests/Analyzers/ArchPrecept.Analyzers.Core.Tests/ApplicationBoundaryPrecisionTests.cs)。
- [規則目錄](../../rules/catalog.xml) 中的 `AP-USECASE-001` 對應 `APDDD1015`。
- [套件安裝驗證](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/eng/Test-PackageConsumer.ps1)

**Rust 候選版**

[判定邏輯](https://github.com/YuChia-Wei/ArchPrecept/blob/main/src/rust/crates/archprecept-analyzers-core/src/boundary.rs) · [測試案例](https://github.com/YuChia-Wei/ArchPrecept/blob/main/src/rust/crates/archprecept-analyzers-core/tests/application.rs)
