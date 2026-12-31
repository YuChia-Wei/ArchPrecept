---
title: "APDDD1020：Outbound Adapter 須封裝持久化型別"
diagnostic_id: APDDD1020
document_version: 0.2
status: draft
lang: zh-TW
canonical_path: docs/diagnostics/APDDD1020.md
---

# APDDD1020：Outbound Adapter 須封裝持久化型別

[.NET 的觸發條件與範例](#適用範圍與觸發條件) · [Rust 0.1.0 候選版（部分支援）](#rust-的判定與限制)

## 目的與預設嚴重性

儲存庫的建構子可以接收 `DbContext`，為什麼把它放在公開屬性上卻會收到警告？

建立儲存庫時，組裝程式需要把資料庫連線相關的相依物件交給它。若另外公開 `Context`，取得儲存庫的呼叫端也能直接操作資料庫。

預設為警告（`warning`）。若使用 ArchPrecept 的儲存庫、領域事件分派或整合事件發布契約，預設就會檢查對應的具體實作。

## 設計理由與取捨

依[相依方向](../product/methodology-references.md#s2)與[介面和轉接器的分工](../product/methodology-references.md#s3)，應用程式提出的是「查產品名稱」這類需求。資料怎麼查，由外層的轉接器處理。這樣換掉資料存取工具時，通常只要修改實作，代價是要先定義查詢結果並轉換資料。[轉接器的設計取捨](../product/rule-design-rationale.md#outbound-adapter)

## 適用範圍與觸發條件

檢查有明確契約依據的非抽象、非靜態類別，角色包括儲存庫及其各種子角色、領域事件分派器、整合事件發布器與寄件匣介面（`outbox-port`）。要有內建契約或明確的 `Role` 設定，光是名稱以 `Repository` 結尾還不夠。

分析器會在類別自行宣告的下列公開成員上，檢查有沒有直接使用 `DbContext`、`DbSet<T>`、其衍生型別，或明確指定為 `db-context`、`db-set` 的型別。

- 欄位的型別。
- 屬性及索引子的型別，以及索引子的參數。
- 契約以外的一般方法的回傳型別與參數。

資料存取型別也必須有組件與型別符號或設定作為依據。診斷會標在暴露該型別的成員上。

## 違規範例

以下兩個範例都參考 `ArchPrecept.Contracts.Application` 與 `Microsoft.EntityFrameworkCore`。這裡的問題是公開的 `Context` 屬性。

```csharp
using ArchPrecept.Contracts.Application;
using Microsoft.EntityFrameworkCore;

public sealed class ProductReader(DbContext context) : IQueryRepository
{
    public DbContext Context => context;
}
```

## 合規範例

讓建構子照常接收 `DbContext`，只有 `ProductReader` 的內部實作能取得它。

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

先確認呼叫端透過 `Context` 做了什麼。若只是讀取產品資料，在查詢介面上提供需要的方法，回傳名稱、識別碼或查詢結果物件。把查詢留在轉接器內，再移除對外公開的資料庫物件。

## 已知限制與例外

建構子、非公開成員、工具產生的程式碼及只在基底類別宣告的成員不在範圍內。對於一般方法，分析器也會比對介面成員與實際實作的覆寫關係，略過已辨識契約要求的方法。

檢查只看直接宣告的型別。陣列元素、泛型引數、包裝物件的內部資料與執行時真正傳回的物件都不會展開。沒有警告也無法確認交易、連線或訊息交付是否正確。

## 設定與 Suppression

自訂轉接器可以選用 `adapters` 規則組或單獨啟用 `APDDD1020`。例如 `Shop` 組件有自己的寄件匣介面與資料庫工作階段，可以在[設定檔](../product/analyzer-policy.md)中指定角色，要求追蹤 `SqlOutbox`，並將違規調高為錯誤。

```xml
<ArchPrecept version="1" profiles="adapters" namingConventions="false">
  <Role name="outbox-port" metadataName="Shop.IOutbox" assembly="Shop" />
  <Role name="db-context" metadataName="Shop.StoreSession" assembly="Shop" />
  <Expected type="Shop.SqlOutbox" role="outbox-port" />
  <Rule id="APDDD1020" severity="error" />
</ArchPrecept>
```

規則啟用後，可在 `.editorconfig` 的 `[*.cs]` 區段設定 `dotnet_diagnostic.APDDD1020.severity`。若只需略過一段程式碼，請依[局部抑制範例](README.md#調整嚴重性與局部抑制)限定範圍並註明原因。

## Rust 的判定與限制

公開的儲存庫或發布轉接器若以 `get(&self) -> &Session` 暴露 `db-context`，改回傳呼叫端需要的資料。建構操作與一般方法分開判斷，`Option<&Session>` 這類間接暴露仍須人工檢查。

[受檢角色與限制](https://github.com/YuChia-Wei/ArchPrecept/blob/main/docs/rust/diagnostics.md#應用操作儲存與轉換) · [設定與停用規則](https://github.com/YuChia-Wei/ArchPrecept/blob/main/docs/rust/getting-started.md#選取規則與設定嚴重性)

## 對應實作與測試

**.NET 分析器**

- 檢查邏輯見 [OutboundAdapterAnalyzer.cs](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/src/Analyzers/ArchPrecept.Analyzers.Core/OutboundAdapterAnalyzer.cs)、[ConfigurationCoverageAnalyzer.cs](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/src/Analyzers/ArchPrecept.Analyzers.Core/ConfigurationCoverageAnalyzer.cs)、[RepositoryPortView.cs](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/src/Analyzers/ArchPrecept.Analyzers.Core/RepositoryPortView.cs)。
- 測試案例見 [OutboundAdapterAnalyzerTests.cs](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/tests/Analyzers/ArchPrecept.Analyzers.Core.Tests/OutboundAdapterAnalyzerTests.cs)、[OfficialContractDefaultsTests.cs](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/tests/Analyzers/ArchPrecept.Analyzers.Core.Tests/OfficialContractDefaultsTests.cs)。
- [規則目錄](../../rules/catalog.xml) 中的 `AP-ADAPTER-001` 對應 `APDDD1020`。
- [套件安裝驗證](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/eng/Test-PackageConsumer.ps1)

**Rust 候選版**

[判定邏輯](https://github.com/YuChia-Wei/ArchPrecept/blob/main/src/rust/crates/archprecept-analyzers-core/src/model.rs) · [測試案例](https://github.com/YuChia-Wei/ArchPrecept/blob/main/src/rust/crates/archprecept-analyzers-core/tests/model.rs)
