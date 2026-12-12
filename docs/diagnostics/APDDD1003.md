---
title: "APDDD1003：Domain 模型不應相依 DbContext（Domain model should not depend on DbContext）"
diagnostic_id: APDDD1003
document_version: 0.5
status: draft
lang: zh-TW
canonical_path: docs/diagnostics/APDDD1003.md
---

# APDDD1003：Domain 模型不應相依 DbContext

## 目的與預設嚴重性

此規則避免 Aggregate 或 Entity 直接引用 `DbContext` 型別，讓 Domain 模型維持與持久化基礎設施分離。

| 項目 | 值 |
| --- | --- |
| Diagnostic ID | `APDDD1003` |
| Descriptor 標題 | `Domain model should not depend on DbContext` |
| 類別 | `Architecture` |
| 預設嚴重性 | `warning` |
| 啟用條件 | 官方 Entity 與 Aggregate Root 契約預設啟用。其他型別可由 `legacy`、`core` 或個別 Rule 啟用 |

## 設計理由與取捨

[Clean Architecture 的依賴方向及 DDD Aggregate 邊界](../product/rule-design-rationale.md#domain)支持領域行為獨立於資料存取機制。不變條件若依賴 DbContext 或其生命週期，領域推演與測試就被 Provider 行為綁定；產品因此限制 Aggregate／Entity 對此類型的相依。

代價是持久化模型可能需要額外轉換及 Adapter。這項理由涵蓋領域隔離方向，目前 Analyzer 只檢查已辨識的 db-context 型別參考；未回報其他 SDK、I/O 或跨專案依賴，不代表已驗證這些相依。

## 適用範圍與觸發條件

檢查已辨識為 aggregate 或 entity 的 class／record／struct／record struct 宣告中的型別語法。被參考型別若辨識為 db-context，則在該次參考位置回報。內建 EF Core DbContext、明確自有 mapping 與選用的 DbContext 命名慣例都由中央分類器處理。

角色由共用 `RoleClassifier` 辨識：明確 mapping → 內建／繼承契約 → 可選命名慣例。所有一般規則略過 generated code。目前未設定時採 `legacy`，以下名稱式範例以此預設為前提；選定 Profile 與規則適用性見 [設定與角色契約](../product/analyzer-policy.md) 與 [唯一 Catalog](../../rules/catalog.xml)。

## 違規範例

```csharp
using Microsoft.EntityFrameworkCore;

public sealed class OrderAggregate
{
    private readonly DbContext dbContext;

    public OrderAggregate(DbContext dbContext)
    {
        this.dbContext = dbContext;
    }
}
```

欄位與建構式參數都是候選 class 內的型別使用；各出現位置都可能產生 `APDDD1003`。

## 合規範例

```csharp
public sealed class OrderAggregate
{
    public OrderAggregate(string id)
    {
        Id = id;
    }

    public string Id { get; }
}

// DbContext 應位於 Repository 或其他 Infrastructure 實作中，
// 而不是 Aggregate 內。
```

## 修正指引

1. 從 Aggregate／Entity 的欄位、屬性、建構式與方法簽章移除 `DbContext` 與其衍生型別。
2. 將查詢、追蹤、交易與持久化工作移至 Infrastructure Repository、Unit of Work 或 Application Use Case。
3. Aggregate 只接收值、值物件與領域抽象所需資料；需要外部資料時，先在 Application 層取得並以明確輸入傳入。
4. 若因框架模型需要保留基礎設施型別，先確認此 class 是否真的是 Domain Aggregate；不要只靠 suppression 掩蓋責任混合。

## 已知限制與例外

掃描型別語法而非跨 Project 相依圖。欄位、屬性、參數、回傳及方法內可解析的型別語法屬分析範圍；巢狀型別按自身角色評估，不因位於 Aggregate 內就歸責外層。此規則不是所有 Infrastructure API 的完整清單；其他資料庫、I/O 或 runtime 服務需另訂 mapping／規則。型別無法解析時不產生具體依賴診斷；編譯錯誤或 APDDD0001 不能當成通過。

| 案例 | 本版結果與證明界線 |
| --- | --- |
| Aggregate 直接欄位／屬性／參數引用明選 db-context | 各型別語法位置回報 |
| 巢狀 Infrastructure adapter 引用 DbContext，外層 Aggregate 沒有該依賴 | 不將巢狀依賴歸責外層 |
| 同名無關 DbContext、名稱慣例關閉 | 不推定持久化角色 |
| 未映射的其他資料庫 SDK | 未分析，不證明沒有技術依賴 |

診斷 properties 記錄 ruleId、role、roleEvidence、confidence 與型別。命名慣例是低信心證據；零診斷不能當成完整架構合格。需要覆蓋證據時用 `Expected` 明確宣告範圍，未辨識／generated／停用分別由 APDDD0002 回報；載入或設定失敗另處理。

## 設定與 Suppression

可用兩層 AdditionalFiles 設定 Profile、明確角色及單一規則 enabled／severity；設定格式與優先序見 [採用政策](../product/analyzer-policy.md)。標準 Roslyn severity 最後套用，但不會自行啟用被 Profile 排除的規則。

```ini
[*.cs]
dotnet_diagnostic.APDDD1003.severity = warning
```

可選 none／silent／suggestion／warning／error。暫時例外可使用最小範圍的 `#pragma warning disable APDDD1003`／restore，並留下理由；不要以改名或整個 repository suppression 代替確認角色。

## 對應實作與測試

- 實作：[AggregateInfrastructureDependencyAnalyzer.cs](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.0/src/Analyzers/ArchPrecept.Analyzers.Core/AggregateInfrastructureDependencyAnalyzer.cs)。
- 角色／設定：[RoleClassifier.cs](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.0/src/Analyzers/ArchPrecept.Analyzers.Core/RoleClassifier.cs)、[AnalyzerConfiguration.cs](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.0/src/Analyzers/ArchPrecept.Analyzers.Core/AnalyzerConfiguration.cs)。
- 描述項由 [Catalog](../../rules/catalog.xml) 建立，包含 Rule ID、Profile、機制、來源與 HelpLink；不另維護第二份規則 metadata。
- 語意案例：`AggregateInfrastructureDependencyAnalyzerTests`；共用能力：`SharedRoleIntegrationTests`、`RoleClassifierTests`、`ConfigurationCoverageAnalyzerTests`。
- 真實套件：現有 [Test-PackageConsumer.ps1](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.0/eng/Test-PackageConsumer.ps1) 的 SDK 8／10 consumer；測試與執行可獨立使用。
