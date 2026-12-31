---
title: "APDDD1002：Use Case 或 Handler 不應注入 IServiceProvider（Use case or handler should not inject IServiceProvider）"
diagnostic_id: APDDD1002
document_version: 0.6
status: draft
lang: zh-TW
canonical_path: docs/diagnostics/APDDD1002.md
---

# APDDD1002：Use Case 或 Handler 不應注入 IServiceProvider

[.NET 的觸發條件與範例](#適用範圍與觸發條件) · [Rust 0.1.0 候選版（尚未實作）](#rust-的判定與限制)

## 目的與預設嚴重性

只看 `PlaceOrderHandler(IServiceProvider services)`，你知道建立這個處理常式前要準備哪些服務嗎？

如果要等到 `Handle` 執行時才從容器查找訂單儲存服務，少註冊一個服務也可能到那時才發現。這條規則會指出直接依賴 `System.IServiceProvider` 的宣告。

`legacy` 和 `core` 規則組都會啟用這條規則，預設嚴重性為錯誤（`error`）。

## 設計理由與取捨

讓建構子直接列出需要的介面，測試就能提供相同介面的替代實作，其他入口也能看出需要哪些服務。代價是建構子可能變長。如果同一個流程需要太多互不相關的服務，可以回頭檢查職責怎麼劃分。[應用程式的相依方向](../product/rule-design-rationale.md#application)

## 適用範圍與觸發條件

檢查已辨識為使用案例（`use-case`）或處理常式（`handler`）的類別、結構與記錄型別。直接宣告的欄位、屬性、建構子參數、一般方法參數和明確介面實作的參數，只要型別是 .NET 的 `System.IServiceProvider`，就會在該成員或參數上回報。主要建構子也在範圍內。

分析器會比對編譯器引用的 .NET 型別。專案自行宣告的同名介面，或只實作了這個介面的其他具體型別，不會因而被當成 `System.IServiceProvider` 本身。

## 違規範例

下例用預設命名慣例辨識 `PlaceOrderHandler`。真正需要的 `IOrderStore` 只在方法內出現，診斷則會標在 `services` 參數。

```csharp
using System;

public interface IOrderStore
{
    void Save(int orderId);
}

public sealed class PlaceOrderHandler(IServiceProvider services)
{
    public void Handle(int orderId)
    {
        var orders = services.GetService(typeof(IOrderStore)) as IOrderStore
            ?? throw new InvalidOperationException("尚未註冊訂單儲存服務。");
        orders.Save(orderId);
    }
}
```

## 合規範例

讓建構子直接接收 `IOrderStore`。此時建立處理常式的程式碼就必須提供訂單儲存服務。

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

列出每個 `GetService` 或 `GetRequiredService` 實際取得的服務，把必要的介面移到建構子。若需要依條件選擇不同實作，可另外定義只負責該項選擇的介面，讓應用程式的組裝位置提供實作。

## 已知限制與例外

使用案例介面的操作由 [APDDD1015](APDDD1015.md) 檢查。這條規則不掃描介面宣告、區域變數、任意包裝型別或跨方法的服務查找，也略過工具產生的程式碼。服務定位器與屬性注入另見 [APDDD1010](APDDD1010.md)。

範例中的 `PlaceOrderHandler` 是一般處理常式。若你的型別同時屬於命令或查詢的派送處理常式，還要遵守 [APDDD1017](APDDD1017.md) 的使用案例相依限制。

## 設定與 Suppression

在[分析器設定檔](../product/analyzer-policy.md)選用 `legacy` 或 `core`，或以 `<Rule id="APDDD1002" enabled="true" />` 單獨啟用這條規則。

規則啟用後，可在 `.editorconfig` 的 `[*.cs]` 區段設定 `dotnet_diagnostic.APDDD1002.severity`。若只需略過一段程式碼，請依[局部抑制範例](README.md#調整嚴重性與局部抑制)限定範圍並註明原因。

## Rust 的判定與限制

`IServiceProvider` 是 .NET 的服務提供者介面。Rust 沒有實作這項檢查。若要檢查自訂的服務定位器，請將它對應為 `service-locator`，另看 [APDDD1010](APDDD1010.md)。

[規則組選到這個編號時如何判讀](https://github.com/YuChia-Wei/ArchPrecept/blob/main/docs/rust/diagnostics.md#尚未涵蓋的行為)

## 對應實作與測試

**.NET 分析器**

- 檢查邏輯見 [UseCaseServiceProviderInjectionAnalyzer.cs](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/src/Analyzers/ArchPrecept.Analyzers.Core/UseCaseServiceProviderInjectionAnalyzer.cs)、[KnownSymbols.cs](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/src/Analyzers/ArchPrecept.Analyzers.Core/KnownSymbols.cs)、[RoleClassifier.cs](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/src/Analyzers/ArchPrecept.Analyzers.Core/RoleClassifier.cs)、[AnalyzerConfiguration.cs](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/src/Analyzers/ArchPrecept.Analyzers.Core/AnalyzerConfiguration.cs)。
- 測試案例見 [UseCaseServiceProviderInjectionAnalyzerTests.cs](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/tests/Analyzers/ArchPrecept.Analyzers.Core.Tests/UseCaseServiceProviderInjectionAnalyzerTests.cs)、[ApplicationBoundaryPrecisionTests.cs](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/tests/Analyzers/ArchPrecept.Analyzers.Core.Tests/ApplicationBoundaryPrecisionTests.cs)。
- [規則目錄](../../rules/catalog.xml) 中的 `AP-APPLICATION-001` 對應 `APDDD1002`。
- [套件安裝驗證](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/eng/Test-PackageConsumer.ps1)
