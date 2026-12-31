---
title: "APDDD1013：Projection 不應執行持久化寫入"
diagnostic_id: "APDDD1013"
document_version: 0.6
status: "draft"
lang: "zh-TW"
canonical_path: "docs/diagnostics/APDDD1013.md"
---

# APDDD1013：Projection 不應執行持久化寫入

[.NET 的觸發條件與範例](#適用範圍與觸發條件) · [Rust 0.1.0 候選版（部分支援）](#rust-的判定與限制)

## 目的與預設嚴重性

整理查詢結果時，`List<T>.Add` 和 `DbSet<T>.Add` 都叫作 `Add`，為什麼只有後者會被標出來？

前者把資料加入記憶體中的清單，後者會把新增資料的工作交給資料存取工具。這條規則檢查讀取端投影有沒有呼叫已辨識的持久化寫入方法。

`legacy` 和 `core` 規則組都會啟用這條規則，預設嚴重性為警告（`warning`）。

## 設計理由與取捨

若讀取訂單摘要時順手儲存資料，一次重新整理畫面就可能改變資料庫狀態。把查詢與更新分開，能讓讀取端的行為比較容易預期，代價是必須另外安排誰來更新查詢需要的資料。

這裡的投影（`projection`）指[負責查詢的介面或服務](../product/rule-design-rationale.md#repository)。消費事件並更新讀取模型的投影更新器（Projector）有不同的責任。

## 適用範圍與觸發條件

分析器會在 `projection` 型別中解析呼叫實際繫結到的執行個體方法，再核對宣告該方法的契約。

| 方法所屬角色 | 會觸發診斷的方法 |
| --- | --- |
| `db-context` | `SaveChanges`、`SaveChangesAsync`、`Add`、`AddAsync`、`Update`、`Remove` |
| `db-set` | `Add`、`AddAsync`、`Update`、`Remove` |

覆寫的方法與明確、隱含的介面實作都會回查。若關閉命名慣例，衍生類別自行新增的同名方法不會單憑名稱就視為原契約的寫入操作。下例採用預設的 `legacy` 命名慣例，以 `IProjection` 辨識讀取端。

## 違規範例

假設原本只要收集符合條件的訂單，卻誤把訂單加入 Entity Framework Core 的資料集。即使此處沒有呼叫 `SaveChanges()`，`Add` 也會收到診斷。

```csharp
using Microsoft.EntityFrameworkCore;

public interface IProjection { }
public sealed record Order(int Id);

public sealed class OrderProjection : IProjection
{
    public void Collect(DbSet<Order> results, Order order) => results.Add(order);
}
```

## 合規範例

若目的只是整理回傳資料，使用記憶體中的集合即可。

```csharp
using System.Collections.Generic;

public interface IProjection { }
public sealed record Order(int Id);

public sealed class OrderProjection : IProjection
{
    public void Collect(List<Order> results, Order order) => results.Add(order);
}
```

## 修正指引

先確認呼叫端要讀資料，還是要更新讀取模型。讀取流程應移除資料庫寫入，必要的更新則放回負責更新的元件。若投影更新器因命名或設定同時符合 `projection`，請核對角色設定，確認哪些型別才是讀取入口。

## 已知限制與例外

只檢查表列方法，略過靜態方法及工具產生的程式碼。任意 SQL、批次處理、擴充方法與跨方法的間接寫入都可能超出範圍。自訂資料存取契約要有明確角色或適用的命名慣例。

沒有 `projection` 角色的投影更新器不受這條規則約束。分析器仍無法證明它只更新自己負責的讀取模型，也不會判斷外部操作是否成功。

## 設定與 Suppression

在[分析器設定檔](../product/analyzer-policy.md)選用 `legacy` 或 `core`，或以 `<Rule id="APDDD1013" enabled="true" />` 單獨啟用這條規則。

規則啟用後，可在 `.editorconfig` 的 `[*.cs]` 區段設定 `dotnet_diagnostic.APDDD1013.severity`。若只需略過一段程式碼，請依[局部抑制範例](README.md#調整嚴重性與局部抑制)限定範圍並註明原因。

## Rust 的判定與限制

`projection` 透過 `db-context` 呼叫 `save_changes()`，或透過已辨識的工作階段或集合呼叫 `add()`，請把寫入移到負責更新的流程。其他型別上的同名方法不算持久化寫入。

[受檢角色與限制](https://github.com/YuChia-Wei/ArchPrecept/blob/main/docs/rust/diagnostics.md#應用操作儲存與轉換) · [設定與停用規則](https://github.com/YuChia-Wei/ArchPrecept/blob/main/docs/rust/getting-started.md#選取規則與設定嚴重性)

## 對應實作與測試

**.NET 分析器**

- 檢查邏輯見 [ProjectionReadOnlyAnalyzer.cs](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/src/Analyzers/ArchPrecept.Analyzers.Core/ProjectionReadOnlyAnalyzer.cs)、[PersistenceWriteFacts.cs](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/src/Analyzers/ArchPrecept.Analyzers.Core/PersistenceWriteFacts.cs)、[RoleClassifier.cs](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/src/Analyzers/ArchPrecept.Analyzers.Core/RoleClassifier.cs)、[AnalyzerConfiguration.cs](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/src/Analyzers/ArchPrecept.Analyzers.Core/AnalyzerConfiguration.cs)。
- 測試案例見 [ProjectionReadOnlyAnalyzerTests.cs](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/tests/Analyzers/ArchPrecept.Analyzers.Core.Tests/ProjectionReadOnlyAnalyzerTests.cs)、[LocalPredicatePrecisionTests.cs](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/tests/Analyzers/ArchPrecept.Analyzers.Core.Tests/LocalPredicatePrecisionTests.cs)。
- [規則目錄](../../rules/catalog.xml) 中的 `AP-PROJECTION-001` 對應 `APDDD1013`。
- [套件安裝驗證](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/eng/Test-PackageConsumer.ps1)

**Rust 候選版**

[判定邏輯](https://github.com/YuChia-Wei/ArchPrecept/blob/main/src/rust/crates/archprecept-analyzers-core/src/mutation.rs) · [測試案例](https://github.com/YuChia-Wei/ArchPrecept/blob/main/src/rust/crates/archprecept-analyzers-core/tests/mutation.rs)
