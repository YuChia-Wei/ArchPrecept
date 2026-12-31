# 評估範圍報告

建置沒有回報違規，怎麼知道每個專案都有執行檢查？可以先列出預期會編譯的組件，再用 `ArchPrecept.Analyzers.Core` 套件裡的 `tools/Get-ArchPreceptReport.ps1` 對照這次的編譯結果。這支 PowerShell 7 腳本在本機執行，能指出哪個目標缺檔、沒有摘要，或有規則未能評估。

請保留腳本和同版套件的 `rules/` 目錄。已發布的 .NET 0.3.1 使用 `rules/catalog.xml`。目前原始碼中的腳本還需要 `rules/dotnet/bindings.xml`。報告的 JSON 版本和規則目錄版本互相獨立。Rust 命令列的報告請看 [Rust 診斷指南](https://github.com/YuChia-Wei/ArchPrecept/blob/main/docs/rust/diagnostics.md)。

1. 透過 `AdditionalFiles` 傳入 `archprecept.repository.xml` 或 `archprecept.project.xml`。兩者都沒有時，分析器仍可能回報規則違規，但不會產生 [APDDD0002 組件摘要](../diagnostics/APDDD0002.md#適用範圍與觸發條件)。
2. 讓每個專案的每個目標框架各自輸出本次編譯的靜態分析結果檔（SARIF），使用新路徑避免誤讀舊檔。腳本接受 Roslyn 的 SARIF 1.0.0 和 2.1.0（`ErrorLog` 的 `version=1` 或 `version=2.1`），每份檔案只能包含一次編譯和一個 `results` 陣列。
3. 建立 `targets.json`，像下例列出 `Orders` 專案的兩個目標框架。`project` 和 `target` 的組合不可重複，`assembly` 填實際的組件簡單名稱，`sarif` 相對於清單所在目錄。兩筆資料不能指向同一份報告。

```json
[
  {"project":"Orders/Orders.csproj","target":"net10.0","assembly":"Orders","sarif":"logs/orders-net10.sarif"},
  {"project":"Orders/Orders.csproj","target":"net8.0","assembly":"Orders","sarif":"logs/orders-net8.sarif"}
]
```

4. 在還原或解開的分析器套件目錄執行下面任一命令。請把清單路徑換成實際位置。第一個命令顯示文字，第二個輸出 JSON。

```powershell
pwsh -File ./tools/Get-ArchPreceptReport.ps1 /path/to/targets.json
pwsh -File ./tools/Get-ArchPreceptReport.ps1 /path/to/targets.json -Format Json > scope-report.json
```

## 先核對編譯目標

先檢查 `targetCount` 是否符合預期。工具只會檢查你列在清單裡的目標。`violationCount` 是能從這些輸入讀到的產品規則違規筆數，設定錯誤另列於 `configurationErrors`。`targets` 也會保留來源檔、`scopes`、`unevaluated` 和 `violations`。

0.2.0 輸出的 JSON 是 `schemaVersion=1`。從 0.3.0 起使用 `schemaVersion=2`，另外列出分層、規則組（Profile）、各角色的型別數和逐筆評估紀錄。自動讀取前請先辨識版本。`profiles` 只列出選用的規則組，即使沒有 `ddd`，實作官方實體契約的型別仍有預設檢查。

| 目標 `status` | `configuration` | `roleRecognition` | 可確認的範圍 |
|---|---|---|---|
| `configured` | `loaded` | `recognized` | 設定已載入。`roles` 保留來源型別角色計數，可能包含命名慣例。 |
| `no-recognized-roles` | `loaded` | `none` | 本組件沒有辨識出的來源角色。若預期有角色，檢查映射與 `Expected`。 |
| `not-evaluated` | `invalid` | `unknown` | Analyzer 收到無效設定。檢查 `configurationErrors` 中的 APDDD0001。 |
| `missing-file`、`missing-summary`、`invalid-input` | `unknown` | `unknown` | 無法從組件摘要確認載入和角色狀態。 |

例如，`net10.0` 有七筆 `APDDD1029` 警告，`net8.0` 缺檔。修正七處後，`violationCount` 會歸零，`net8.0` 仍是 `missing-file`。若檔案可讀卻沒有組件摘要，會看到 `missing-summary`。這時其他可讀的違規仍會列出。檔案損毀、格式不支援、組件名稱不符或摘要重複，則會標為 `invalid-input`，請看 `reason`。

## 再看型別、規則與成員

`scopes` 依範圍和原始狀態計數。`details` 逐筆列出型別與成員，包含 `type`、`role`、`diagnosticId`、`ruleId`、`roleEvidence`、`confidence`、`status` 和 `reason`。其中 `execution` 說明這次編譯留下了哪些執行紀錄。

| `execution` | 意義 |
|---|---|
| `observed` | 這個成員有 `evaluated` 紀錄，或適用的型別至少有一筆同型別、同診斷編號的成員檢查或具名違規。其他成員仍要分別確認。 |
| `unknown` | 只有 `applicable` 等適用資訊，缺少能精確對應的執行證據。 |
| `no-targets` | 此宣告明確回報 `not-applicable`。只對該列範圍有效。 |
| `disabled` | 官方契約或規則組沒有選入這條規則，或已透過個別規則或編譯器設定停用。 |
| `not-evaluated` | 缺少角色、無法解析或有其他局部缺口。詳見 `reason` 與 `unevaluated`。 |

型別明細以 `Expected` 指定的範圍為準。腳本只在同一份輸入裡比對完全相同的型別字串和診斷編號。泛型或巢狀型別的顯示名稱若和中繼資料名稱不同，仍可看到違規，但配對不到的適用紀錄會保持 `unknown`。沒有列出的型別或規則，也無法由此判斷是否執行過。

腳本會略過已抑制的診斷。如果只抑制個別違規，仍可能看到獨立的成員檢查紀錄。

## 用方法參數核對執行證據

在名為 `Shop` 的 .NET 類別庫安裝 0.3.1 分析器，依[自訂契約設定](getting-started.md#2-明確選規則與角色)用 `AdditionalFiles` 載入下列 `archprecept.project.xml`。這裡將 `Shop.Offer` 指定為聚合根，並要求記錄這個型別的評估結果。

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

在專案目錄建立 `.globalconfig`。`APDDD0002` 和 `APDDD1031` 預設都是資訊等級。為了在建置時看見摘要，並觀察違規如何阻擋建置，這裡分別提高為警告和錯誤。

```ini
is_global = true
dotnet_diagnostic.APDDD0002.severity = warning
dotnet_diagnostic.APDDD1031.severity = error
```

還原後執行 `dotnet build Shop.csproj --no-restore -t:Rebuild -p:ErrorLog=offer.sarif`，將檔案列入清單。例如，使用 `net8.0` 且清單和專案檔在同一層時，可以這樣寫。

```json
[
  {"project":"Shop.csproj","target":"net8.0","assembly":"Shop","sarif":"offer.sarif"}
]
```

每次先還原成原例，再只改表中的一個條件。請用新的檔名保存每次重建的結果，同步修改清單的 `sarif` 欄位。即使編譯因規則違規而失敗，也可以讀取這次產生的報告。

| 條件 | 型別或成員證據 | 可見 APDDD1031 |
|---|---|---|
| 上例 | 型別 `applicable`，方法 `evaluated`，執行 `observed` | 無 |
| 參數改為 `System.TimeProvider` | 同樣有方法執行紀錄 | 一筆 error，建置失敗 |
| 方法改為 `Observe()` | 型別 `not-applicable`，執行 `no-targets` | 無 |
| 移除 `Role` 並保留 `Expected` | 組件 `no-recognized-roles`，該型別 `not-evaluated`，沒有規則編號 | 無 |
| 改讀 0.2.0 原始正例留下的報告 | 型別 `applicable`，執行 `unknown`，當時尚無方法檢查紀錄 | 無 |

目前只有 [APDDD1031](../diagnostics/APDDD1031.md) 對明列的型別提供這種方法檢查紀錄。其他規則即使適用，也可能只有違規時才有可見的執行證據。

## CI 的阻擋條件

`observed` 只表示這次編譯留下了執行證據。要確認規則能攔下預期違規，或業務測試能抓到比較運算子的錯誤，可以依[優惠到期練習](aicf-stryker.md)分別驗證。

**報告腳本成功執行時會回傳 0，即使有違規或目標缺檔也一樣。** 清單本身無法讀取、欄位缺漏或項目重複時，腳本會失敗。持續整合（CI）流程可以分三步判斷是否放行。

1. 保留建置本身的退出碼，核對 `CS8032`、`CS9057`、`AD0001` 等載入或執行錯誤。
2. 比對預期的編譯目標、組件狀態、設定錯誤與未評估的原因。
3. 依團隊選定的規則和嚴重性判斷可見的違規。若有目標尚未確認，即使違規數是零，仍有範圍需要釐清。
