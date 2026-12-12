---
title: "ArchPrecept 分析器 Diagnostic 說明書"
document_id: DOC-DIAGNOSTICS
document_version: 0.6
status: draft
lang: zh-TW
canonical_path: docs/diagnostics/README.md
---

# 分析器 Diagnostic 說明書

本目錄是 `ArchPrecept.Analyzers.Core` 目前所有 Roslyn Diagnostic 的可閱讀正式說明來源。每份手冊說明實際觸發條件、違規與合規範例、修正方式、已知限制、設定／suppression 選項，以及對應的實作與測試。

產品規則的 Rule ID、Diagnostic ID、Profile 與診斷描述項由同一份 [Catalog](../../rules/catalog.xml) 提供。設定錯誤與評估範圍另由 `APDDD0001` 和 `APDDD0002` 回報。共同設定與角色證據見 [Analyzer 採用政策](../product/analyzer-policy.md)。

[規則設計理由](../product/rule-design-rationale.md)說明共同架構責任及產品取捨，[方法論與平台來源](../product/methodology-references.md)限定作者原則與具體產品政策的關係。每份手冊的「設計理由與取捨」說明該項限制為何存在；「適用範圍與觸發條件」及「已知限制與例外」則描述目前已實作的子集。合規範例只表示符合該項展示的檢查條件，不表示完整架構或執行期行為已通過。

## 使用方式

Roslyn 診斷 ID 由 `APDDD` 加上四位數字組成。`AP` 是 ArchPrecept，`DDD` 是 Domain-Driven Design，代表這套分析器支援 DDD 的產品方向。個別規則的設計可依據 DDD、Clean Architecture、ASP.NET Core 平台慣例或 ArchPrecept 的產品政策。[方法論與平台來源](../product/methodology-references.md)

建置訊息、IDE、`.editorconfig`、XML 的 `<Rule id>` 與 suppression 都使用完整的 Roslyn 診斷 ID，例如 `APDDD1001`。同一條產品規則在 Catalog 裡有架構規則 ID，例如 `AP-REPOSITORY-001`。`APDDD0001` 與 `APDDD0002` 分別回報設定及評估範圍。`0.1.0` 包含 `APDDD1001` 到 `APDDD1024`。0.2.0 新增的 Entity 規則為 `APDDD1025` 到 `APDDD1032`。

早期預覽版的 `DBA` 前綴源自 Dotnet Backend Analyzers。升級至 `0.1.0-preview.2` 時，新 ID 沿用原來的四位數字，例如 `DBA1001` 對應 `APDDD1001`。若仍使用 `0.1.0-preview.1`，請查該版固定手冊。[原始 Dotnet Backend Analyzers](https://github.com/YuChia-Wei/ai-collaboration-framework/blob/v0.0.2/tools/DotnetBackendAnalyzers/README.md#L1-L9) · [升級診斷設定與報告](../package-usage.md#從預覽版升級-diagnostic-id) · [0.1.0-preview.1 診斷手冊](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.1.0-preview.1/docs/diagnostics/README.md)

1. 從下表選取建置或 IDE 回報的 `APDDD` ID。
2. 先確認「適用範圍與觸發條件」與「已知限制與例外」是否適用於目標程式碼。
3. 依「修正指引」調整程式碼；若例外是經過刻意核准的架構選擇，依「設定與 Suppression」留下可追溯的 suppression。

分析器專案也提供 [severity 範本](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.0/src/Analyzers/ArchPrecept.Analyzers.Core/templates/analyzer-severity.editorconfig)；接線與建置方式請見其 [README](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.0/src/Analyzers/ArchPrecept.Analyzers.Core/README.md)。

## Diagnostic 目錄

| Diagnostic ID | 摘要 | 預設嚴重性 |
|---|---|---|
| [APDDD0001](APDDD0001.md) | 無效設定／無法解析的明確 mapping，不能當成零診斷通過。 | `error` |
| [APDDD0002](APDDD0002.md) | 組件角色摘要、明確宣告的型別範圍及成員缺口。0.3.0 另提供 APDDD1031 方法檢查紀錄。 | `info` |
| [APDDD1001](APDDD1001.md) | 維持 Aggregate、Query 與相容性 Repository 合約的語意邊界。 | `error` |
| [APDDD1002](APDDD1002.md) | 禁止 Use Case 或 Handler 注入 `IServiceProvider`。 | `error` |
| [APDDD1003](APDDD1003.md) | 禁止 Aggregate／Entity 相依已辨識 DbContext。 | `warning` |
| [APDDD1004](APDDD1004.md) | 要求已辨識 Controller 具有有效 `ApiControllerAttribute`。 | `warning` |
| [APDDD1005](APDDD1005.md) | 禁止 Controller 直接存取持久化。 | `error` |
| [APDDD1006](APDDD1006.md) | 禁止 Controller 直接建立 Handler 或 Use Case。 | `error` |
| [APDDD1007](APDDD1007.md) | 要求 Mapper 為 `static` 類別。 | `warning` |
| [APDDD1008](APDDD1008.md) | 禁止 Mapper 相依應用或持久化服務。 | `warning` |
| [APDDD1009](APDDD1009.md) | 要求事件溯源 Aggregate 經由事件轉換變更狀態。 | `warning` |
| [APDDD1010](APDDD1010.md) | 禁止 Use Case 使用 Service Locator 或屬性注入。 | `error` |
| [APDDD1011](APDDD1011.md) | 禁止 Handler 混合 Command 與 Query 職責。 | `error` |
| [APDDD1012](APDDD1012.md) | 禁止 Use Case 直接建立 Repository。 | `error` |
| [APDDD1013](APDDD1013.md) | 禁止 Projection 執行持久化寫入。 | `warning` |
| [APDDD1014](APDDD1014.md) | 要求 Controller 依賴 Use Case 邊界。 | `error` |
| [APDDD1015](APDDD1015.md) | 驗證 Use Case 的標準契約形狀。 | `error` |
| [APDDD1016](APDDD1016.md) | 禁止 Use Case 依賴被禁止的型別。 | `error` |
| [APDDD1017](APDDD1017.md) | 要求派送 Handler 宣告剛好一個不同 Use Case 相依型別。 | `error` |
| [APDDD1018](APDDD1018.md) | VO 不得包含一般 setter、mutable field 或已知可變集合。 | `warning`，ddd opt-in |
| [APDDD1019](APDDD1019.md) | VO 不得直接或經已知容器參考 Entity。 | `warning`，ddd opt-in |
| [APDDD1020](APDDD1020.md) | Outbound Adapter 的公開欄位、屬性與非 Port 方法不得直接暴露已辨識的持久化型別。 | `warning`，adapters |
| [APDDD1021](APDDD1021.md) | 對外公開的具體 Outbound Adapter 應宣告為 sealed 或縮小可見性。 | `warning`，framework |
| [APDDD1022](APDDD1022.md) | 禁止已辨識的 gRPC／背景服務入口直接存取持久化。 | `error`，delivery |
| [APDDD1023](APDDD1023.md) | 禁止 gRPC／背景服務入口直接建立 Handler 或 Use Case。 | `error`，delivery |
| [APDDD1024](APDDD1024.md) | 限制 gRPC／背景服務入口可透過建構式注入的相依。 | `error`，delivery |
| [APDDD1025](APDDD1025.md) | 限制 Entity 對組件內或外部呼叫端開放一般 setter。 | `warning`，ddd |
| [APDDD1026](APDDD1026.md) | 限制 Entity 的公開實例成員暴露可修改集合。 | `warning`，ddd |
| [APDDD1027](APDDD1027.md) | 限制其他型別直接寫入 Entity 欄位或屬性。 | `warning`，ddd |
| [APDDD1028](APDDD1028.md) | 限制以物件初始設定式建立 Entity 的位置。 | `warning`，ddd |
| [APDDD1029](APDDD1029.md) | 檢查 Entity 直接讀取目前時間。 | `warning`，ddd |
| [APDDD1030](APDDD1030.md) | 檢查 Entity 的時鐘欄位、屬性與建構式參數。 | `error`，ddd |
| [APDDD1031](APDDD1031.md) | 提示一般 Entity 方法透過參數接受時鐘。 | `info`，ddd |
| [APDDD1032](APDDD1032.md) | 檢查 Entity 的已知 I/O 相依及非同步方法。 | `warning`，ddd |

0.3.0 預設啟用[官方契約對應的規則](../product/analyzer-policy.md#目前預設與選用)。未指定 Profile 時另套用 `legacy` 的 APDDD1001–APDDD1017。自有契約沿用 Profile 與逐條設定。一般規則診斷提供 Rule ID、角色、證據、信心與 HelpLink，可透過 `dotnet build -p:ErrorLog=diagnostics.sarif` 取回。判讀時請一併核對規則涵蓋的條件及實際編譯範圍。[評估範圍](APDDD0002.md) · [穩定版相容與維護](../releases/version-policy.md#穩定版相容與維護)
