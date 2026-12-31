---
title: ArchPrecept 產品範圍與方向
document_id: DOC-PRODUCT-PLAN
lang: zh-TW
---

# ArchPrecept 產品範圍與方向

官方契約預設檢查、角色映射和報告格式的升級影響見 [0.3.0 版本說明](../releases/0.3.0.md)。

ArchPrecept 讓 .NET 團隊把明確的架構規則轉成可在編譯與 CI 執行、且能解釋結果的檢查。產品維護規則的適用範圍、設計理由與取捨。Aggregate 邊界、業務不變條件、是否採用 Event Sourcing 等設計判斷仍由採用團隊負責。[規則設計理由](rule-design-rationale.md) · [方法論與平台來源](methodology-references.md)

## 產品範圍

.NET 版透過 NuGet 發行。Rust `0.1.0` 候選版在同一份原始碼提供架構測試、Cargo 子命令和五個選配契約，尚未上架。兩者共用規則意圖與 APDDD 編號，依各自的實作說明判讀結果。Rust 的使用方式與已知限制見原始碼中的 `docs/rust/getting-started.md` 和 `docs/rust/diagnostics.md`。

| 能力 | 現行範圍 |
|---|---|
| Rule Catalog 與 Analyzer | 共用角色辨識、可組合的 Profile 及 Roslyn 語意檢查。適用的角色、Diagnostic 與 severity 見 [Rule Catalog](../../rules/catalog.xml)，用法與已知限制見 [Analyzer 設定](analyzer-policy.md)和[診斷目錄](../diagnostics/README.md)。 |
| Reference Contracts | 選配的 Domain、Application、Event Sourcing、Messaging 與 Application Messaging。各套件的 API、最低框架及相依見[套件使用說明](../dotnet/package-usage.md)。 |
| Templates 與架構測試 | `dotnet new` 提供 starter、項目範本及多專案共用 Analyzer 設定。xUnit 範本可檢查指定組件間的直接相依。[範本指南](../dotnet/templates.md) · [架構測試](../dotnet/architecture-testing.md) |
| Repository 符合性工具 | 規劃中的 CI 結果彙整與覆蓋報告。目前可用能力與後續目標見[下節](#後續目標)。 |

現行版本與可取得成品見[套件使用手冊](../README.md)的版本索引。.NET 的五個契約套件、核心 Analyzer 與 Templates 各有獨立 Package ID，共用 .NET 版號。[版本與支援政策](../releases/version-policy.md)

## 已確認的產品決策

- **產品身分與程式碼組織。** 產品與 GitHub repository 均使用 ArchPrecept 名稱。可發布程式碼依能力放在 `src/`，Project、預設組件名稱與根命名空間採 `ArchPrecept.<Capability>`。相應測試放在 `tests/`，採用範例放在 `samples/`。單一 repository 共同維護規則、契約、測試與文件，套件依各自責任安裝。
- **獨立採用。** Analyzer 透過共用角色辨識支援自訂及內建契約，套件相依中不含參考契約。Core 設計保持宿主中立，Web API、Messaging 等技術條件由 Profile 管理。使用者可單用 Analyzer、單用契約，或組合採用。[Analyzer 設定](analyzer-policy.md)
- **官方契約預設檢查。** 安裝 Analyzer 後，實作或繼承官方契約的型別預設套用全部對應規則。選擇其他 Profile 仍保留這些檢查。採用者可逐條停用。自有契約沿用明確映射與選用政策。[契約與規則對照](analyzer-policy.md#目前預設與選用)
- **規則與評估範圍。** [Rule Catalog](../../rules/catalog.xml) 保存共用規則，[.NET 映射](../../rules/dotnet/bindings.xml) 以 Diagnostic ID 連結實作、訊息與支援範圍。Diagnostic 手冊保存判定與修正方法。明確角色映射能支援既有契約，仍依所選政策判定。判讀結果須考量選用範圍、角色證據及當次編譯的診斷。[設定與評估範圍](analyzer-policy.md#宣告的評估範圍)
- **應用責任與設計取捨。** Aggregate Repository 專注於依身分載入及儲存，查詢由讀取端負責。純 Mapper 使用 `static`，讓轉換責任維持於資料映射。薄 Handler 將請求交給 Use Case，讓 HTTP、訊息等入口共用同一應用流程。[規則設計理由](rule-design-rationale.md)
- **契約的執行責任。** Event Sourcing 核心可獨立採用，提供記憶體內的重播、待提交事件與版本語意，其 Analyzer 規則仍由核心套件提供。Messaging 分為共用訊息契約與 Application 發布 port。採用端擁有儲存交易、序列化、傳輸、重試及其設定。[Event Sourcing 契約](event-sourcing-contract.md) · [Messaging 契約](messaging-contract.md)
- **文件與規則來源。** `docs/` 保存對外產品語意，`rules/` 保存機器規則與設定結構，`.dev/` 保存需求與開發治理。Markdown 是正式文件來源，Word 與 PDF 由正式文件衍生。規則、需求、執行機制、實作與驗證應可雙向追溯。
- **發布與相容。** 套件依版本 tag 各自發布到支援的 registry，說明網站依網站內容部署。已發布成品內容固定。`0.1.x` 修補版與 `0.1.0` 保持相容，破壞性變更使用下一條 `0.y.0` 版本線。穩定版提供逐規則設計依據、套件使用說明及隨包可讀的公開 API XML。[版本與支援政策](../releases/version-policy.md)

規則的設計與交付由 ArchPrecept 維護。採用團隊管理自己的 role mapping、Profile、例外與執行結果。若團隊想驗證規則與測試各自能攔截哪些錯誤，可參考[優惠到期的整合練習](../dotnet/aicf-stryker.md)。AI Collaboration Framework（AICF）可協助設計案例，Stryker.NET 可驗證測試能否攔下具體變異。兩者都可獨立選用。

本版交付範圍、套件內容與升級步驟見 [0.3.1 版本說明](../releases/0.3.1.md)。

## 後續目標

| 方向 | 目標與狀態 |
|---|---|
| 判定精確度與效能 | 持續改進角色及語意證據、評估範圍與誤判，並為大型 solution 建立可重複的效能基線。尚待定義理由及適用條件的規則見[規則設計理由](rule-design-rationale.md#尚未定義的政策)。 |
| Entity 狀態轉換與時鐘 | 將辨識狀態屬性、檢查狀態轉換是否缺少前置條件，以及辨識重複的列舉狀態分組列為後續規劃項目。以具體業務案例確認狀態與轉換語意，再評估可取得的證據與誤判。自有時鐘契約的辨識依採用需求另議。 |
| 架構測試 | 現行範本支援直接組件相依。獨立測試類別庫、傳遞相依圖、Project 或 namespace 粒度留待評估。[目前的判定範圍](../dotnet/architecture-testing.md) |
| Repository Conformance | 0.2.0 提供離線評估範圍報告，可在終端檢視受管目標、未評估原因與違規，或輸出 JSON。0.3.0 保留逐型別與成員明細，區分適用條件與可見的執行證據。CI 阻擋條件由採用端決定。[評估範圍報告](../dotnet/scope-report.md) |
| 參考契約演進 | 參考契約暫與 Analyzer 同 repository 維護。形成獨立生命週期、發布或維護責任，或授權需要隔離時，再評估拆分。額外的 batch／purge port、ES 儲存及 projection runtime 依具體場景另行評估。 |
| 交付能力 | 依採用需求評估低風險 Code Fix、相容性清單、SBOM、簽章與 build attestation。 |
