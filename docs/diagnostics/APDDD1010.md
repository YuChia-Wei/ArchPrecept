---
title: "APDDD1010：Use Case 不應使用 Service Locator 或屬性注入"
diagnostic_id: "APDDD1010"
document_version: 0.6
status: "draft"
lang: "zh-TW"
canonical_path: "docs/diagnostics/APDDD1010.md"
---

# APDDD1010：Use Case 不應使用 Service Locator 或屬性注入

[.NET 的觸發條件與範例](#適用範圍與觸發條件) · [Rust 0.1.0 候選版（部分支援）](#rust-的判定與限制)

## 目的與預設嚴重性

`new PlaceOrderHandler()` 可以成功建立物件，為什麼呼叫 `Handle` 時才發現訂單儲存服務沒有設定？

如果處理常式要等框架替屬性注入服務，或在執行時透過服務定位器查找服務，建構子就沒有列出執行所需的條件。這條規則會指出這兩類宣告。

`legacy` 和 `core` 規則組都會啟用這條規則，預設嚴重性為錯誤（`error`）。

## 設計理由與取捨

即使在測試或背景工作裡直接建立處理常式，也應該能從建構子看出必須提供哪些服務。把必要的相依物件明確傳入後，呼叫端就不需要重現特定框架設定屬性的流程。採用時要一併調整建立物件的程式碼與服務註冊。[明確宣告相依的理由](../product/rule-design-rationale.md#application)

## 適用範圍與觸發條件

分析器會檢查使用案例與處理常式的類別、結構及記錄型別，包含下列兩種情況。

- 欄位、屬性、建構子參數、一般方法或明確介面實作的參數，直接使用 `service-locator` 角色的型別。內建辨識的是 `CommonServiceLocator` 組件的 `CommonServiceLocator.IServiceLocator`，自訂定位器可透過 `Role` 或 `Convention` 指定。
- 屬性套用平台提供的 `Microsoft.AspNetCore.Components.InjectAttribute` 或 `Microsoft.AspNetCore.Mvc.FromServicesAttribute`。分析器會核對型別與來源組件，專案內自行宣告的同名屬性不會因此觸發。

## 違規範例

下例參考 ASP.NET Core 的元件組件。`default!` 只讓編譯器略過可為空值的警告，直接建立物件時並不會替 `Orders` 填入服務。

```csharp
using Microsoft.AspNetCore.Components;

public interface IOrderStore
{
    void Save(int orderId);
}

public sealed class PlaceOrderHandler
{
    [Inject]
    public IOrderStore Orders { get; set; } = default!;

    public void Handle(int orderId) => Orders.Save(orderId);
}
```

## 合規範例

把必要服務改為建構子參數，建立時就能交給處理常式。

```csharp
public interface IOrderStore
{
    void Save(int orderId);
}

public sealed class PlaceOrderHandler(IOrderStore orders)
{
    public void Handle(int orderId) => orders.Save(orderId);
}
```

## 修正指引

先把透過屬性取得或從服務定位器取出的物件列出來，再將必要介面移到建構子。移除原本的注入屬性或定位器後，記得核對原本由誰提供服務，以及測試如何建立處理常式。

## 已知限制與例外

名稱以 `ServiceLocator` 結尾，預設不會自動取得這個角色。分析器不推論未登錄的容器、自訂注入屬性、方法內部如何尋找服務或反射設定的屬性。工具產生的程式碼會略過。

若直接宣告 `System.IServiceProvider`，即使還沒查找任何服務，也會由 [APDDD1002](APDDD1002.md) 另外檢查。

## 設定與 Suppression

在[分析器設定檔](../product/analyzer-policy.md)選用 `legacy` 或 `core`，或以 `<Rule id="APDDD1010" enabled="true" />` 單獨啟用這條規則。

規則啟用後，可在 `.editorconfig` 的 `[*.cs]` 區段設定 `dotnet_diagnostic.APDDD1010.severity`。若只需略過一段程式碼，請依[局部抑制範例](README.md#調整嚴重性與局部抑制)限定範圍並註明原因。

## Rust 的判定與限制

在 `use-case` 或 `handler` 把 `Locator` 存成欄位或當成參數時，需先將它對應為 `service-locator`。改成直接接收所需的介面。Rust 這裡沒有檢查 .NET 的屬性注入標記。

[受檢角色與限制](https://github.com/YuChia-Wei/ArchPrecept/blob/main/docs/rust/diagnostics.md#應用操作儲存與轉換) · [設定與停用規則](https://github.com/YuChia-Wei/ArchPrecept/blob/main/docs/rust/getting-started.md#選取規則與設定嚴重性)

## 對應實作與測試

**.NET 分析器**

- 檢查邏輯見 [UseCaseServiceProviderInjectionAnalyzer.cs](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/src/Analyzers/ArchPrecept.Analyzers.Core/UseCaseServiceProviderInjectionAnalyzer.cs)、[KnownSymbols.cs](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/src/Analyzers/ArchPrecept.Analyzers.Core/KnownSymbols.cs)、[RoleClassifier.cs](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/src/Analyzers/ArchPrecept.Analyzers.Core/RoleClassifier.cs)、[AnalyzerConfiguration.cs](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/src/Analyzers/ArchPrecept.Analyzers.Core/AnalyzerConfiguration.cs)。
- 測試案例見 [UseCaseServiceProviderInjectionAnalyzerTests.cs](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/tests/Analyzers/ArchPrecept.Analyzers.Core.Tests/UseCaseServiceProviderInjectionAnalyzerTests.cs)、[ApplicationBoundaryPrecisionTests.cs](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/tests/Analyzers/ArchPrecept.Analyzers.Core.Tests/ApplicationBoundaryPrecisionTests.cs)。
- [規則目錄](../../rules/catalog.xml) 中的 `AP-APPLICATION-002` 對應 `APDDD1010`。
- [套件安裝驗證](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/eng/Test-PackageConsumer.ps1)

**Rust 候選版**

[判定邏輯](https://github.com/YuChia-Wei/ArchPrecept/blob/main/src/rust/crates/archprecept-analyzers-core/src/boundary.rs) · [測試案例](https://github.com/YuChia-Wei/ArchPrecept/blob/main/src/rust/crates/archprecept-analyzers-core/tests/application.rs)
