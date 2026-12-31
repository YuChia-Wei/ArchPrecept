# 跨語言規則驗收

在 repository 根目錄用 PowerShell 7 執行下列命令，就能取得[共用目錄](../../rules/catalog.xml)和各語言實作的對照。

```powershell
$coverage = ./tests/conformance/Get-RuleCoverage.ps1
$coverage | Format-Table diagnostic, severity, dotnet, rust, rustMechanism
$coverage | Group-Object dotnet, rust
```

[查詢程式](Get-RuleCoverage.ps1)依 XSD 驗證目錄與兩份映射，核對 Diagnostic ID、實作與測試連結，並比對 Rust schema 中能選取的編號。可以用 `$coverage | ConvertTo-Json` 取得機器可讀結果。

| 值 | 如何判讀 |
|---|---|
| `machine-enforced` | 由該語言的工具執行明定的規則。仍受角色、設定和該實作的判定邊界限制。 |
| `partial` | 只實作部分條件，例如只辨識實體欄位持有時鐘。 |
| `not-implemented` | 該語言沒有對應的實作映射。 |

## 比對可觀察行為

以同一個 Rule ID、角色、預設嚴重性與違規意圖配對。先用各語言可表達的正反例驗證命中位置，再獨立判讀該語言的限制。下表列出初版可配對的案例。各語言的實作與測試路徑見 [.NET](../../rules/dotnet/bindings.xml)和 [Rust](../../rules/rust/bindings.xml) 映射。

| 規則 | 應命中 | 應排除或另行判斷 |
|---|---|---|
| APDDD1003 | 實體持有明列的持久化型別 | 其他模組的同名型別或組裝程式 |
| APDDD1008 | Mapper 依賴明列的儲存庫 | 同模組中未選為 Mapper 的型別 |
| APDDD1029 | 實體直接取得現在時間 | 由呼叫端傳入時間值。Rust 單獨取得函式參考也不命中 |
| APDDD1030 | 實體欄位持有時鐘 | 同模組的其他型別持有時鐘。Rust 尚未檢查建構子政策 |
| APDDD1031 | 實例方法接受時鐘 | 接受時間值。Rust 關聯函式沒有接收者時不在檢查範圍 |

- .NET 使用 [Build-Packages.ps1](../../eng/dotnet/Build-Packages.ps1) 驗證 Roslyn 描述和正反例，封裝後用 [Test-PackageConsumer.ps1](../../eng/dotnet/Test-PackageConsumer.ps1) 驗證實際採用行為。
- Rust 使用 [Test-Workspace.ps1](../../eng/rust/Test-Workspace.ps1) 執行 Clippy、測試、建置、設定範例與對照查詢。可用[試用指南](../../docs/rust/getting-started.md)重跑 CLI。
- 對照表描述已實作的範圍。當次評估要查各自的報告，確認角色、測試排除、停用或抑制情況。缺少角色、未執行和掃描後沒有命中要分開記錄。模組方向沒有共用 Rule ID，另列結果。
