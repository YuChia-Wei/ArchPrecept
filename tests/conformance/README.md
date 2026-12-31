# 跨語言規則驗收

在 repository 根目錄用 PowerShell 7 執行下列命令，就能取得[共用目錄](../../rules/catalog.xml)和各語言實作的對照。

```powershell
$coverage = ./tests/conformance/Get-RuleCoverage.ps1
$coverage | Format-Table diagnostic, severity, dotnet, rust, rustMechanism
$coverage | Group-Object dotnet, rust
```

[查詢程式](Get-RuleCoverage.ps1)依 XSD 驗證目錄與兩份映射，核對 Diagnostic ID、實作與測試連結，並比對 Rust schema 中能選取的編號與 Profile。可以用 `$coverage | ConvertTo-Json` 取得機器可讀結果。

| 值 | 如何判讀 |
|---|---|
| `machine-enforced` | 由該語言的工具執行明定的規則。仍受角色、設定和該實作的判定邊界限制。 |
| `partial` | 只實作部分條件，例如能辨識時鐘欄位及明確的建構參數，仍會漏掉任意容器。 |
| `not-implemented` | 該語言沒有對應的實作映射。 |

Rust 0.1.0 候選版有 28 條部分檢查，4 條依賴 .NET 特定機制。詳見 [Rust 判定範圍](../../docs/rust/diagnostics.md)。共用編號和預設嚴重性不能證明兩個實作有相同的召回率。

## 比對可觀察行為

以同一個 Rule ID、角色、預設嚴重性與違規意圖配對。先用各語言可表達的正反例驗證命中位置，再獨立判讀該語言的限制。下表列出初版可配對的案例。各語言的實作與測試路徑見 [.NET](../../rules/dotnet/bindings.xml)和 [Rust](../../rules/rust/bindings.xml) 映射。

| 規則 | 應命中 | 應排除或另行判斷 |
|---|---|---|
| APDDD1003 | 實體持有明列的持久化型別 | 其他模組的同名型別或組裝程式 |
| APDDD1008 | Mapper 依賴明列的儲存庫 | 同模組中未選為 Mapper 的型別 |
| APDDD1029 | 實體直接取得現在時間 | 由呼叫端傳入時間值。Rust 單獨取得函式參考也不命中 |
| APDDD1030 | 實體欄位或建構操作接受時鐘 | 其他型別的欄位、函式指標和 `PhantomData`。Rust 的 `Result` 只以成功型別判斷是否建立實體 |
| APDDD1031 | 實例方法接受時鐘 | 接受時間值。Rust 關聯函式沒有接收者時不在檢查範圍 |

- .NET 使用 [Build-Packages.ps1](../../eng/dotnet/Build-Packages.ps1) 驗證 Roslyn 描述和正反例，封裝後用 [Test-PackageConsumer.ps1](../../eng/dotnet/Test-PackageConsumer.ps1) 驗證實際採用行為。
- Rust 使用 [Test-Workspace.ps1](../../eng/rust/Test-Workspace.ps1) 執行 Clippy、測試、建置、設定範例與對照查詢。可用[試用指南](../../docs/rust/getting-started.md)重跑 CLI。[本機封裝](../../eng/rust/Build-Packages.ps1)完成後會對解開的成品執行[採用驗收](../../eng/rust/Test-PackageConsumer.ps1)，包含只用分析器、只用契約與兩者合用。
- 對照表描述已實作的範圍。當次評估要查各自的報告，確認角色、測試排除、停用或抑制情況。缺少角色、未執行和掃描後沒有命中要分開記錄。模組方向沒有共用 Rule ID，另列結果。
