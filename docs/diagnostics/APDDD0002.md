---
title: "APDDD0002：宣告範圍與未評估狀態"
diagnostic_id: APDDD0002
document_version: 0.7
status: draft
lang: zh-TW
canonical_path: docs/diagnostics/APDDD0002.md
---

# APDDD0002：宣告範圍與未評估狀態

這是 .NET 編譯器提供的評估資訊。Rust 會在[掃描報告](https://github.com/YuChia-Wei/ArchPrecept/blob/main/docs/rust/getting-started.md#判讀報告)列出 `checks` 和 `skipped`，不會產生 `APDDD0002`。

## 目的與預設嚴重性

建置沒有回報架構違規，怎麼知道原本想檢查的型別有沒有被辨識？先看 `APDDD0002` 的 `scopeKind`，再看 `status` 和 `reason`。

這是預設為資訊（`info`）的診斷，通常不會讓建置失敗。它會分開記錄組件、型別與成員的評估情況。

## 設計理由與取捨

假設 `Order` 有一筆 `applicable`，其中一個成員卻標成 `not-evaluated`。前者表示型別符合規則的適用條件，後者表示分析器無法判定那個成員。兩筆紀錄都要保留。

如果要在持續整合流程判斷檢查結果，還得一起看分析器有沒有載入、實際違規和編譯結果。為什麼要分開記錄，見[評估範圍與執行證據](../product/rule-design-rationale.md#evidence)。

## 適用範圍與觸發條件

**組件（`scopeKind=assembly`）**

編譯器收到 `archprecept.repository.xml` 或 `archprecept.project.xml` 時，分析器會為本次編譯回報一筆沒有來源位置的組件摘要，不需要先宣告 `Expected`。兩個檔案都沒傳入時，則不會有組件摘要。

| `status` | 怎麼判讀 |
| --- | --- |
| `configured` | 設定有效，至少有一個來源型別符合某個角色。 |
| `no-recognized-roles` | 設定有效，但沒有辨識到角色。例如組件只有連線設定。 |
| `not-evaluated` | 設定無效，請先處理 [APDDD0001](APDDD0001.md)。此時 `layer`、`profiles` 與 `roles` 留空。 |

`assembly` 是組件簡單名稱。`layer` 記錄設定的分層，沒指定就留空。`profiles` 列出有效規則組。`roles` 列出各角色的型別數，例如 `mapper:2,use-case:1`。這兩份清單都依名稱排序，以逗號分隔。`reason` 補充判斷原因。

計數只包含本次組件的手寫來源型別，排除工具產生的宣告、編譯器隱含的型別和參考組件。巢狀型別各自計算，同一個 `partial` 型別每個角色只算一次。一個型別可以有好幾個角色，僅靠命名辨識的角色也會列入。關閉規則或調整嚴重性不會扣掉這些角色。

**型別（`scopeKind=type`）**

`Expected` 指定要追蹤的型別與角色。它不會替型別指派角色，也不會啟用規則。省略 `Expected` 仍可能收到違規診斷。

| `status` | 怎麼判讀 |
| --- | --- |
| `applicable` | 角色、設定與宣告形式符合檢查條件。要確認是否執行過，還需要另外的紀錄。 |
| `disabled` | 規則組未選用這條規則，或規則設定、編譯器設定已停用它。 |
| `not-applicable` | 沒有規則檢查該角色，或指定規則不適用於這種宣告。例如測試專案允許使用實體初始化器。 |
| `not-evaluated` | 設定無效、找不到唯一型別、角色證據不足，或只能取得產生的程式碼或外部組件的宣告。 |

型別或角色無法解析、設定有誤，或角色沒有對應規則時，紀錄不會填入規則編號。有對應規則時會逐條判斷，包含 0.3.0 起由官方契約預設啟用的檢查。宣告分散在多份手寫檔案時，要每份都停用才會因檔案設定而列為 `disabled`。

[APDDD1027](APDDD1027.md) 與 [APDDD1028](APDDD1028.md) 從 0.2.0 起檢查寫入或建立物件的程式碼。實體即使來自參考組件，也可以是受檢目標。實際檢查取決於呼叫端的設定。符合[測試專案條件](APDDD1028.md#測試專案)時，已啟用的 APDDD1028 會列為 `not-applicable`，APDDD1027 仍會檢查對既有實體的寫入。

**成員（`scopeKind=member`）**

值物件的檢查若遇到 `object`、`dynamic`、無法判斷的外部包裝型別、未加條件約束的泛型、循環參考或走訪深度上限，會針對無法判斷的成員回報 `not-evaluated`。

型別與成員紀錄都包含 `type`、`role`、`ruleId`、`diagnosticId`、`status`、`reason`、`roleEvidence` 和 `confidence`。角色如何辨識，見[分析器設定](../product/analyzer-policy.md)。

### APDDD1031 方法檢查

從 0.3.0 起，若 `Expected` 指定了有明確契約證據的實體或聚合根，且 [APDDD1031](APDDD1031.md) 已啟用，還能核對每個方法的檢查紀錄。

- 只有建構式參數或無參數方法時，型別會列為 `not-applicable`。要有帶參數的一般方法或明確介面實作才會列為 `applicable`。
- 完成參數檢查後，方法會另外留下 `status=evaluated`、`diagnosticId=APDDD1031` 的成員紀錄，`reason` 包含方法簽章。直接參數型別無法解析時，方法會列為 `not-evaluated`。
- `evaluated` 表示檢查已執行。若發現方法接收時鐘，仍會另外回報 APDDD1031。請依[報告對照範例](../dotnet/scope-report.md#用方法參數核對執行證據)逐一核對方法。

## 違規範例

假設專案裡根本沒有 `My.Application.MissingOperation`，設定卻要求追蹤它。

```xml
<ArchPrecept version="1" profiles="core" namingConventions="false">
  <Expected type="My.Application.MissingOperation" role="use-case" />
</ArchPrecept>
```

這份 XML 的格式有效，但型別紀錄會是 `not-evaluated`。

## 合規範例

假設要追蹤的是下面這個使用案例。為了看清楚設定的效果，範例只保留 [APDDD1015](APDDD1015.md) 要求的操作，省略實際儲存流程。

```csharp
using System.Threading;
using System.Threading.Tasks;

namespace My.Application;

public sealed class SaveUseCase
{
    public Task ExecuteAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
```

把 `Expected` 改成實際型別的完整名稱，並允許分析器透過名稱尾碼辨識使用案例。

```xml
<ArchPrecept version="1" profiles="framework" namingConventions="true">
  <Expected type="My.Application.SaveUseCase" role="use-case" />
</ArchPrecept>
```

此時 `APDDD1015` 會列為 `applicable`，未由 `framework` 啟用的 `APDDD1002` 則會列為 `disabled`。這兩筆紀錄都在描述檢查範圍。

另一個組件若只放連線設定，可以在它的 `archprecept.project.xml` 僅選用規則組並指定分層。

```xml
<ArchPrecept version="1" profiles="core" layer="persistence" />
```

若沒有辨識到任何角色，組件摘要會記錄 `layer=persistence`、`profiles=core` 和 `no-recognized-roles`。

## 修正指引

先確認本次建置的每個預期組件都有摘要。再依 `reason` 核對型別的完整名稱、角色設定、規則組及檔案的嚴重性設定。只需為想持續追蹤的型別加入 `Expected`。

## 已知限制與例外

組件摘要無法驗證跨組件相依方向或執行期行為。規則停用、未宣告 `Expected`、程式碼由工具產生，或範圍資訊被抑制，都可能讓方法紀錄缺席。0.2.0 也不會提供 APDDD1031 的方法紀錄。

## 設定與 Suppression

命令列建置可能略過資訊等級的診斷。若要將組件和型別的評估紀錄保存在編譯器的靜態分析結果檔（SARIF），請在適用於所有受檢專案的 `.globalconfig` 提高嚴重性。如此一來，沒有來源位置的組件紀錄也能套用相同設定。

```ini
is_global = true
dotnet_diagnostic.APDDD0002.severity = warning
```

用 `dotnet build -p:ErrorLog=diagnostics.sarif` 保存結果。停用 APDDD0002 會失去範圍資訊。若建置將警告視為錯誤，請一併確認這項調整對建置結果的影響。

### 判讀多專案的 SARIF

每個專案和目標框架要使用獨立的輸出路徑。即使專案漏載分析器，編譯器仍可能產生檔案。請先[逐專案核對組件摘要](../dotnet/getting-started.md#讓-ci-指出漏掛-analyzer-的專案)，再將以下範例的檔案路徑換成本次建置的結果。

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

第一份輸出分開統計組件、型別與成員的原始紀錄。第二份列出未評估的項目和原因。例如同一個值物件在型別層級為 `applicable`，某個成員卻是 `not-evaluated`，仍要查明那個成員為什麼無法評估。

這段程式只用來查看原始紀錄，沒有排除被抑制的項目。若要彙整驗收結果，請使用套件內的 [Get-ArchPreceptReport.ps1](../dotnet/scope-report.md)，它會依 SARIF 1.0.0 的 `suppressionStates` 或 2.1.0 的 `suppressions` 判斷哪些紀錄應該略過。範圍資訊、未評估原因和實際違規要分開看，並保留本次採用的規則組、嚴重性及[局部抑制範圍](README.md#調整嚴重性與局部抑制)。

## 對應實作與測試

- 檢查邏輯見 [ConfigurationCoverageAnalyzer.cs](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/src/Analyzers/ArchPrecept.Analyzers.Core/ConfigurationCoverageAnalyzer.cs)、[ValueObjectAnalyzer.cs](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/src/Analyzers/ArchPrecept.Analyzers.Core/ValueObjectAnalyzer.cs)、[EntityPurityAnalyzer.cs](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/src/Analyzers/ArchPrecept.Analyzers.Core/EntityPurityAnalyzer.cs)。
- 測試案例見 [ConfigurationCoverageAnalyzerTests.cs](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/tests/Analyzers/ArchPrecept.Analyzers.Core.Tests/ConfigurationCoverageAnalyzerTests.cs)、[ValueObjectAnalyzerTests.cs](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/tests/Analyzers/ArchPrecept.Analyzers.Core.Tests/ValueObjectAnalyzerTests.cs)、[EntityPurityAnalyzerTests.cs](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/tests/Analyzers/ArchPrecept.Analyzers.Core.Tests/EntityPurityAnalyzerTests.cs)、[DiagnosticDocumentationCoverageTests.cs](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/tests/Analyzers/ArchPrecept.Analyzers.Core.Tests/DiagnosticDocumentationCoverageTests.cs)。
- [隨套件提供的評估報告測試](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/tests/Conformance/ScopeReport.Tests.ps1)
- [設定檔結構](../../rules/dotnet/configuration.xsd) 與[規則目錄](../../rules/catalog.xml)。
- [套件安裝驗證](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/eng/Test-PackageConsumer.ps1)
