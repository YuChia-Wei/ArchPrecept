---
title: "APDDD1020：Outbound Adapter 須封裝持久化型別"
diagnostic_id: APDDD1020
document_version: 0.1
status: draft
lang: zh-TW
canonical_path: docs/diagnostics/APDDD1020.md
---

# APDDD1020：Outbound Adapter 須封裝持久化型別

## 目的與預設嚴重性

避免具體 Outbound Adapter 的額外公開 API 將 ORM 相依傳給呼叫端。官方 port 的具體實作預設啟用，嚴重性為 Warning。自有契約可透過 `adapters` 或個別規則啟用。

## 設計理由與取捨

依 [Clean Architecture 的相依方向](../product/methodology-references.md#s2)及 [Hexagonal Architecture 的 Port／Adapter 邊界](../product/methodology-references.md#s3)，呼叫端沿 Port 表達需求，外圍 Adapter 管理資料存取機制。把 ORM 型別留在 Adapter 內可降低呼叫端對 ORM API 的耦合，必要資料須由 Adapter 轉換成 Port 所定義的表示。公開建構式仍可接收 ORM 型別，讓 Composition Root 注入具體相依。[Outbound Adapter 的規則設計](../product/rule-design-rationale.md#outbound-adapter)

## 適用範圍與觸發條件

涵蓋具備內建或明確映射證據的 repository（含其子角色）、domain-event-dispatcher、integration-event-publisher 與 outbox-port 的非抽象具體類別。若類別宣告的公開欄位型別、公開屬性或索引子的型別／參數、公開非 Port 一般方法的回傳／參數，直接符合 `db-context` 或 `db-set` 角色，診斷定位到該成員並附上 Adapter 角色證據。

ORM 角色依實際組件與型別、其衍生型別或明確映射判定。[設定與角色辨識](../product/analyzer-policy.md)

## 違規範例

```csharp
using ArchPrecept.Contracts.Application;
using Microsoft.EntityFrameworkCore;

public sealed class ProductReader(DbContext context) : IQueryRepository
{
    public DbContext Context => context;
}
```

## 合規範例

```csharp
using ArchPrecept.Contracts.Application;
using Microsoft.EntityFrameworkCore;

public sealed class ProductReader : IQueryRepository
{
    private readonly DbContext context;

    public ProductReader(DbContext context) => this.context = context;
}
```

## 修正指引

將 ORM 欄位與屬性保留在 Adapter 內部。若呼叫端確實需要查詢資料，請依用途透過 Port 回傳識別碼、純量或 Read Model。在 Composition Root 註冊 Port 與 Adapter，由組裝程式提供建構式相依。

## 已知限制與例外

公開建構式、實作已辨識 Port 的一般方法（依實際介面成員對應）、不屬公開的成員及 generated code 都略過。規則讀取具體類別自身宣告的公開成員簽章。基底型別宣告的繼承成員、陣列元素、泛型包裝型別引數、成員內部資料與執行期回傳的實際型別都在適用範圍之外。規則也涵蓋明確映射的自有持久化型別。診斷只判定宣告邊界，交易、連線與傳遞行為需另以執行證據驗證。

## 設定與 Suppression

```xml
<ArchPrecept version="1" profiles="adapters" namingConventions="false">
  <Role name="outbox-port" metadataName="Shop.IOutbox" assembly="Shop" />
  <Role name="db-context" metadataName="Shop.StoreSession" assembly="Shop" />
  <Expected type="Shop.SqlOutbox" role="outbox-port" />
  <Rule id="APDDD1020" severity="error" />
</ArchPrecept>
```

使用內建契約及 EF Core 符號時可省略對應映射。也可單獨設定 `enabled="true"`。保留必要例外時，可在最小範圍依標準 Roslyn suppression 調整。

## 對應實作與測試

- 規則與適用性：[OutboundAdapterAnalyzer.cs](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.0/src/Analyzers/ArchPrecept.Analyzers.Core/OutboundAdapterAnalyzer.cs)、[ConfigurationCoverageAnalyzer.cs](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.0/src/Analyzers/ArchPrecept.Analyzers.Core/ConfigurationCoverageAnalyzer.cs)。
- 內建及自有契約測試：[OutboundAdapterAnalyzerTests.cs](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.0/tests/Analyzers/ArchPrecept.Analyzers.Core.Tests/OutboundAdapterAnalyzerTests.cs)。
- 套件 consumer：[Test-PackageConsumer.ps1](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.0/eng/Test-PackageConsumer.ps1)。規則 ID、Profile 與證據對應見 [Rule Catalog](../../rules/catalog.xml)。
