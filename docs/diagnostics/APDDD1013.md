---
title: "APDDD1013：Projection 不應執行持久化寫入"
diagnostic_id: "APDDD1013"
document_version: 0.5
status: "draft"
lang: "zh-TW"
canonical_path: "docs/diagnostics/APDDD1013.md"
---

# APDDD1013：Projection 不應執行持久化寫入

## 目的與預設嚴重性

- **Diagnostic ID**：<code>APDDD1013</code>
- **標題**：Projection should not perform persistence writes
- **預設 severity**：<code>Warning</code>（預設啟用）

Projection 是讀取端 Port；它不應直接寫入持久化層。將寫入移出此讀取角色，可保持讀寫責任分離，避免查詢意外產生持久化副作用。

## 設計理由與取捨

[CQRS 與讀模型責任](../product/rule-design-rationale.md#repository)支持讓查詢使用適合讀取的模型。此規則的 projection 專指讀取 Port／Service；限制寫入能避免讀取行為暗中改變持久化狀態，代價是更新責任必須明確安排到其他元件。

消費事件並更新自有 Read Store 的 Projector 是另一角色，官方 Event Sourcing 模式也描述物化檢視更新，不能把本規則擴成所有 Projector 禁寫。現版僅涵蓋指定資料存取 API，不分析任意 SQL 或所有 Provider。

## 適用範圍與觸發條件

檢查已辨識為 projection 的型別內方法呼叫。`SaveChanges`／`SaveChangesAsync` 須對應 db-context 契約宣告的 API，Add／AddAsync／Update／Remove 須對應 db-context／db-set 契約宣告的 API；包含 override 鏈及顯式／隱式介面實作。精確映射或內建根的衍生型別新增無關同名方法，不會只因繼承角色就視為該 API。明選名稱慣例仍依其低信心契約判定。這裡 projection 指讀取端 port，不把 ES projector 更新 read model 自動套用為同一角色。

角色由共用 `RoleClassifier` 辨識：明確 mapping → 內建／繼承契約 → 可選命名慣例。所有一般規則略過 generated code。目前未設定時採 `legacy`，以下名稱式範例以此預設為前提；選定 Profile 與規則適用性見 [設定與角色契約](../product/analyzer-policy.md) 與 [唯一 Catalog](../../rules/catalog.xml)。

## 違規範例

~~~csharp
public interface IProjection
{
}

public class DbContext
{
    public void SaveChanges()
    {
    }
}

public sealed class OrderProjection : IProjection
{
    private readonly DbContext dbContext = new();

    public void Execute()
    {
        dbContext.SaveChanges(); // APDDD1013
    }
}
~~~

## 合規範例

~~~csharp
using System.Collections.Generic;

public interface IProjection
{
}

public sealed class OrderProjection : IProjection
{
    public void Execute(List<object> results, object item)
    {
        results.Add(item);
    }
}
~~~

<code>List&lt;T&gt;.Add</code> 的宣告型別不是 <code>DbContext</code> 或 <code>DbSet</code>，所以不會觸發。

## 修正指引

1. 從 Projection 移除 <code>SaveChanges</code>、<code>Add</code>、<code>Update</code>、<code>Remove</code> 等持久化寫入。
2. 將需要寫入的責任放入 Command、Use Case、Repository 或明確的寫入端處理流程。
3. 若 Projection 只需建構回應資料，改用記憶體集合、純 DTO 轉換或由呼叫端管理查詢結果。
4. 保留 Projection 的輸入與輸出為讀取端資料，不以 Projection 兼任投影更新或交易提交。

## 已知限制與例外

只檢查列出的已知 instance 寫入 API，不分析任意 SQL／批次 wrapper／未列 extension API；普通 List<T>.Add 不視為 db-set。自有持久化契約需明確 mapping 或選用命名慣例；mapping 的根所宣告方法名稱構成該能力契約，並非任意同名方法都有持久化副作用。

| 案例 | 本版結果與證明界線 |
| --- | --- |
| Query reader 呼叫明選契約的 SaveChanges、實作或覆寫 | 回報 APDDD1013 |
| 同名無關方法，或 framework namespace 位於無關 assembly，名稱慣例關閉 | 不推定持久化 API |
| Projector 更新自有 read store，未選 projection 讀取角色 | 不套用本規則；不代表已驗證 store 所有權 |
| Projector 同時被選為 projection 讀取角色 | 讀取角色的禁止寫入仍生效 |
| Projector 更新 command store 或對外呼叫 | 本版未建模 store owner／跨方法副作用，不能以無診斷作為合法證明 |

診斷 properties 記錄 ruleId、role、roleEvidence、confidence 與型別。命名慣例是低信心證據；零診斷不能當成完整架構合格。需要覆蓋證據時用 `Expected` 明確宣告範圍，未辨識／generated／停用分別由 APDDD0002 回報；載入或設定失敗另處理。

## 設定與 Suppression

可用兩層 AdditionalFiles 設定 Profile、明確角色及單一規則 enabled／severity；設定格式與優先序見 [採用政策](../product/analyzer-policy.md)。標準 Roslyn severity 最後套用，但不會自行啟用被 Profile 排除的規則。

```ini
[*.cs]
dotnet_diagnostic.APDDD1013.severity = warning
```

可選 none／silent／suggestion／warning／error。暫時例外可使用最小範圍的 `#pragma warning disable APDDD1013`／restore，並留下理由；不要以改名或整個 repository suppression 代替確認角色。

## 對應實作與測試

- 實作：[ProjectionReadOnlyAnalyzer.cs](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.1.0/src/Analyzers/ArchPrecept.Analyzers.Core/ProjectionReadOnlyAnalyzer.cs)。
- 角色／設定：[RoleClassifier.cs](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.1.0/src/Analyzers/ArchPrecept.Analyzers.Core/RoleClassifier.cs)、[AnalyzerConfiguration.cs](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.1.0/src/Analyzers/ArchPrecept.Analyzers.Core/AnalyzerConfiguration.cs)。
- 描述項由 [Catalog](../../rules/catalog.xml) 建立，包含 Rule ID、Profile、機制、來源與 HelpLink；不另維護第二份規則 metadata。
- 語意案例：`ProjectionReadOnlyAnalyzerTests`；共用能力：`SharedRoleIntegrationTests`、`RoleClassifierTests`、`ConfigurationCoverageAnalyzerTests`。
- 真實套件：現有 [Test-PackageConsumer.ps1](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.1.0/eng/Test-PackageConsumer.ps1) 的 SDK 8／10 consumer；測試與執行可獨立使用。
