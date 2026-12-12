# ArchPrecept 套件使用手冊

官方契約預設檢查、角色映射和報告格式的升級影響見 [0.3.0 版本說明](releases/0.3.0.md)。

ArchPrecept 在 C# 編譯期間檢查 Repository、Use Case、Controller 與 Value Object 等角色的架構規則。你可以在既有模型上安裝 Analyzer 並映射自有契約，也可以按需採用參考契約或用 `dotnet new` 建立範例專案。

本手冊的套件版號與取得方式見 [0.3.0 版本說明](releases/0.3.0.md)。其他版本與驗收記錄見下方的版本表。[支援平台與相容政策](releases/version-policy.md)

## 開始使用

| 我想做的事 | 從這裡開始 |
|---|---|
| 第一次安裝，選擇專案需要的套件 | [安裝指南](getting-started.md) |
| 從空目錄建立可執行的 starter，再新增 `Price` | [Price 範例與範本命令](templates.md) |
| 測試 Domain 是否直接參考指定的 Infrastructure 組件 | [加入可自訂的 xUnit 邊界測試](architecture-testing.md) |
| 確認架構規則能攔截違規，並驗證測試能抓到到期時間算錯 | [AICF、ArchPrecept 與 Stryker.NET 整合練習](aicf-stryker.md) |
| 從 SARIF 分辨規則適用、可見的執行證據與違規 | [評估範圍報告](scope-report.md) |
| 修正 Value Object 的可變狀態 | [APDDD1018 修正說明](diagnostics/APDDD1018.md#修正指引) |
| 保留自己的領域介面，只加入 Analyzer | [安裝 Analyzer 與設定 AdditionalFiles](getting-started.md)，再[映射契約型別並選擇 Profile](product/analyzer-policy.md) |
| 在 Domain 或 Application 採用參考契約 | [各套件的最小使用範例、相依與 API 說明](package-usage.md) |
| 重播 Aggregate 事件，或向外部發布訊息 | [Event Sourcing 的重播與提交責任](product/event-sourcing-contract.md) · [Messaging 的訊息契約與 publisher port](product/messaging-contract.md) |

還原 Contracts 套件後，IDE 可從 `lib/net8.0/` 中與 DLL 同名的 XML 顯示個別 API 說明。

## 查詢建置診斷

依編譯器或 IDE 顯示的 `APDDD` 編號，在[診斷目錄](diagnostics/README.md)查觸發條件、範例、修正方式與已知限制。例如 `Price.Value` 因公開 setter 觸發 [APDDD1018](diagnostics/APDDD1018.md) 時，可先核對 Value Object 的角色辨識，再決定如何限制可變狀態。Profile、severity 與設定合併順序見 [Analyzer 設定](product/analyzer-policy.md)。

要了解規則保護的架構責任及採用成本，可閱讀[規則設計依據](product/rule-design-rationale.md)及[方法論來源](product/methodology-references.md)。回報疑似誤判時，請附上套件與 SDK 版本、Diagnostic ID、相關設定及可重現的最小程式片段。[ArchPrecept Issues](https://github.com/YuChia-Wei/ArchPrecept/issues)

## 產品範圍與方向

現行能力、採用邊界、已確認決策及後續目標見[產品範圍與方向](product/README.md)。產品授權及歸屬見 [LICENSE](../LICENSE) 與 [NOTICE](../NOTICE)。

## 依版本閱讀

| 套件版本 | 當版文件 | 發布紀錄 |
|---|---|---|
| 0.3.0 | [固定版本文件](https://github.com/YuChia-Wei/ArchPrecept/tree/v0.3.0/docs) · [AICF 與 Stryker.NET 整合練習](aicf-stryker.md) | [官方契約預設檢查、升級影響與安裝驗收](releases/0.3.0.md) |
| 0.2.0 | [固定版本文件](https://github.com/YuChia-Wei/ArchPrecept/tree/v0.2.0/docs) · [評估範圍報告](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.2.0/docs/scope-report.md) | [Entity 規則、升級影響與安裝驗收](releases/0.2.0.md) |
| 0.1.0 | [固定版本文件](https://github.com/YuChia-Wei/ArchPrecept/tree/v0.1.0/docs) | [正式版發布、安裝驗收與 Preview 升級方式](releases/0.1.0.md) |
| 0.1.0-preview.2 | [固定版本文件](https://github.com/YuChia-Wei/ArchPrecept/tree/v0.1.0-preview.2/docs) | [七個套件於 NuGet.org 與 GitHub Packages 發布](releases/0.1.0-preview.2.md) |
| 0.1.0-preview.1 | [固定版本文件](https://github.com/YuChia-Wei/ArchPrecept/tree/v0.1.0-preview.1/docs) | [七個套件於 NuGet.org 與 GitHub Packages 發布](releases/0.1.0-preview.1.md) |
| 0.0.6-preview | [固定版本文件](https://github.com/YuChia-Wei/ArchPrecept/tree/v0.0.6-preview/docs) | [Domain／Event Sourcing 升級與發布說明](releases/0.0.6-preview.md) |
| 0.0.5-preview | [文件](https://github.com/YuChia-Wei/ArchPrecept/tree/v0.0.5-preview/docs) | [首次提供 starter 與 Value Object 範本](releases/0.0.5-preview.md) |
| 0.0.4-preview | [文件](https://github.com/YuChia-Wei/ArchPrecept/tree/v0.0.4-preview/docs) | [Repository、角色辨識與 Id 初始化行為](releases/0.0.4-preview.md) |
| 0.0.3-preview | [文件](https://github.com/YuChia-Wei/ArchPrecept/tree/v0.0.3-preview/docs) | [0.0.3-preview 發布紀錄](releases/0.0.3-preview.md) |
| 0.0.2-preview | [文件](https://github.com/YuChia-Wei/ArchPrecept/tree/v0.0.2-preview/docs) | [0.0.2-preview 發布紀錄](releases/0.0.2-preview.md) |
| 0.0.1-preview | [文件](https://github.com/YuChia-Wei/ArchPrecept/tree/v0.0.1-preview/docs) | [首次 preview 發布紀錄](releases/preview.md) |
