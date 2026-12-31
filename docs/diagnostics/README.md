---
title: "ArchPrecept 分析器 Diagnostic 說明書"
document_id: DOC-DIAGNOSTICS
document_version: 0.6
status: draft
lang: zh-TW
canonical_path: docs/diagnostics/README.md
---

# 分析器 Diagnostic 說明書

建置時看到 `APDDD` 開頭的診斷訊息，可以用完整編號在這裡查詢。每一頁都會說明 `ArchPrecept.Analyzers.Core` 在什麼情況下回報問題，並列出修改前後的程式碼、已知限制、設定與抑制方式，以及對應的實作和測試。

找不到預期的診斷時，先查看 [APDDD0001](APDDD0001.md) 和 [APDDD0002](APDDD0002.md)。前者指出設定錯誤，後者說明分析器辨識出了哪些型別、哪些規則適用，以及哪些部分無法評估。

## 使用方式

1. 在[診斷目錄](#diagnostic-目錄)找到完整編號，對照診斷標示的型別、成員或呼叫位置。
2. 確認規則是否啟用，並核對「適用範圍與觸發條件」與「已知限制與例外」。若同一行有多筆診斷，請分別查看它們指出的相依、宣告或操作。
3. 依「修正指引」調整後重新建置。若確有需要保留的例外，再依[嚴重性與局部抑制](#調整嚴重性與局部抑制)縮小影響範圍。

例如 [APDDD1025](APDDD1025.md) 會指出實體對外開放的寫入存取子，[APDDD1027](APDDD1027.md) 則會指出誰直接改寫了既有實體。要處理這兩筆診斷，可以先把寫入改成呼叫領域方法，再縮小屬性的寫入權限。

## Diagnostic 目錄

下表列出診斷的預設嚴重性。這份表包含所有可用的診斷，實際啟用哪些規則，還要看契約、規則組與專案設定。

| 診斷編號 | 檢查內容 | 預設嚴重性 |
| --- | --- | --- |
| [APDDD0001](APDDD0001.md) | 驗證分析器設定，指出無效的規則組、角色及無法解析的契約。 | `error` |
| [APDDD0002](APDDD0002.md) | 列出組件、型別與成員的評估狀態，說明哪些檢查無法完成。 | `info` |
| [APDDD1001](APDDD1001.md) | 檢查聚合根儲存庫的載入與儲存簽章，以及查詢介面暴露的寫入操作或實體。 | `error` |
| [APDDD1002](APDDD1002.md) | 使用案例或處理常式直接宣告 `IServiceProvider` 相依。 | `error` |
| [APDDD1003](APDDD1003.md) | 實體或聚合根直接引用 `DbContext` 或對應的資料庫型別。 | `warning` |
| [APDDD1004](APDDD1004.md) | 控制器缺少有效的 `ApiControllerAttribute`。 | `warning` |
| [APDDD1005](APDDD1005.md) | 控制器直接使用 `DbContext`或呼叫寫入方法。 | `error` |
| [APDDD1006](APDDD1006.md) | 控制器自行建立處理常式或使用案例。 | `error` |
| [APDDD1007](APDDD1007.md) | 物件對應器沒有宣告為 `static` 類別。 | `warning` |
| [APDDD1008](APDDD1008.md) | 物件對應器引用儲存庫、使用案例或處理常式。 | `warning` |
| [APDDD1009](APDDD1009.md) | 事件溯源聚合根在契約指定的 `When` 以外直接改寫自身狀態。 | `warning` |
| [APDDD1010](APDDD1010.md) | 使用案例或處理常式使用服務定位器，或透過屬性注入取得服務。 | `error` |
| [APDDD1011](APDDD1011.md) | 同一個型別的 `Handle` 或 `HandleAsync` 同時接收命令與查詢。 | `error` |
| [APDDD1012](APDDD1012.md) | 使用案例或處理常式直接建立儲存庫。 | `error` |
| [APDDD1013](APDDD1013.md) | 讀取端投影呼叫已辨識的資料寫入方法。 | `warning` |
| [APDDD1014](APDDD1014.md) | 控制器建構子直接接收處理常式、訊息匯流排、領域事件分派器、領域服務或不符合例外的資料存取服務。 | `error` |
| [APDDD1015](APDDD1015.md) | 使用案例的 `ExecuteAsync` 操作、輸入、回傳型別或取消權杖不符合契約。 | `error` |
| [APDDD1016](APDDD1016.md) | 使用案例直接依賴其他使用案例、訊息匯流排或傳輸框架。 | `error` |
| [APDDD1017](APDDD1017.md) | 派送處理常式沒有對應到單一使用案例型別，或直接依賴儲存庫、領域服務。 | `error` |
| [APDDD1018](APDDD1018.md) | 值物件建立後仍可改寫成員，或持有已知可變狀態。 | `warning` |
| [APDDD1019](APDDD1019.md) | 值物件直接或透過成員、容器持有實體或聚合根。 | `warning` |
| [APDDD1020](APDDD1020.md) | 對外連接資料庫或訊息系統的轉接器公開了 `DbContext` 或 `DbSet<T>` 等型別。 | `warning` |
| [APDDD1021](APDDD1021.md) | 具體轉接器可由外部組件存取，也允許繼承。 | `warning` |
| [APDDD1022](APDDD1022.md) | gRPC 或背景服務直接使用 `DbContext`或呼叫寫入方法。 | `error` |
| [APDDD1023](APDDD1023.md) | gRPC 或背景服務自行建立處理常式或使用案例。 | `error` |
| [APDDD1024](APDDD1024.md) | gRPC 或背景服務直接接收處理常式、訊息匯流排、領域服務、領域事件分派器、儲存庫或查詢服務。 | `error` |
| [APDDD1025](APDDD1025.md) | 實體的屬性或索引子允許一般呼叫端在初始化後直接寫入。 | `warning` |
| [APDDD1026](APDDD1026.md) | 實體透過公開欄位或屬性提供可修改的集合。 | `warning` |
| [APDDD1027](APDDD1027.md) | 其他型別直接改寫既有實體的欄位或屬性。 | `warning` |
| [APDDD1028](APDDD1028.md) | 呼叫端在允許範圍以外用初始化器逐項設定新實體。 | `warning` |
| [APDDD1029](APDDD1029.md) | 實體直接讀取現在時間。 | `warning` |
| [APDDD1030](APDDD1030.md) | 實體以欄位、屬性或建構子參數接收或提供時鐘。 | `error` |
| [APDDD1031](APDDD1031.md) | 實體的一般方法或明確介面實作接收時鐘參數。 | `info` |
| [APDDD1032](APDDD1032.md) | 實體依賴已辨識的外部服務，或宣告非同步方法。 | `warning` |

## 哪些規則會啟用

未指定規則組時會套用 `legacy`，涵蓋 `APDDD1001` 到 `APDDD1017`。從 0.3.0 起，實作或繼承 ArchPrecept 官方契約的型別，還會預設啟用[對應的檢查](../product/analyzer-policy.md#目前預設與選用)。例如採用 `IValueObject` 的型別，即使沒有另選 `ddd`，也會檢查 [APDDD1018](APDDD1018.md) 和 [APDDD1019](APDDD1019.md)。

使用自己的契約時，可以只安裝分析器，在設定檔指定 `Role`，並選擇規則組或逐條啟用。只靠名稱辨識的角色，可信程度較低。部分規則需要內建契約或明確的角色設定，即使名稱相符也不會執行。

若要追蹤特定型別，可以用 `Expected` 宣告要核對的型別與角色。`Expected` 不會指派角色，也不會啟用規則。一般違規診斷會提供受檢型別、角色、辨識依據、可信程度和說明連結。要保存這些資料，可依 [APDDD0002 的說明](APDDD0002.md) 產生編譯器的靜態分析結果檔（SARIF）。`applicable` 只代表符合適用條件，不能單憑這筆紀錄或零違規就認定所有檢查都已通過。

## 調整嚴重性與局部抑制

在建置訊息、開發環境、`.editorconfig`、XML 的 `<Rule id>` 和 `#pragma` 指示詞中，都要使用完整的診斷編號，例如 `APDDD1001`。同一條規則在[規則目錄](../../rules/catalog.xml)中的架構規則編號是 `AP-REPOSITORY-001`。報告分別用 `diagnosticId` 和 `ruleId` 保存兩者。

### 啟用或停用規則

透過 MSBuild 的 `AdditionalFiles` 把 `archprecept.repository.xml` 或 `archprecept.project.xml` 傳給編譯器。分析器先讀取共用設定，再套用專案設定。若只有專案需要檢查非 HTTP 入口的資料存取，可以在專案設定加入下列規則。

```xml
<ArchPrecept version="1">
  <Rule id="APDDD1022" enabled="true" severity="warning" />
</ArchPrecept>
```

已有設定檔時，將 `Rule` 合併至原本的 `ArchPrecept` 元素即可。個別規則的 `enabled="false"` 或 `severity="none"` 可以停用對應的產品規則，包含官方契約預設啟用的檢查。檔案位置、設定合併與角色辨識順序見[分析器採用政策](../product/analyzer-policy.md)。

### 調整已啟用規則的嚴重性

例如要把物件對應器的靜態類別檢查從警告改成錯誤，可以在 `.editorconfig` 加入以下設定。

```ini
[*.cs]
dotnet_diagnostic.APDDD1007.severity = error
```

`error` 代表錯誤，`warning` 代表警告。要設為資訊提示，請使用 `suggestion`，對應表中的 `info`。`silent` 會隱藏一般提示，`none` 則停用該診斷。編譯器會再套用適用的嚴重性與命令列設定。單獨提高嚴重性無法啟用已被規則組或 XML 設定排除的檢查。

[APDDD0001](APDDD0001.md) 是無法調整或抑制的設定錯誤。若要調整 [APDDD0002](APDDD0002.md) 的組件摘要，請使用適用於整個專案的全域設定，因為組件摘要沒有對應的來源檔案。

### 只略過一段程式碼

假設合作方的匯入工具要求建立對應器實例，這個類別就無法宣告成 `static`。保留例外時，請在程式碼旁註明原因，並在類別結束後立即恢復診斷。

```csharp
public interface IPartnerMapper
{
    string Convert(string value);
}

// 匯入工具會建立 IPartnerMapper 實例，並透過介面呼叫 Convert。
#pragma warning disable APDDD1007
public sealed class PartnerMapper : IPartnerMapper
{
    public string Convert(string value) => value.Trim();
}
#pragma warning restore APDDD1007
```

這個例外只涵蓋 [APDDD1007](APDDD1007.md)。若 `PartnerMapper` 同時引用儲存庫，[APDDD1008](APDDD1008.md) 仍會檢查。

**為什麼報告裡還看得到這筆警告？**

`#pragma` 可以讓編譯器略過這一段的警告，但原始 SARIF 檔仍可能保留這筆紀錄。假設在 `restore` 後另外宣告一個未標示 `static` 的 `AnotherMapper`，建置時只會看到後者的警告。打開 SARIF 1.0.0，卻可能找到兩筆 `APDDD1007`。其中 `PartnerMapper` 的 `suppressionStates` 會有 `suppressedInSource` 標記。

要統計仍需處理的違規，請使用[套件提供的評估報告工具](../dotnet/scope-report.md)。工具會依報告格式排除已抑制的紀錄。直接計算診斷編號的出現次數，可能把例外也算進去。

可另參考[嚴重性設定範本](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/src/Analyzers/ArchPrecept.Analyzers.Core/templates/analyzer-severity.editorconfig)及[分析器的專案設定](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/src/Analyzers/ArchPrecept.Analyzers.Core/README.md)。

## 診斷編號與版本

`APDDD` 後方是四位數字。`AP` 代表 ArchPrecept，`DDD` 代表領域驅動設計（Domain-Driven Design）。個別規則也可能依據整潔架構、ASP.NET Core 平台慣例或 ArchPrecept 的產品決策。[規則設計理由](../product/rule-design-rationale.md)與[方法論及平台來源](../product/methodology-references.md)說明這些限制的適用範圍與取捨。

0.1.0 已包含 `APDDD1001` 到 `APDDD1024`，0.2.0 加入 `APDDD1025` 到 `APDDD1032`。0.3.0 新增官方契約的預設檢查，以及 [APDDD1031 的方法評估紀錄](APDDD0002.md#apddd1031-方法檢查)。套件的說明連結會指向該次建置所用的原始碼版本，查閱時請先確認專案實際使用的套件版本。詳見[穩定版相容與維護](../releases/version-policy.md#穩定版相容與維護)。

早期預覽版的 `DBA` 前綴來自 [Dotnet Backend Analyzers](https://github.com/YuChia-Wei/ai-collaboration-framework/blob/v0.0.2/tools/DotnetBackendAnalyzers/README.md#L1-L9)。升級到 `0.1.0-preview.2` 時保留四位數字，例如 `DBA1001` 改成 `APDDD1001`。仍在使用 `0.1.0-preview.1` 的專案，可查閱[當時的診斷手冊](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.1.0-preview.1/docs/diagnostics/README.md)與[升級診斷設定及報告](../dotnet/package-usage.md#從預覽版升級-diagnostic-id)。
