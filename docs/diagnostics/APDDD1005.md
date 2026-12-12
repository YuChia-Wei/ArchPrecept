---
title: "APDDD1005：Controller 不應直接存取持久化（Controller should not access persistence directly）"
diagnostic_id: APDDD1005
document_version: 0.5
status: draft
lang: zh-TW
canonical_path: docs/diagnostics/APDDD1005.md
---

# APDDD1005：Controller 不應直接存取持久化

## 目的與預設嚴重性

此規則禁止 Controller 直接使用 `DbContext` 或呼叫 `SaveChanges`／`SaveChangesAsync`，使 HTTP 邊界只委派 Application 行為，而不承擔持久化責任。

| 項目 | 值 |
| --- | --- |
| Diagnostic ID | `APDDD1005` |
| Descriptor 標題 | `Controller should not access persistence directly` |
| 類別 | `Architecture` |
| 預設嚴重性 | `error` |
| 預設啟用 | 是 |

## 設計理由與取捨

[應用流程與交付 Adapter 分責](../product/rule-design-rationale.md#http)支持 Controller 委派應用工作。產品禁止 Controller 直接持久化，避免 HTTP 處理同時決定資料存取與交易，導致同一流程難以從訊息、測試或其他入口使用。

代價是需要 Use Case、Port 及對應轉換；明選的純查詢例外也不包含寫入。此版以 DbContext 角色及宣告 API 的符號、override／介面實作定位寫入；同名無關方法不命中，其他儲存 API 仍可能未涵蓋；限制不能被解讀為完整資料存取隔離證明。

## 適用範圍與觸發條件

檢查已辨識為 controller 的非抽象 class／record。其自身型別語法參考 db-context 角色，或呼叫所辨識 db-context／db-set 契約宣告的寫入 API 時回報。API 集合為 DbContext 的 SaveChanges／SaveChangesAsync，以及 DbContext／DbSet 的 Add／AddAsync／Update／Remove；沿 override／interface implementation 解析，不回退到無法解析的語法短名。巢狀型別依自己的角色判斷。

角色由共用 `RoleClassifier` 辨識：明確 mapping → 內建／繼承契約 → 可選命名慣例。所有一般規則略過 generated code。目前未設定時採 `legacy`，以下名稱式範例以此預設為前提；選定 Profile 與規則適用性見 [設定與角色契約](../product/analyzer-policy.md) 與 [唯一 Catalog](../../rules/catalog.xml)。

## 違規範例

```csharp
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

[ApiController]
public sealed class ResourceController : ControllerBase
{
    private readonly AppDbContext dbContext;

    public ResourceController(AppDbContext dbContext)
    {
        this.dbContext = dbContext;
    }

    public void Save()
    {
        dbContext.SaveChanges();
    }
}

public sealed class AppDbContext : DbContext { }
```

`AppDbContext` 的型別使用與 `SaveChanges()` 呼叫都會觸發 `APDDD1005`。

## 合規範例

```csharp
using Microsoft.AspNetCore.Mvc;

public interface ICreateResourceUseCase
{
    void Execute(string name);
}

[ApiController]
public sealed class ResourceController : ControllerBase
{
    private readonly ICreateResourceUseCase useCase;

    public ResourceController(ICreateResourceUseCase useCase)
    {
        this.useCase = useCase;
    }

    public void Create(string name)
    {
        useCase.Execute(name);
    }
}
```

持久化工作應由 Use Case、Repository 或 Infrastructure 實作承接，而非由 Controller 呼叫。

## 修正指引

1. 移除 Controller 對 `DbContext` 或其衍生型別的建構式、欄位、屬性與方法相依。
2. 以明確的 Use Case 介面注入 Application 邊界，將輸入轉交給 Use Case。
3. 將 `SaveChanges`／`SaveChangesAsync` 的交易與持久化安排移至 Use Case、Unit of Work 或 Infrastructure Repository。
4. 將 persistence API 呼叫搬到適當 adapter；私有 helper 內的直接 API 呼叫仍會檢查，普通同名 helper 本身不是 persistence 證據。

## 已知限制與例外

不涵蓋所有持久化 API、SQL、跨方法資料流或 runtime delegation。無法解析的呼叫不會被當成已驗證；搭配編譯錯誤及 Expected 覆蓋狀態判讀。abstract Controller 與 generated code 排除。

診斷 properties 記錄 ruleId、role、roleEvidence、confidence 與型別。命名慣例是低信心證據；零診斷不能當成完整架構合格。需要覆蓋證據時用 `Expected` 明確宣告範圍，未辨識／generated／停用分別由 APDDD0002 回報；載入或設定失敗另處理。

## 設定與 Suppression

可用兩層 AdditionalFiles 設定 Profile、明確角色及單一規則 enabled／severity；設定格式與優先序見 [採用政策](../product/analyzer-policy.md)。標準 Roslyn severity 最後套用，但不會自行啟用被 Profile 排除的規則。

```ini
[*.cs]
dotnet_diagnostic.APDDD1005.severity = error
```

可選 none／silent／suggestion／warning／error。暫時例外可使用最小範圍的 `#pragma warning disable APDDD1005`／restore，並留下理由；不要以改名或整個 repository suppression 代替確認角色。

## 對應實作與測試

- HTTP 分析器與共用持久化判定。 [ControllerComplianceAnalyzer.cs](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.0/src/Analyzers/ArchPrecept.Analyzers.Core/ControllerComplianceAnalyzer.cs) · [DeliveryBoundaryChecks.cs](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.0/src/Analyzers/ArchPrecept.Analyzers.Core/DeliveryBoundaryChecks.cs)
- gRPC 與背景服務的對應規則。 [APDDD1022](APDDD1022.md)
- 角色／設定：[RoleClassifier.cs](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.0/src/Analyzers/ArchPrecept.Analyzers.Core/RoleClassifier.cs)、[AnalyzerConfiguration.cs](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.0/src/Analyzers/ArchPrecept.Analyzers.Core/AnalyzerConfiguration.cs)。
- 描述項由 [Catalog](../../rules/catalog.xml) 建立，包含 Rule ID、Profile、機制、來源與 HelpLink；不另維護第二份規則 metadata。
- 語意案例：`ControllerComplianceAnalyzerTests`；共用能力：`SharedRoleIntegrationTests`、`RoleClassifierTests`、`ConfigurationCoverageAnalyzerTests`。
- 真實套件：現有 [Test-PackageConsumer.ps1](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.0/eng/Test-PackageConsumer.ps1) 的 SDK 8／10 consumer；測試與執行可獨立使用。
