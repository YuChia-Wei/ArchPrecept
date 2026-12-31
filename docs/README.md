# ArchPrecept 套件使用手冊

如果查詢訂單的介面多了一個 `Delete` 方法，或是訂單自己去讀取系統時間，語言本身都允許這樣做。團隊約定要把查詢和寫入分開，或把到期時間當成參數傳入時，可以讓 ArchPrecept 幫忙找出違反約定的位置。

| 使用環境 | 先跑一個會出現診斷的例子 | 換成自己的專案 |
|---|---|---|
| .NET **0.3.1** 穩定版 | [安裝分析器，在查詢介面加入再移除 Delete](dotnet/getting-started.md#首次安裝與診斷驗證) | [設定 C# 角色與規則組](product/analyzer-policy.md) · [選用參考契約](dotnet/package-usage.md) |
| Rust **0.1.0** 本機候選版 | [從原始碼執行 Cargo 子命令，查看訂單讀取時間的位置](https://github.com/YuChia-Wei/ArchPrecept/blob/main/docs/rust/getting-started.md#跑一次範例) | [撰寫架構測試](https://github.com/YuChia-Wei/ArchPrecept/blob/main/docs/rust/getting-started.md#從-cargo-test-執行) · [選用契約](https://github.com/YuChia-Wei/ArchPrecept/blob/main/docs/rust/contracts.md) |

兩種語言都可以沿用自己的型別，不用先安裝參考契約。.NET 在編譯時執行分析器。Rust 要另外執行指令或架構測試，目前尚未上架至 crates.io。相同的 `APDDD` 編號可以用來查設計目的，實際能檢查的程式碼要分開看。[.NET 診斷說明](diagnostics/README.md) · [Rust 各規則的判定範圍](https://github.com/YuChia-Wei/ArchPrecept/blob/main/docs/rust/diagnostics.md)

下面的安裝與升級說明以 .NET 套件為主。[0.3.1 版本說明](releases/0.3.1.md)列出這次補上的診斷範例與 API 說明。從 0.2.0 或更早的版本升級時，請先確認 [0.3.0 起預設啟用的檢查與報告格式變更](releases/0.3.0.md#升級影響)。其他版本見[版本表](#依版本閱讀)和[支援平台與相容政策](releases/version-policy.md)。

## 開始使用

| 在 .NET 專案想做的事 | 從這裡開始 |
|---|---|
| 第一次安裝，選擇專案需要的套件 | [安裝指南](dotnet/getting-started.md) |
| 從空目錄建立可執行的範例專案，再新增代表價格的值物件 `Price` | [Price 範例與範本命令](dotnet/templates.md) |
| 測試 Domain 是否直接參考指定的 Infrastructure 組件 | [加入可自訂的 xUnit 邊界測試](dotnet/architecture-testing.md) |
| 分別驗證實體是否依賴時鐘，以及優惠到期的判斷是否正確 | [AI Collaboration Framework、ArchPrecept 與 Stryker.NET 整合練習](dotnet/aicf-stryker.md) |
| 從編譯器輸出的 靜態分析結果檔案（SARIF）查閱哪些規則適用、哪些有執行紀錄，以及發現了哪些違規 | [評估範圍報告](dotnet/scope-report.md) |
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

這裡列的是 .NET 套件。網站根目錄的手冊會跟著原始碼更新，[穩定版入口](https://yuchia-wei.github.io/ArchPrecept/stable/)則指向最新登錄的固定版。查舊專案時，先看 `PackageReference` 寫的版號。0.3.1 及之前的固定版保留當時的目錄結構、契約 API 與原始碼連結。

| 套件版本 | 當版文件 | 發布紀錄 |
|---|---|---|
| 0.3.1 | [固定版本手冊](https://yuchia-wei.github.io/ArchPrecept/versions/0.3.1/) · [隨包 Markdown 文件](https://github.com/YuChia-Wei/ArchPrecept/tree/v0.3.1/docs) | [診斷範例、API 說明與安裝驗收](releases/0.3.1.md) |
| 0.3.0 | [固定版本手冊](https://yuchia-wei.github.io/ArchPrecept/versions/0.3.0/) · [隨包文件](https://github.com/YuChia-Wei/ArchPrecept/tree/v0.3.0/docs) · [AICF 與 Stryker.NET 整合練習](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.0/docs/aicf-stryker.md) | [官方契約預設檢查、升級影響與安裝驗收](releases/0.3.0.md) |
| 0.2.0 | [固定版本手冊](https://yuchia-wei.github.io/ArchPrecept/versions/0.2.0/) · [隨包文件](https://github.com/YuChia-Wei/ArchPrecept/tree/v0.2.0/docs) · [評估範圍報告](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.2.0/docs/scope-report.md) | [Entity 規則、升級影響與安裝驗收](releases/0.2.0.md) |
| 0.1.0 | [固定版本手冊](https://yuchia-wei.github.io/ArchPrecept/versions/0.1.0/) · [隨包文件](https://github.com/YuChia-Wei/ArchPrecept/tree/v0.1.0/docs) | [正式版發布、安裝驗收與 Preview 升級方式](releases/0.1.0.md) |
| 0.1.0-preview.2 | [固定版本文件](https://github.com/YuChia-Wei/ArchPrecept/tree/v0.1.0-preview.2/docs) | [七個套件於 NuGet.org 與 GitHub Packages 發布](releases/0.1.0-preview.2.md) |
| 0.1.0-preview.1 | [固定版本文件](https://github.com/YuChia-Wei/ArchPrecept/tree/v0.1.0-preview.1/docs) | [七個套件於 NuGet.org 與 GitHub Packages 發布](releases/0.1.0-preview.1.md) |
| 0.0.6-preview | [固定版本文件](https://github.com/YuChia-Wei/ArchPrecept/tree/v0.0.6-preview/docs) | [Domain／Event Sourcing 升級與發布說明](releases/0.0.6-preview.md) |
| 0.0.5-preview | [文件](https://github.com/YuChia-Wei/ArchPrecept/tree/v0.0.5-preview/docs) | [首次提供 starter 與 Value Object 範本](releases/0.0.5-preview.md) |
| 0.0.4-preview | [文件](https://github.com/YuChia-Wei/ArchPrecept/tree/v0.0.4-preview/docs) | [Repository、角色辨識與 Id 初始化行為](releases/0.0.4-preview.md) |
| 0.0.3-preview | [文件](https://github.com/YuChia-Wei/ArchPrecept/tree/v0.0.3-preview/docs) | [0.0.3-preview 發布紀錄](releases/0.0.3-preview.md) |
| 0.0.2-preview | [文件](https://github.com/YuChia-Wei/ArchPrecept/tree/v0.0.2-preview/docs) | [0.0.2-preview 發布紀錄](releases/0.0.2-preview.md) |
| 0.0.1-preview | [文件](https://github.com/YuChia-Wei/ArchPrecept/tree/v0.0.1-preview/docs) | [首次 preview 發布紀錄](releases/preview.md) |
