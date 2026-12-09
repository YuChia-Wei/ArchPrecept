# 評估範圍報告（0.2.0 開發版）

在建置後執行 Analyzer 套件內的 `tools/Get-ArchPreceptReport.ps1`，可核對每個預期納管目標的組件摘要，列出各範圍與狀態的筆數、未評估原因、設定錯誤及規則違規。需要 PowerShell 7 與同一套件的 `rules/catalog.xml`。報告在本機執行。

1. 讓每個專案及目標框架各自輸出本次編譯的 Roslyn SARIF。支援 1.0.0 與 2.1.0（`ErrorLog` 的 `version=1` 或 `version=2.1`）。使用當次建置專屬路徑，避免讀到舊檔。需要保留無來源位置的組件摘要時，請參考 [APDDD0002 設定](diagnostics/APDDD0002.md#設定與-suppression)。
2. 建立 JSON 清單，例如以下的 `targets.json`。每個項目的專案與目標組合須唯一；SARIF 路徑相對於清單所在目錄，每次編譯各用一個檔案。

```json
[
  {"project":"Orders/Orders.csproj","target":"net10.0","assembly":"Orders","sarif":"logs/orders-net10.sarif"},
  {"project":"Orders/Orders.csproj","target":"net8.0","assembly":"Orders","sarif":"logs/orders-net8.sarif"}
]
```

3. 在已解開或還原的 Analyzer 套件目錄執行。將清單路徑改為實際位置。

```powershell
pwsh -File ./tools/Get-ArchPreceptReport.ps1 /path/to/targets.json
pwsh -File ./tools/Get-ArchPreceptReport.ps1 /path/to/targets.json -Format Json > scope-report.json
```

JSON 的 `schemaVersion` 為 1。`targetCount` 計算編譯目標，`violationCount` 只加總輸入中可見的 Catalog 規則違規。每個 `targets` 項目保留狀態與來源檔，並分列 `scopes`、`unevaluated`、`configurationErrors` 和 `violations`。可讓 AI 根據專案、規則及行號解讀個別結果。範圍資訊的完整語意見 [APDDD0002](diagnostics/APDDD0002.md)。

例如一個目標回報七個 APDDD1029 warning，另一個目標缺檔，總數會是七，缺檔目標另標為 `missing-file`。修正七處後，若該檔仍缺少，總數歸零且缺口仍在。檔案可讀卻沒有組件摘要時顯示 `missing-summary`。損壞、格式不支援或組件身分不符時顯示 `invalid-input` 並附原因。報告的違規總數只涵蓋成功讀取的有效紀錄。

CI 應保存建置本身的結果。此入口正常產出報告時退出碼為 0，包括有違規或有目標缺檔的情況；清單本身無法讀取或無效時執行失敗。需要阻擋時，採用端可先檢查各目標狀態，再依自己選定的違規嚴重性決定。組件 `configured` 仍可能伴隨未評估成員，應一併讀取 `unevaluated`。
