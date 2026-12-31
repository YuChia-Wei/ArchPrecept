# ArchPrecept 開發導覽

[根目錄協作入口](../AGENTS.md)定義開發邊界、授權、驗證與暫存資料的共同規則。查目前可以使用的功能時，先從[產品手冊](../docs/README.md)選擇語言與版本。.NET 0.3.1 已發布。Rust 0.1.0 仍是本機候選版。

| 工作 | 來源 |
|---|---|
| 產品範圍、能力、相依與驗收 | [產品決策](../docs/product/README.md#已確認的產品決策)、[PRD](product/prd.md) |
| .NET 分析器、契約與範本 | [安裝與首次診斷](../docs/dotnet/getting-started.md)、[套件分工](../docs/dotnet/package-usage.md)、[範本](../docs/dotnet/templates.md) |
| Rust 命令列與架構測試 | [試用指南](../docs/rust/getting-started.md)、[目前的判定範圍](../docs/rust/diagnostics.md)、[開發與套件規劃](product/rust-analysis.md) |
| 兩種語言的共用規則 | [診斷手冊](../docs/diagnostics/README.md)、[實作對照與驗收](../tests/conformance/README.md)、[第一階段技術評估](product/rust-diagnostics.md) |
| 領域驅動設計、整潔架構與六角架構 | [規則設計理由](../docs/product/rule-design-rationale.md)、[Framework 採用](standards/framework-adoption.md) |
| 事件重播、待提交事件與版本確認 | [.NET 事件溯源](../docs/product/event-sourcing-contract.md)、[Rust 重播與提交](../docs/rust/contracts.md#重播與提交) |
| 訊息資料、發布介面與外部交付 | [.NET 訊息契約](../docs/product/messaging-contract.md)、[Rust 訊息發布](../docs/rust/contracts.md#訊息發布) |
| 文件正式來源、規則與診斷的對應 | [文件治理與規則追溯](governance/document-governance-and-traceability.md) |
| 版本、相容性、交付 | [版本政策](../docs/releases/version-policy.md)、[套件與文件發布](releases/cicd-plan.md) |
| 既有工作、驗收與實作範圍 | [ArchPrecept Issues](https://github.com/YuChia-Wei/ArchPrecept/issues) |

討論領域設計時，請用業務案例說明團隊共用的詞彙、限界上下文與聚合必須維護的條件。討論架構時，請說明責任由誰負擔、依賴哪個介面、由哪個轉接器接上外部技術，以及這樣分工的代價。兩者相關時，請用同一個案例檢查技術設計能否維持領域規則。

## 驗證入口

| 變更類型 | 驗證 |
|---|---|
| 文件或規範 | 核對適用版本、內容、來源、連結與差異。網站另查 [DocFX 本機建置與歷史網址](releases/cicd-plan.md#文件發布)。 |
| 共用規則與語言映射 | 用 [Get-RuleCoverage.ps1](../tests/conformance/Get-RuleCoverage.ps1) 查實作範圍，再重現各語言受影響的正反例。 |
| .NET 建置、測試與套件 | 先用 `dotnet --list-sdks` 和 `dotnet --version` 核對主機與 [global.json](../global.json)，再使用 [.NET 建置入口](../eng/dotnet/Build-Packages.ps1)。 |
| .NET 安裝與公開 API | 用 [.NET 套件採用驗收](../eng/dotnet/Test-PackageConsumer.ps1) 分別指定 `-SdkMajor 8` 或 `-SdkMajor 10`，核對該版成品。 |
| Rust 程式、設定與公開文件 | 執行 [Test-Workspace.ps1](../eng/rust/Test-Workspace.ps1)。公開 API 文件另以 `cargo doc` 產生，見[本機驗收步驟](releases/cicd-plan.md#在本機驗收七個成品)。 |
| Rust 封裝與安裝方式 | [Rust 封裝入口](../eng/rust/Build-Packages.ps1)會從解開的 crate 執行[採用驗收](../eng/rust/Test-PackageConsumer.ps1)。正式來源仍待另行驗證。 |
| 合併與發布 | 依[發布要求](releases/cicd-plan.md#發布要求觸發的文件與規則檢查)核對適用項目，分開看 [.NET 首個正式版條件](releases/cicd-plan.md#首個正式版條件)與 [Rust 獨立發行規劃](releases/cicd-plan.md#rust-release)。 |

### 選用的 Analyzer 變異測試

變更共用判定或調查漏報時，先選一個測試應能抓到的錯誤。例如 [APDDD1031](../docs/diagnostics/APDDD1031.md) 要檢查一般方法的時鐘參數。即使第一個參數是時間值，第二個參數是 `TimeProvider`，仍須在第二個參數回報違規。只有方法的 `evaluated` 紀錄無法確認這一點。[對照案例](../tests/dotnet/Analyzers/ArchPrecept.Analyzers.Core.Tests/EntityPurityAnalyzerTests.cs)

[測試專用工具清單](../tests/dotnet/Analyzers/.config/dotnet-tools.json) 固定 [Stryker.NET 5.2.0](https://www.nuget.org/packages/dotnet-stryker/5.2.0)。它會暫時替換測試輸出中的 Analyzer DLL。請在獨立的開發副本中從根目錄執行，避免其他建置或測試共用輸出。各步成功後再繼續。

```powershell
Set-Location tests/dotnet/Analyzers/ArchPrecept.Analyzers.Core.Tests
dotnet tool restore
dotnet test
dotnet stryker --skip-version-check --output ../../../../artifacts/stryker/entity
dotnet test --no-build
```

[預設範圍](../tests/dotnet/Analyzers/ArchPrecept.Analyzers.Core.Tests/stryker-config.json) 只選 `EntityPurityAnalyzer.cs`。可用 [`--mutate`](https://stryker-mutator.io/docs/stryker-net/configuration/) 改選檔案或字元範圍。若中斷或還原失敗，先重建原始組件再重測。

從該次 JSON 或 HTML 核對來源位置、替換內容、狀態和攔截的測試。若只檢查第一個參數的錯誤未被自動產生，可在副本中單獨限制 APDDD1031 的判斷，確認上述案例因第二個參數漏報而失敗，還原後重測。存活時先判斷是否改變契約行為，再決定是否補測。未覆蓋、逾時、編譯失敗與略過須分開判讀。這項檢查不設分數門檻。

PowerShell 報告沿用 [Pester 測試](../tests/dotnet/Conformance/ScopeReport.Tests.ps1)。例如只有 `applicable` 且無可配對執行證據時，報告須保留 `unknown`。套件載入及下游建置另由 consumer 驗證。
