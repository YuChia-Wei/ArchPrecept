---
title: "APDDD1021：具體 Outbound Adapter 宜為 internal 或 sealed"
diagnostic_id: APDDD1021
document_version: 0.1
status: draft
lang: zh-TW
canonical_path: docs/diagnostics/APDDD1021.md
---

# APDDD1021：具體 Outbound Adapter 宜為 internal 或 sealed

## 目的與預設嚴重性

要求可對外公開的具體 Outbound Adapter 採 `sealed` 或縮小型別的公開範圍，以降低其他組件直接繼承具體實作而產生的耦合。官方 port 的具體實作預設啟用，嚴重性為 Warning。自有契約可透過 `framework` 或個別規則啟用。

## 設計理由與取捨

依 [Hexagonal Architecture 的 Port／Adapter 邊界](../product/methodology-references.md#s3)，呼叫端透過 Port 互動，組裝邏輯選擇 Adapter。將 Adapter 保留於組件內可限制公開的具體型別。跨組件組裝需要公開型別時，可保留公開可見性並透過 `sealed` 限制繼承。前者會影響組裝位置，後者會影響使用子類別的代理或擴充。[Outbound Adapter 的規則設計](../product/rule-design-rationale.md#outbound-adapter)

## 適用範圍與觸發條件

涵蓋具備內建或明確映射證據的 repository（含其子角色）、domain-event-dispatcher、integration-event-publisher 與 outbox-port。當非抽象具體類別宣告為 `public`、所有外層型別也公開，且該類別未標示 `sealed` 時，在具體類別位置發出診斷，並附上角色證據。

## 違規範例

```csharp
using ArchPrecept.Contracts.Application;

public class SqlReadStore : IQueryRepository { }
```

## 合規範例

```csharp
using ArchPrecept.Contracts.Application;

internal class SqlReadStore : IQueryRepository { }
public sealed class ExternalReadStore : IQueryRepository { }
```

## 修正指引

依註冊方式選擇可見性。組件可自己提供註冊擴充方法，再用 `internal` 保存具體實作。若另一個組件需要直接參考 Adapter 以進行組裝，將 Adapter 宣告為 `sealed`，並讓呼叫端沿 Port 互動。

## 已知限制與例外

Port 介面、抽象基底、非公開類別及 generated code 都略過。編譯器的型別宣告可以判定可見性與可繼承性。DI 註冊、代理建立及呼叫端是否確實依賴 Port，需從實際的組裝及使用方式判定。

## 設定與 Suppression

```xml
<ArchPrecept version="1" profiles="framework" namingConventions="false">
  <Role name="repository" metadataName="Shop.IProductReader" assembly="Shop" />
  <Rule id="APDDD1021" severity="error" />
</ArchPrecept>
```

也可用 `enabled="true"` 只選擇此規則。若必須使用依賴繼承的代理機制，可對該類別採用有理由且範圍限縮的標準 Roslyn suppression。

## 對應實作與測試

- 規則與適用性：[OutboundAdapterAnalyzer.cs](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.0/src/Analyzers/ArchPrecept.Analyzers.Core/OutboundAdapterAnalyzer.cs)、[ConfigurationCoverageAnalyzer.cs](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.0/src/Analyzers/ArchPrecept.Analyzers.Core/ConfigurationCoverageAnalyzer.cs)。
- 內建及自有契約測試：[OutboundAdapterAnalyzerTests.cs](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.0/tests/Analyzers/ArchPrecept.Analyzers.Core.Tests/OutboundAdapterAnalyzerTests.cs)。
- 套件 consumer：[Test-PackageConsumer.ps1](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.0/eng/Test-PackageConsumer.ps1)。規則 ID、Profile 與證據對應見 [Rule Catalog](../../rules/catalog.xml)。
