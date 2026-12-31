# ArchPrecept 套件使用手冊

假設有個介面專門用來查詢訂單，後來有人順手加了一個 `Delete` 方法。光看 C# 的語法，這樣寫可以通過編譯。要怎麼在建置時就發現查詢介面多了刪除功能？

安裝 `ArchPrecept.Analyzers.Core`，讓分析器辨識出這個介面負責查詢，編譯器就能在 `Delete` 上指出 [APDDD1001](diagnostics/APDDD1001.md)。[安裝指南](dotnet/getting-started.md#首次安裝與診斷驗證)用這個例子帶你跑一次建置，再把 `Delete` 從介面移除，確認診斷跟著消失。

除了儲存庫，ArchPrecept 也能在編譯時檢查使用案例、控制器和值物件等角色。既有專案可以在設定檔裡指定自己的介面或基底類別扮演哪個角色。需要現成的領域模型、儲存庫或訊息契約時，再安裝對應的參考契約套件。

本手冊使用 **0.3.1**。想知道這次補了哪些診斷範例與 API 說明，請閱讀 [0.3.1 版本說明](releases/0.3.1.md)。如果你從 0.2.0 或更早的版本升級，請先確認 [0.3.0 起預設啟用的檢查與報告格式變更](releases/0.3.0.md#升級影響)。其他版本見[版本表](#依版本閱讀)和[支援平台與相容政策](releases/version-policy.md)。

## 開始使用

| 我想做的事 | 從這裡開始 |
|---|---|
| 第一次安裝，選擇專案需要的套件 | [安裝指南](dotnet/getting-started.md) |
| 從空目錄建立可執行的範例專案，再新增代表價格的值物件 `Price` | [Price 範例與範本命令](dotnet/templates.md) |
| 測試 Domain 是否直接參考指定的 Infrastructure 組件 | [加入可自訂的 xUnit 邊界測試](dotnet/architecture-testing.md) |
| 分別驗證實體是否依賴時鐘，以及優惠到期的判斷是否正確 | [AI Collaboration Framework、ArchPrecept 與 Stryker.NET 整合練習](dotnet/aicf-stryker.md) |
| 從編譯器輸出的 SARIF 檔案查閱哪些規則適用、哪些有執行紀錄，以及發現了哪些違規 | [評估範圍報告](dotnet/scope-report.md) |
| 避免值物件建立後還能修改內容 | [APDDD1018 修正說明](diagnostics/APDDD1018.md#修正指引) |
| 保留自己的領域介面，只加入分析器 | [安裝分析器並透過 AdditionalFiles 載入設定檔](dotnet/getting-started.md)，再[指定型別的角色並選擇規則組](product/analyzer-policy.md) |
| 在 Domain 或 Application 採用參考契約 | [各套件的最小使用範例、相依與 API 說明](dotnet/package-usage.md) |
| 重播歷史事件以還原聚合根的狀態，或向其他系統發布整合事件 | [事件溯源的重播與提交責任](product/event-sourcing-contract.md) · [訊息契約與整合事件發布介面](product/messaging-contract.md) |

還原參考契約套件後，開發工具可以讀取 `lib/net8.0/` 中與組件同名的 XML 文件，在你使用型別或呼叫方法時顯示說明。

## 查詢建置診斷

用編譯器顯示的 `APDDD` 編號，在[診斷目錄](diagnostics/README.md)查閱觸發條件、範例、修正方式與已知限制。例如 `Price.Amount` 即使使用 `private set`，仍可能觸發 [APDDD1018](diagnostics/APDDD1018.md)。可以先確認分析器為什麼把 `Price` 當成值物件，再檢查價格建立後是否還能改變。規則組、嚴重性與設定合併順序見[分析器設定](product/analyzer-policy.md)。

要了解規則保護的架構責任及採用成本，可閱讀[規則設計依據](product/rule-design-rationale.md)及[方法論來源](product/methodology-references.md)。回報疑似誤判時，請附上套件與 SDK 版本、Diagnostic ID、相關設定及可重現的最小程式片段。[ArchPrecept Issues](https://github.com/YuChia-Wei/ArchPrecept/issues)

## 產品範圍與方向

現行能力、採用邊界、已確認決策及後續目標見[產品範圍與方向](product/README.md)。產品授權及歸屬見 [LICENSE](../LICENSE) 與 [NOTICE](../NOTICE)。

## 依版本閱讀

| 套件版本 | 當版文件 | 發布紀錄 |
|---|---|---|
| 0.3.1 | [固定版本手冊](https://yuchia-wei.github.io/ArchPrecept/versions/0.3.1/) · [隨包 Markdown 文件](https://github.com/YuChia-Wei/ArchPrecept/tree/v0.3.1/docs) | [診斷範例、API 說明與安裝驗收](releases/0.3.1.md) |
| 0.3.0 | [固定版本文件](https://github.com/YuChia-Wei/ArchPrecept/tree/v0.3.0/docs) · [AICF 與 Stryker.NET 整合練習](dotnet/aicf-stryker.md) | [官方契約預設檢查、升級影響與安裝驗收](releases/0.3.0.md) |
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
