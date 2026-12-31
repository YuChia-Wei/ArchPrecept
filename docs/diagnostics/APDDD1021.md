---
title: "APDDD1021：具體 Outbound Adapter 宜為 internal 或 sealed"
diagnostic_id: APDDD1021
document_version: 0.2
status: draft
lang: zh-TW
canonical_path: docs/diagnostics/APDDD1021.md
---

# APDDD1021：具體 Outbound Adapter 宜為 internal 或 sealed

[.NET 的觸發條件與範例](#適用範圍與觸發條件) · [Rust 0.1.0 候選版（尚未實作）](#rust-的判定與限制)

## 目的與預設嚴重性

另一個專案只需要註冊 `SqlReadStore`，還需要繼承它嗎？若具體轉接器公開給其他組件使用，又允許呼叫端衍生子類別，就會收到這項警告。

預設為警告（`warning`）。若使用 ArchPrecept 的儲存庫、領域事件分派或整合事件發布契約，預設就會檢查對應的具體實作。

## 設計理由與取捨

應用程式可以透過[自己定義的介面](../product/methodology-references.md#s3)存取儲存庫。若其他組件還繼承了儲存庫的實作，調整內部細節時就得一併考慮這些子類別。ArchPrecept 採用 `internal` 或 `sealed` 的限制，會影響相依物件的註冊位置，也會影響靠繼承建立代理物件的工具。[轉接器的設計取捨](../product/rule-design-rationale.md#outbound-adapter)

## 適用範圍與觸發條件

檢查有明確契約依據的非抽象、非靜態類別，角色包括儲存庫及其各種子角色、領域事件分派器、整合事件發布器與寄件匣介面（`outbox-port`）。要有內建契約或明確的 `Role` 設定，光是名稱以 `Repository` 結尾還不夠。

類別宣告為 `public`、未標示 `sealed`，且包含它的所有外層型別也都是 `public` 時，診斷會標在該類別上。

## 違規範例

只要參考 `ArchPrecept.Contracts.Application` 並載入分析器，下面的 `SqlReadStore` 即使還沒有任何查詢方法，也能重現警告。

```csharp
using ArchPrecept.Contracts.Application;

public class SqlReadStore : IQueryRepository { }
```

## 合規範例

第一個類別只在目前組件內使用。第二個可以由外部組件建立，但不能再被繼承。

```csharp
using ArchPrecept.Contracts.Application;

internal class SqlReadStore : IQueryRepository { }
public sealed class ExternalReadStore : IQueryRepository { }
```

## 修正指引

如果註冊程式與實作在同一個組件，將實作改為 `internal`，對外提供註冊用的擴充方法即可。若另一個組件需要直接建立實作，可宣告為 `public sealed`，日常呼叫仍透過查詢介面進行。

## 已知限制與例外

介面、抽象基底、靜態類別、結構和工具產生的程式碼都不在檢查範圍內。即使型別已經封閉，分析器也無法由此確認相依注入的註冊結果、代理物件能否建立，或呼叫端是否只使用介面。

## 設定與 Suppression

自訂介面可選用 `framework` 規則組或以 `enabled="true"` 單獨啟用這條規則。例如下方的[設定檔](../product/analyzer-policy.md)把 `Shop.IProductReader` 指定為儲存庫契約，並將診斷提高為錯誤。

```xml
<ArchPrecept version="1" profiles="framework" namingConventions="false">
  <Role name="repository" metadataName="Shop.IProductReader" assembly="Shop" />
  <Rule id="APDDD1021" severity="error" />
</ArchPrecept>
```

若代理工具必須繼承這個類別，先確認代理的建立方式，再依[局部抑制範例](README.md#調整嚴重性與局部抑制)只對必要的宣告保留例外。`.editorconfig` 使用的設定鍵為 `dotnet_diagnostic.APDDD1021.severity`。

## Rust 的判定與限制

這條規則限制 .NET 組件外部繼承具體類別。Rust 尚未實作，不能從 `pub` 或 trait 的存在推論違規。若關心公開介面暴露持久化型別，請另看 [APDDD1020](APDDD1020.md)。

[規則組選到這個編號時如何判讀](https://github.com/YuChia-Wei/ArchPrecept/blob/main/docs/rust/diagnostics.md#尚未涵蓋的行為)

## 對應實作與測試

**.NET 分析器**

- 檢查邏輯見 [OutboundAdapterAnalyzer.cs](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/src/Analyzers/ArchPrecept.Analyzers.Core/OutboundAdapterAnalyzer.cs)、[ConfigurationCoverageAnalyzer.cs](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/src/Analyzers/ArchPrecept.Analyzers.Core/ConfigurationCoverageAnalyzer.cs)。
- 測試案例見 [OutboundAdapterAnalyzerTests.cs](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/tests/Analyzers/ArchPrecept.Analyzers.Core.Tests/OutboundAdapterAnalyzerTests.cs)、[OfficialContractDefaultsTests.cs](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/tests/Analyzers/ArchPrecept.Analyzers.Core.Tests/OfficialContractDefaultsTests.cs)。
- [規則目錄](../../rules/catalog.xml) 中的 `AP-ADAPTER-002` 對應 `APDDD1021`。
- [套件安裝驗證](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/eng/Test-PackageConsumer.ps1)
