---
title: "APDDD1004：Controller 應宣告 ApiControllerAttribute（Controller should have effective ApiControllerAttribute）"
diagnostic_id: APDDD1004
document_version: 0.6
status: draft
lang: zh-TW
canonical_path: docs/diagnostics/APDDD1004.md
---

# APDDD1004：Controller 應宣告 ApiControllerAttribute

[.NET 的觸發條件與範例](#適用範圍與觸發條件) · [Rust 0.1.0 候選版（尚未實作）](#rust-的判定與限制)

## 目的與預設嚴重性

`OrdersController` 已經繼承 `ControllerBase`，為什麼還會收到缺少 `ApiControllerAttribute` 的警告？

繼承關係讓分析器認出這是一個控制器。控制器是否套用 `[ApiController]`，是另一項需要確認的設定。

`legacy` 和 `web-api` 規則組都會啟用這條規則，預設嚴重性為警告（`warning`）。

## 設計理由與取捨

同一個網站可能同時有提供頁面的控制器和提供資料的控制器。ArchPrecept 為提供 Web API 的控制器選用一致的[ASP.NET Core API 行為](../product/methodology-references.md#s9)。若兩種用途共用同一個專案，必須先確認這項約定要套用在哪些控制器上。

## 適用範圍與觸發條件

檢查已辨識為控制器的非抽象類別及記錄類別。分析器可以透過 ASP.NET Core 的 `ControllerBase`、明確的 `controller` 角色設定，或啟用的命名慣例辨識控制器。

分析器會沿著控制器本身、基底類別與所在組件查找屬性。只要其中一處套用了 `Microsoft.AspNetCore.Mvc.Core` 組件提供的 `Microsoft.AspNetCore.Mvc.ApiControllerAttribute` 或其衍生屬性，就符合要求。若都找不到，會在控制器名稱上回報。

## 違規範例

這個控制器已經設定路由，仍然缺少 `[ApiController]`。

```csharp
using Microsoft.AspNetCore.Mvc;

[Route("orders")]
public sealed class OrdersController : ControllerBase
{
    [HttpGet("{id:int}")]
    public int Get(int id) => id;
}
```

## 合規範例

若此控制器確實要提供 Web API，可直接在類別上套用屬性。

```csharp
using Microsoft.AspNetCore.Mvc;

[ApiController]
[Route("orders")]
public sealed class OrdersController : ControllerBase
{
    [HttpGet("{id:int}")]
    public int Get(int id) => id;
}
```

## 修正指引

先確認這個端點的用途。對提供 Web API 的控制器，檢查專案參考與屬性的來源，再決定要在單一類別、共用基底類別或組件套用。若只是提供檢視頁面，請先核對控制器角色、規則組與適用範圍，避免改動整個網站的行為。

## 已知限制與例外

分析器無法區分所有提供檢視頁面的控制器和 Web API 控制器，也不會確認路由是否真的啟用。自訂同名屬性若沒有繼承平台屬性，仍然不符合要求。抽象控制器和工具產生的程式碼會略過。哪些行為屬於團隊選用的規則，可參考[控制器的設計取捨](../product/rule-design-rationale.md#http)。

## 設定與 Suppression

在[分析器設定檔](../product/analyzer-policy.md)選用 `legacy` 或 `web-api`，或以 `<Rule id="APDDD1004" enabled="true" />` 單獨啟用這條規則。

規則啟用後，可在 `.editorconfig` 的 `[*.cs]` 區段設定 `dotnet_diagnostic.APDDD1004.severity`。若只需略過一段程式碼，請依[局部抑制範例](README.md#調整嚴重性與局部抑制)限定範圍並註明原因。

## Rust 的判定與限制

這條規則檢查 ASP.NET Core 的 `ApiControllerAttribute`，Rust 尚未實作。Rust 端若要檢查 HTTP 入口與持久化的相依，請另看 [APDDD1005](APDDD1005.md)。

[規則組選到這個編號時如何判讀](https://github.com/YuChia-Wei/ArchPrecept/blob/main/docs/rust/diagnostics.md#尚未涵蓋的行為)

## 對應實作與測試

**.NET 分析器**

- 檢查邏輯見 [ControllerComplianceAnalyzer.cs](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/src/Analyzers/ArchPrecept.Analyzers.Core/ControllerComplianceAnalyzer.cs)、[RoleClassifier.cs](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/src/Analyzers/ArchPrecept.Analyzers.Core/RoleClassifier.cs)、[KnownSymbols.cs](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/src/Analyzers/ArchPrecept.Analyzers.Core/KnownSymbols.cs)、[AnalyzerConfiguration.cs](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/src/Analyzers/ArchPrecept.Analyzers.Core/AnalyzerConfiguration.cs)。
- 測試案例見 [ControllerComplianceAnalyzerTests.cs](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/tests/Analyzers/ArchPrecept.Analyzers.Core.Tests/ControllerComplianceAnalyzerTests.cs)、[ApplicationBoundaryPrecisionTests.cs](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/tests/Analyzers/ArchPrecept.Analyzers.Core.Tests/ApplicationBoundaryPrecisionTests.cs)。
- [規則目錄](../../rules/catalog.xml) 中的 `AP-HTTP-001` 對應 `APDDD1004`。
- [套件安裝驗證](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/eng/Test-PackageConsumer.ps1)
