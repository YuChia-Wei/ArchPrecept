---
title: "APDDD0001：無效的 Analyzer 設定"
diagnostic_id: APDDD0001
document_version: 0.5
status: draft
lang: zh-TW
canonical_path: docs/diagnostics/APDDD0001.md
---

# APDDD0001：無效的 Analyzer 設定

這是 .NET 分析器的設定診斷。Rust 讀取 `archprecept.json` 失敗時，請查看[命令列的退出碼和錯誤原因](https://github.com/YuChia-Wei/ArchPrecept/blob/main/docs/rust/getting-started.md#判讀報告)，沒有 `APDDD0001` 這個輸出。

## 目的與預設嚴重性

把設定檔裡的 `profiles` 拼錯後，原本的架構違規全都消失了。這時先看建置輸出有沒有 `APDDD0001`。

只要設定有錯，ArchPrecept 就會停止這次編譯的產品規則檢查。這項診斷是無法停用的錯誤（`error`）。

## 設計理由與取捨

假設專案刻意關掉命名慣例，只想檢查團隊指定的介面。如果分析器在讀不到設定時自行改用預設值，同一份程式就可能接受完全不同的檢查。因此要先排除設定問題，再看架構規則的結果。詳見[設定錯誤如何影響評估](../product/rule-design-rationale.md#evidence)。

## 適用範圍與觸發條件

分析器只讀取編譯器透過 `AdditionalFiles` 傳入的 `archprecept.repository.xml` 與 `archprecept.project.xml`。請依錯誤訊息核對下列項目。

- **檔案與格式**　同一種檔名只能出現一次，即使放在不同目錄也一樣。檔案必須可讀，且符合 [XML 結構描述](../../rules/dotnet/configuration.xsd)。禁止文件類型宣告（DTD）及外部實體。
- **設定值**　規則組、角色、診斷編號與嚴重性必須有效。`layer` 只允許在專案設定檔中指定，不能留空。`Convention` 至少要提供名稱尾碼或命名空間。
- **契約**　`Role` 指定的型別必須能在指定組件中唯一解析。`aggregate-repository` 與 `compatibility-repository` 需要兩個泛型參數。`PureQuery` 指定的型別必須是能辨識為控制器的類別。
- **重複項目**　從 0.3.0 起可以在同一檔案中[將多個契約對應到同一個角色](../product/analyzer-policy.md#同一角色對應多個契約)。同一角色仍不能重複指定同一組件中的同一個契約，任一契約無效也會使整份設定無法用來評估。`Expected` 在同一檔案中不能重複指定同一型別。

## 違規範例

假設 `archprecept.project.xml` 已加入 `AdditionalFiles`。分析器找不到名為 `typo` 的規則組。

```xml
<ArchPrecept version="1" profiles="typo" />
```

## 合規範例

要啟用核心規則，並且只依契約辨識角色，可以這樣設定。

```xml
<ArchPrecept version="1" profiles="core" namingConventions="false" />
```

這個設定可以通過驗證。專案裡有哪些型別會受到檢查，還要看它們實作了哪些契約。

## 修正指引

1. 依建置訊息指出的檔名與欄位，先排除重複載入和拼字錯誤。
2. 若訊息是 `cannot uniquely resolve`，核對實際參與編譯的組件名稱、命名空間與型別名稱。泛型型別要包含參數個數，例如 ``Shop.Domain.IEntity`1``。
3. 重新建置，確認 `APDDD0001` 已消失。再用 [APDDD0002](APDDD0002.md) 檢查設定是否載入、預期的角色是否有被辨識。

## 已知限制與例外

把設定檔放進專案目錄，並不會自動傳給編譯器。沒有收到這兩種檔案時會沿用預設設定。分析器沒有載入、發生執行錯誤或缺少參考組件時，請另外查看編譯器的診斷。

## 設定與 Suppression

`APDDD0001` 帶有 Roslyn 的 `NotConfigurable` 標記，無法用嚴重性設定或局部抑制略過。請修正原始設定。兩層檔案的載入順序和覆寫方式見[分析器設定](../product/analyzer-policy.md)。

## 對應實作與測試

- 檢查邏輯見 [ConfigurationCoverageAnalyzer.cs](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/src/Analyzers/ArchPrecept.Analyzers.Core/ConfigurationCoverageAnalyzer.cs)、[AnalyzerConfiguration.cs](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/src/Analyzers/ArchPrecept.Analyzers.Core/AnalyzerConfiguration.cs)、[RoleClassifier.cs](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/src/Analyzers/ArchPrecept.Analyzers.Core/RoleClassifier.cs)。
- 測試案例見 [ConfigurationCoverageAnalyzerTests.cs](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/tests/Analyzers/ArchPrecept.Analyzers.Core.Tests/ConfigurationCoverageAnalyzerTests.cs)、[RoleClassifierTests.cs](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/tests/Analyzers/ArchPrecept.Analyzers.Core.Tests/RoleClassifierTests.cs)、[DiagnosticDocumentationCoverageTests.cs](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/tests/Analyzers/ArchPrecept.Analyzers.Core.Tests/DiagnosticDocumentationCoverageTests.cs)。
- [設定檔結構](../../rules/dotnet/configuration.xsd) 與[規則目錄](../../rules/catalog.xml)。
- [套件安裝驗證](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/eng/Test-PackageConsumer.ps1)
