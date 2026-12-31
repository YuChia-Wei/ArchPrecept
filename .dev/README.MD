# ArchPrecept 開發導覽

[根目錄協作入口](../AGENTS.md)定義開發邊界、授權、驗證與暫存資料的共同規則。

| 工作 | 來源 |
|---|---|
| 產品範圍、能力、相依與驗收 | [產品決策](../docs/product/README.md#已確認的產品決策)、[PRD](product/prd.md) |
| Rust 與跨語言規則 | [試用指南](../docs/rust/getting-started.md)、[開發與套件規劃](product/rust-analysis.md)、[32 條技術盤點](product/rust-diagnostics.md)、[實作對照與驗收](../tests/conformance/README.md) |
| DDD／CA／Hex Arch 規則或相容性 | [Framework 採用](standards/framework-adoption.md)、[診斷目錄](../docs/diagnostics/README.md) |
| Event Sourcing 的 replay、pending events、版本與提交 | [Event Sourcing 契約](../docs/product/event-sourcing-contract.md) |
| Messaging 契約、Application port 與 host／adapter 責任 | [Messaging 契約](../docs/product/messaging-contract.md) |
| 文件正式來源、Rule 與 Diagnostic 追溯 | [文件治理與規則追溯](governance/document-governance-and-traceability.md) |
| 版本、相容性、交付 | [版本政策](../docs/releases/version-policy.md)、[CI/CD 規則](releases/cicd-plan.md) |
| 既有工作、驗收與實作範圍 | [ArchPrecept Issues](https://github.com/YuChia-Wei/ArchPrecept/issues) |

領域設計以共同語言、Bounded Context、Aggregate 不變條件及行為例子表達。CA／Hex Arch 工作交代責任、相依方向、port／adapter 和技術取捨。任務需要兩者時，核對技術邊界如何維持領域規則。

## 驗證入口

| 變更類型 | 驗證 |
|---|---|
| 文件／規範 | 核對內容、適用性、來源、連結與差異 |
| 受影響的 .NET 專案 | 核對 [global.json](../global.json) 與已安裝 SDK，選擇對應建置與測試 |
| 套件結構或相依 | [Build-Packages.ps1](../eng/dotnet/Build-Packages.ps1) |
| SDK、安裝與公開 API 相容性 | [Test-PackageConsumer.ps1](../eng/dotnet/Test-PackageConsumer.ps1) 的對應 consumer 情境 |
| 合併與發布 | [CI/CD 規則](releases/cicd-plan.md)的適用檢查及[首個正式版條件](releases/cicd-plan.md#首個正式版條件) |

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
