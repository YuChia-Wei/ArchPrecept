# 跨語言規則驗收

在專案根目錄用 PowerShell 7 查詢[共用規則目錄](../../rules/catalog.xml)。例如，想知道 APDDD1030 在兩種語言分別由什麼工具判斷，可以先查看這一列。

```powershell
$coverage = ./tests/conformance/Get-RuleCoverage.ps1
$coverage | Where-Object diagnostic -eq APDDD1030 | Format-List
$coverage | Format-Table diagnostic, severity, dotnet, rust, rustMechanism
$coverage | Group-Object dotnet, rust
```

[Get-RuleCoverage.ps1](Get-RuleCoverage.ps1) 依 [catalog.xsd](../../rules/catalog.xsd) 與 [bindings.xsd](../../rules/bindings.xsd) 驗證目錄和映射，檢查診斷編號及對應的實作、測試檔案是否存在，再比對 [Rust 設定結構](../../rules/rust/configuration.schema.json)中可選的規則和規則組。用 `$coverage | ConvertTo-Json` 可以取得 JSON。

這支指令只查對應關係，沒有編譯採用端的程式碼，也沒有執行正反例。以下欄位說明工具有能力檢查到什麼程度。

| 值 | 如何判讀 |
|---|---|
| `machine-enforced` | 由該語言的工具執行明定的規則。仍受角色、設定和該實作的判定邊界限制。 |
| `partial` | 只實作部分條件，例如能辨識時鐘欄位及明確的建構參數，仍會漏掉任意容器。 |
| `not-implemented` | 該語言沒有對應的實作映射。 |

.NET 有 32 條 `machine-enforced`。Rust 0.1.0 候選版有 28 條 `partial`，另外 [4 條尚未實作](../../docs/rust/diagnostics.md#尚未涵蓋的行為)。例如 APDDD1030 的編號與預設嚴重性相同，兩種語言辨識建構操作的方式仍有差異。[APDDD0001](../../docs/diagnostics/APDDD0001.md) 和 [APDDD0002](../../docs/diagnostics/APDDD0002.md) 是 .NET 專用的工具診斷，表中不會列出。

## 比對可觀察行為

先核對規則編號、角色與預設嚴重性。再找出兩種語言能表達的同一種違規，分別驗證位置與不應命中的情況。下表提供五組起點，其餘案例見[診斷手冊](../../docs/diagnostics/README.md)。[.NET 映射](../../rules/dotnet/bindings.xml)和 [Rust 映射](../../rules/rust/bindings.xml) 會列出各條規則的實作與測試檔案。

| 規則 | 應命中 | 應排除或另行判斷 |
|---|---|---|
| APDDD1003 | 實體持有明列的持久化型別 | 其他模組的同名型別或組裝程式 |
| APDDD1008 | Mapper 依賴明列的儲存庫 | 同模組中未選為 Mapper 的型別 |
| APDDD1029 | 實體直接取得現在時間 | 由呼叫端傳入時間值。Rust 單獨取得函式參考也不命中 |
| APDDD1030 | 實體欄位或建構操作接受時鐘 | 其他型別的欄位、函式指標和 `PhantomData`。Rust 的 `Result` 只以成功型別判斷是否建立實體 |
| APDDD1031 | 實例方法接受時鐘 | 接受時間值。Rust 關聯函式沒有接收者時不在檢查範圍 |

- .NET 使用 [Build-Packages.ps1](../../eng/dotnet/Build-Packages.ps1) 驗證 Roslyn 描述和正反例，封裝後用 [Test-PackageConsumer.ps1](../../eng/dotnet/Test-PackageConsumer.ps1) 驗證實際採用行為。
- Rust 使用 [Test-Workspace.ps1](../../eng/rust/Test-Workspace.ps1) 執行 Clippy、測試、建置、設定範例與對照查詢。可用[試用指南](../../docs/rust/getting-started.md)重跑 CLI。[本機封裝](../../eng/rust/Build-Packages.ps1)完成後會對解開的成品執行[採用驗收](../../eng/rust/Test-PackageConsumer.ps1)，包含只用分析器、只用契約與兩者合用。
- 當次是否執行，要從 [.NET 評估範圍報告](../../docs/dotnet/scope-report.md)及 [Rust 的檢查與略過紀錄](../../docs/rust/getting-started.md#判讀報告)核對。分開記錄角色未辨識、排除測試、停用或抑制、未評估，以及已執行但沒有命中的情況。Rust 的 `archprecept::forbidden_dependency` 另查模組相依方向，不計入共用規則。
