# 評估範圍報告

在建置後執行 Analyzer 套件內的 `tools/Get-ArchPreceptReport.ps1`，可核對每個預期納管目標的組件摘要，列出各範圍與狀態的筆數、未評估原因、設定錯誤及規則違規。需要 PowerShell 7 與同一套件的 `rules/catalog.xml`。報告在本機執行。

1. 讓每個專案及目標框架各自輸出本次編譯的 Roslyn SARIF。支援 1.0.0 與 2.1.0（`ErrorLog` 的 `version=1` 或 `version=2.1`）。使用當次建置專屬路徑，避免讀到舊檔。需要保留無來源位置的組件摘要時，請參考 [APDDD0002 設定](../diagnostics/APDDD0002.md#設定與-suppression)。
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

## 先核對編譯目標

**0.2.0** 輸出 JSON `schemaVersion=1`。`targetCount` 計算編譯目標，`violationCount` 只加總輸入中可見的 Catalog 規則違規。每個 `targets` 項目保留狀態與來源檔，並分列 `scopes`、`unevaluated`、`configurationErrors` 和 `violations`。

從 **0.3.0** 起，報告輸出 `schemaVersion=2`，保留上述欄位。讀取 JSON 的程式應先辨識版本。終端與 JSON 都會列出各目標的設定載入狀態、角色辨識結果、分層、Profile、角色筆數與逐筆範圍明細。Profile 欄位只列出有效 Profile。未列 `ddd` 時，官方 Entity 仍有對應的預設檢查。這裡的載入證據來自符合預期組件的 [APDDD0002](../diagnostics/APDDD0002.md) 摘要。

| 目標 `status` | `configuration` | `roleRecognition` | 可確認的範圍 |
|---|---|---|---|
| `configured` | `loaded` | `recognized` | 設定已載入。`roles` 保留來源型別角色計數，可能包含命名慣例。 |
| `no-recognized-roles` | `loaded` | `none` | 本組件沒有辨識出的來源角色。若預期有角色，檢查映射與 `Expected`。 |
| `not-evaluated` | `invalid` | `unknown` | Analyzer 收到無效設定。檢查 `configurationErrors` 中的 APDDD0001。 |
| `missing-file`、`missing-summary`、`invalid-input` | `unknown` | `unknown` | 無法從組件摘要確認載入和角色狀態。 |

例如一個目標回報七個 APDDD1029 warning，另一個目標缺檔，總數會是七，缺檔目標另標為 `missing-file`。修正七處後，若該檔仍缺少，總數歸零且缺口仍在。檔案可讀卻沒有組件摘要時顯示 `missing-summary`。損壞、格式不支援或組件身分不符時顯示 `invalid-input` 並附原因。報告的違規總數只涵蓋成功讀取的有效紀錄。

## 再看型別、規則與成員

`scopes` 依原始狀態計數。`details` 保留型別與成員紀錄的 `type`、`role`、`diagnosticId`、`ruleId`、`roleEvidence`、`confidence`、`status` 與 `reason`。每筆的 `execution` 依同一次編譯可見的證據判讀。

| `execution` | 意義 |
|---|---|
| `observed` | 該成員有 `evaluated` 紀錄，或該適用型別至少有一筆同型別、同診斷 ID 的方法檢查或具名違規。仍須查看其他成員缺口與違規。 |
| `unknown` | 只有 `applicable` 等適用資訊，缺少能精確對應的執行證據。 |
| `no-targets` | 此宣告明確回報 `not-applicable`。只對該列範圍有效。 |
| `disabled` | 未由官方契約或 Profile 選入，或已透過規則或編譯器設定停用。 |
| `not-evaluated` | 缺少角色、無法解析或有其他局部缺口。詳見 `reason` 與 `unevaluated`。 |

型別明細以 `Expected` 為範圍。沒有列出的型別或規則，執行情形未知。工具只在同一輸入內精確比對診斷 ID 與型別字串。若泛型或巢狀型別的顯示名稱不同於 metadata 名稱，違規仍單列，無法配對的適用紀錄維持 `unknown`。被抑制的紀錄不計入，個別違規被抑制後仍可能有獨立的方法檢查紀錄。

## 用方法參數核對執行證據

在 `Shop` 組件將 `Shop.Offer` 映射為 Aggregate，讓編譯器透過 `AdditionalFiles` 讀取下列 `archprecept.project.xml`。另在 `.globalconfig` 將 APDDD0002 設為 warning，為了觀察失敗建置，將 APDDD1031 設為 error。APDDD1031 的預設嚴重性為 Info。

```xml
<ArchPrecept version="1" profiles="ddd" namingConventions="false" layer="domain">
  <Role name="aggregate" metadataName="Shop.Offer" assembly="Shop" />
  <Expected type="Shop.Offer" role="aggregate" />
</ArchPrecept>
```

```csharp
namespace Shop;
public sealed class Offer
{
    public void Observe(System.DateTimeOffset observation) { }
}
```

每次只改表中指定的條件，完整重建並分開保存 SARIF。用 0.3.1 工具檢查 `Shop.Offer` 的 APDDD1031 明細。

| 條件 | 型別或成員證據 | 可見 APDDD1031 |
|---|---|---|
| 上例 | 型別 `applicable`，方法 `evaluated`，執行 `observed` | 無 |
| 參數改為 `System.TimeProvider` | 同樣有方法執行紀錄 | 一筆 error，建置失敗 |
| 方法改為 `Observe()` | 型別 `not-applicable`，執行 `no-targets` | 無 |
| 移除 Role 並保留 Expected | 組件 `no-recognized-roles`，該型別 `not-evaluated`，無規則 ID | 無 |
| 讀取 0.2.0 的原始正例 | 型別 `applicable`，執行 `unknown` | 無 |

目前只有 [APDDD1031](../diagnostics/APDDD1031.md) 對明列的型別提供這種方法檢查紀錄。其他規則即使適用，也可能只有違規時才有可見的執行證據。

## CI 的阻擋條件

報告中的 `observed` 只說明該次編譯留下了檢查證據。想知道規則能否攔截預期違規，或業務測試能否發現條件式改錯，可依[整合練習](aicf-stryker.md)分別建立反例。

CI 應保存建置本身的結果。此入口正常產出報告時退出碼為 0，包括有違規或有目標缺檔的情況。清單本身無法讀取或無效時執行失敗。需要阻擋時，採用端可先檢查各目標狀態，再依自己選定的違規嚴重性決定。另需核對 CS8032、CS9057、AD0001 等載入或執行錯誤。零筆可見違規無法證明全數合規。
