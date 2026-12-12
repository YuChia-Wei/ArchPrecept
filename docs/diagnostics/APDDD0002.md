---
title: "APDDD0002：宣告範圍與未評估狀態"
diagnostic_id: APDDD0002
document_version: 0.6
status: draft
lang: zh-TW
canonical_path: docs/diagnostics/APDDD0002.md
---

# APDDD0002：宣告範圍與未評估狀態

## 目的與預設嚴重性

提供可讀與機器可讀的評估範圍。預設 Info；不是規則通過證明，也不預設阻擋 build。

## 設計理由與取捨

ArchPrecept 透過[覆蓋資訊](../product/rule-design-rationale.md#evidence)說明 Analyzer 能評估哪些型別與規則。組件摘要讓 CI 得知哪些編譯已交給 Analyzer 檢查設定，包含沒有架構角色的外圍組件。`Expected` 提供逐型別的明確範圍，已啟用的 Value Object 規則也會回報無法判定的個別成員。

代價是需保存並合併範圍、違規與載入狀態；Info 也可能需要輸出策略才能留存。applicable 只說明適用條件，不證明規則執行、執行期行為或完整合規；局部 not-evaluated 不能被同一型別的一般 applicable 抵銷。

## 適用範圍與觸發條件

編譯收到 `archprecept.repository.xml` 或 `archprecept.project.xml` 時，回報一筆 `scopeKind=assembly`。組件診斷沒有來源位置，無須宣告 `Expected`。未傳入這兩種檔案時維持預設行為，不產生組件摘要。

| 組件 `status` | 意義 |
| --- | --- |
| `configured` | 設定有效，型別角色摘要至少有一個命中。 |
| `no-recognized-roles` | 設定有效，來源型別未命中角色。 |
| `not-evaluated` | 設定無效。`reason` 指向 APDDD0001 的詳細錯誤，有效 Profile、分層和角色欄位留空。 |

組件 properties 包含 `scopeKind`、`assembly`、`layer`、`profiles`、`roles`、`status` 與 `reason`。`assembly` 是組件簡單名稱，未宣告 `layer` 時值為空字串。`profiles` 是以逗號分隔並依名稱排序的有效 Profile。`roles` 依角色名稱排序，格式例如 `mapper:2,use-case:1`，無命中時為空字串。摘要只計入本次組件的來源型別，排除產生碼、編譯器隱含型別與參考組件。巢狀型別各自計入，同一個 partial 型別對每個命中的角色計一次。型別可以同時有多個角色，角色計數也包含弱命名證據，並獨立於規則的 Profile、override 與 severity。

`scopeKind=type` 為下列 `Expected` 的逐型別／規則回報。`scopeKind=member` 保留 Value Object 的成員缺口，0.3.0 另記錄 APDDD1031 的方法檢查。兩種回報保留 `type`、`role`、`ruleId`、`diagnosticId`、`status`、`reason`、`roleEvidence` 和 `confidence`。

`Expected` 指定的型別無法唯一解析、角色未辨識或設定無效時，Analyzer 對該宣告回報 `not-evaluated` 及原因，Rule ID 留空。型別與角色可辨識、但沒有規則適用於該角色時，則回報 `not-applicable`。

有對應規則時，Analyzer 逐條回報狀態。0.3.0 的判定包含受檢型別的官方契約預設檢查。`Expected` 只要求回報，省略它仍會檢查違規。規則停用時回報 `disabled`。宣告型規則若依檔案設定嚴重性，會在所有手寫 partial 宣告都停用時回報 `disabled`。針對型別宣告的規則在宣告來自產生碼或只有 metadata 時回報 `not-evaluated`。宣告形狀不適用時回報 `not-applicable`，符合適用條件時回報 `applicable`。自 0.2.0 起，APDDD1027／APDDD1028 檢查手寫呼叫端，因此參考組件中的 Entity 也可成為寫入或建立的目標。此處的 `applicable` 只表示該目標可受檢查。

已啟用的 Value Object 檢查遇到 `object`、`dynamic`、未知 metadata wrapper、無約束泛型、循環或深度上限時，會對無法判定的成員回報 `not-evaluated`。

在已辨識的測試專案中，若 `Expected` 指定了可辨識的 Entity 且 APDDD1028 已啟用，該項回報 `not-applicable`。測試可以用初始設定式建立該 Entity。APDDD1027 仍依原設定檢查對既有 Entity 的外部寫入。[測試專案辨識](APDDD1028.md)

共同設定、權威與角色優先序見 [Analyzer 採用政策](../product/analyzer-policy.md)。

### APDDD1031 方法檢查

明列 `Expected` 的 Entity 或 Aggregate 必須有精確角色證據。啟用 [APDDD1031](APDDD1031.md) 且宣告可分析時，請分開看型別與方法。

* 型別沒有宣告任何帶參數的一般方法或明確介面實作時，型別回報 `not-applicable`。只有建構式參數或無參數方法也屬這一類。
* 有候選參數時，型別回報 `applicable`。Analyzer 完成該方法的參數檢查才另發一筆 `scopeKind=member`、`status=evaluated`、`diagnosticId=APDDD1031`，`reason` 含方法簽章。直接參數型別無法解析時，該方法回報 `not-evaluated`。若另有違規，仍由 APDDD1031 依其有效嚴重性回報。
* 停用規則、未列入 `Expected`、略過的產生碼或被抑制的範圍紀錄都可能缺少方法證據。某個方法有紀錄，其他方法仍須分開判讀。0.2.0 沒有這項方法紀錄。參閱[報告對照範例](../scope-report.md#用方法參數核對執行證據)。

## 違規範例

```xml
<ArchPrecept version="1" profiles="core" namingConventions="false">
  <Expected type="My.Application.MissingOperation" role="use-case" />
</ArchPrecept>
```

型別不存在會是 not-evaluated，不是成功。

## 合規範例

```xml
<ArchPrecept version="1" profiles="framework" namingConventions="true">
  <Expected type="My.Application.SaveUseCase" role="use-case" />
</ArchPrecept>
```

存在且可辨識的來源型別可回報 applicable，但仍須合併所有違規與編譯結果判讀。

只有連線設定等一般型別的外圍專案可加入下列 `archprecept.project.xml`。此專案會回報 `layer=persistence`、`profiles=core`，若無已辨識角色則為 `no-recognized-roles`。

```xml
<ArchPrecept version="1" profiles="core" layer="persistence" />
```

## 修正指引

依 reason 補齊 mapping、修正型別 metadata 名稱，或確認停用／排除是刻意政策。一般 helper 不需要全部列為 Expected。

## 已知限制與例外

組件摘要的證據限於該次編譯的 Analyzer 設定狀態與角色辨識。跨組件的依賴方向、執行期行為與完整架構合規各需自己的證據。`applicable` 只代表角色、設定及宣告形狀符合規則適用條件。VO 的局部未知結果優先於同一型別的一般 applicable 訊息，須合併同一 rule/type 的全部結果。

## 設定與 Suppression

命令列建置可能省略 Info。需要將組件與型別的範圍資訊存入 SARIF 時，在所有受檢專案適用的 `.globalconfig` 將 APDDD0002 提升為 Warning，讓沒有來源位置的組件記錄也適用同一設定。

```ini
is_global = true
dotnet_diagnostic.APDDD0002.severity = warning
```

用 `dotnet build -p:ErrorLog=diagnostics.sarif` 保存 properties。多專案建置須為每個專案配置獨立的 ErrorLog 輸出路徑，再彙整各專案的紀錄。停用 APDDD0002 會失去覆蓋訊息。

### 判讀多專案的 SARIF

先以受管專案清單核對本次編譯的組件摘要。即使某個專案漏掛 Analyzer，編譯器仍可能為它產生 SARIF；入門指南提供了[逐專案核對組件摘要的範例](../getting-started.md#讓-ci-指出漏掛-analyzer-的專案)。

核對後，可用以下 PowerShell 讀取本次編譯的檔案。將第一行換成實際路徑，每個專案及目標框架保留各自的檔案。

```powershell
$reports = @('Orders/diagnostics.sarif', 'Products/diagnostics.sarif')
$rows = foreach ($report in $reports) {
    $sarif = Get-Content -LiteralPath $report -Raw -ErrorAction Stop | ConvertFrom-Json -ErrorAction Stop
    foreach ($run in $sarif.runs) {
        foreach ($result in $run.results) {
            if ($result.ruleId -ne 'APDDD0002') { continue }
            $scope = $result.properties.customProperties
            [pscustomobject]@{
                Report = $report
                Scope = $scope.scopeKind
                Status = $scope.status
                Type = $scope.type
                Rule = $scope.ruleId
                Reason = $scope.reason
            }
        }
    }
}
$rows | Group-Object Report, Scope, Status | Select-Object Count, Name
$rows | Where-Object Status -eq 'not-evaluated' | Format-List
```

第一份輸出將組件摘要、型別及成員紀錄分開計數；第二份保留每筆未評估的來源與原因。例如同一 Value Object 在某條規則有一筆型別 `applicable` 和一筆成員 `not-evaluated`，該成員仍需依 `reason` 個別判讀。回報驗收結果時，分列受管專案數、未評估項目與實際違規，並註明採用的 Profile、severity 和 suppression 範圍。

## 對應實作與測試

- 實作：ConfigurationCoverageAnalyzer.cs、ValueObjectAnalyzer.cs、EntityPurityAnalyzer.cs（src/Analyzers/ArchPrecept.Analyzers.Core）。
- 語意測試：ConfigurationCoverageAnalyzerTests、ValueObjectAnalyzerTests、EntityPurityAnalyzerTests。隨包報告由 ScopeReport.Tests.ps1 驗證。
- 實際套件：SDK 8／10 的 [consumer 入口](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.0/eng/Test-PackageConsumer.ps1)。
- Descriptor／文件連結由 DiagnosticDocumentationCoverageTests 核對；產品規則另由 [唯一 Catalog](../../rules/catalog.xml) 連接來源、實作與測試。
