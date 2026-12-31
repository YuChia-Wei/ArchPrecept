---
title: ArchPrecept 產品範圍與方向
document_id: DOC-PRODUCT-PLAN
lang: zh-TW
---

# ArchPrecept 產品範圍與方向

假設團隊約定「訂單只能透過自己的操作變更狀態」。有人成立訂單後，從外部直接改寫它的狀態，ArchPrecept 可以指出部分違反約定的程式位置。哪些操作可以變更訂單、取消前要滿足哪些條件，仍要由團隊定義並用業務案例驗證。

你可以只使用分析器，讓它辨識專案已有的型別。需要共用實體、聚合根、儲存庫或事件的介面時，再選用對應的參考契約。聚合的邊界和是否採用事件溯源，仍由團隊決定。[規則設計理由](rule-design-rationale.md) · [方法論與平台來源](methodology-references.md)

## 產品範圍

[.NET 0.3.1](../releases/0.3.1.md) 已發布七個套件。Rust 0.1.0 也有七個套件（crate），目前是本機候選版，尚未發布至 crates.io。兩種語言共用 `APDDD1001` 到 `APDDD1032` 的編號和設計意圖，判定方式與支援程度各自記錄。

| 要做的事 | .NET | Rust |
|---|---|---|
| 檢查現有程式碼 | [將分析器加入 C# 專案](../dotnet/getting-started.md)，由 Roslyn 在編譯時執行。 | [從原始碼建立 Cargo 子命令](https://github.com/YuChia-Wei/ArchPrecept/blob/main/docs/rust/getting-started.md)，或從 `cargo test` 呼叫分析核心。 |
| 確認執行範圍 | [32 條產品規則和兩項工具診斷](../diagnostics/README.md)。用 [PowerShell 報告](../dotnet/scope-report.md)比對預期編譯的組件。 | [28 條部分支援，4 條尚未實作](https://github.com/YuChia-Wei/ArchPrecept/blob/main/docs/rust/diagnostics.md)。核對 `checks`、`skipped`、`findings` 和[退出碼](https://github.com/YuChia-Wei/ArchPrecept/blob/main/docs/rust/getting-started.md#判讀報告)。 |
| 選用參考契約 | [五個契約套件](../dotnet/package-usage.md)涵蓋領域、應用、事件溯源、訊息與整合事件發布。 | [五個契約套件](https://github.com/YuChia-Wei/ArchPrecept/blob/main/docs/rust/contracts.md)分別提供適合 Rust 的型別、trait 和實作。 |
| 限制相依方向 | [`dotnet new` 範本](../dotnet/templates.md)可建立起始專案和共用設定，也能產生[檢查兩個組件直接參考的 xUnit 測試](../dotnet/architecture-testing.md)。 | [架構測試](https://github.com/YuChia-Wei/ArchPrecept/blob/main/docs/rust/getting-started.md#從-cargo-test-執行)可以檢查指定角色。另有獨立的模組相依檢查。 |

若要確認某個版本實際提供的能力，請先查[版本索引](../README.md#依版本閱讀)。.NET 從 0.3.0 起改變了官方契約預設檢查、角色設定和報告格式，升級前可先看[變更說明](../releases/0.3.0.md)。

## 已確認的產品決策

- **產品與原始碼**　產品和 GitHub 原始碼庫都使用 ArchPrecept 名稱。`src/dotnet/` 與 `src/rust/` 分別維護實作，規則、測試和文件放在同一個原始碼庫。.NET 專案、預設組件名稱與根命名空間採用 `ArchPrecept.<Capability>`。.NET 測試放在 `tests/dotnet/`，Rust 測試隨各自的 crate 維護。`samples/` 提供採用範例。
- **獨立採用**　分析核心不依賴參考契約。團隊可以只用分析器、只用契約，或兩者並用。分析核心不限定應用程式的執行環境。Web API、訊息處理等特定需求可透過規則組（Profile）選用。
- **官方契約的預設檢查**　安裝 .NET 分析器後，實作或繼承官方契約的型別預設套用對應規則。選擇其他規則組也會保留這些檢查，採用者可以逐條停用。[.NET 對照表](analyzer-policy.md#目前預設與選用)列出型別與規則。Rust 則依[可辨識的 trait 與相依關係](https://github.com/YuChia-Wei/ArchPrecept/blob/main/docs/rust/diagnostics.md#先設定角色)判斷。既有契約可明確指定角色，再選擇適用的規則。
- **規則與判讀**　[共用規則目錄](../../rules/catalog.xml)保存規則意圖、角色、規則組和預設嚴重性。各語言以診斷編號連結實作、訊息、測試和支援範圍。[診斷手冊](../diagnostics/README.md)說明如何判斷和修正。看結果時要一起核對選用了哪些規則、如何辨識角色、哪些檢查實際執行過。
- **應用程式的分工**　聚合儲存庫依識別碼載入及儲存，條件查詢由讀取端負責。純物件轉換只處理已取得的資料，.NET 採用 `static` 形式。處理程式把請求交給使用案例，讓 HTTP 和訊息入口共用同一個應用流程。[設計理由與取捨](rule-design-rationale.md)
- **契約與實作**　[事件溯源](event-sourcing-contract.md)提供記憶體內的重播、待提交事件與版本確認，可以獨立採用。相關檢查由分析器提供。[訊息契約](messaging-contract.md)和應用層發布介面分開提供。儲存交易、序列化、傳輸、重試和相關設定由採用端負責。
- **文件與規則來源**　`docs/` 保存對外產品文件，`rules/` 保存機器可讀的規則與設定結構，`.dev/` 保存需求和開發規範。Markdown 是正式文件來源，Word 和 PDF 從正式文件衍生。規則、需求、執行機制、實作與驗證應能雙向追溯。
- **發布與相容性**　.NET 七個套件各有自己的套件識別碼，共用同一個版號。依版本標籤發布後，成品內容固定。網站可另行更新。`0.x` 的修補版保持同一穩定線的相容性，破壞性變更使用下一條 `0.y.0` 版本線。穩定版提供逐條規則的設計依據、套件手冊和隨包的公開 API XML 文件。[版本與支援政策](../releases/version-policy.md)

ArchPrecept 維護規則和交付內容。採用團隊管理自己的角色設定、規則組、例外和執行結果。要分別確認架構規則與業務測試能抓到什麼錯誤，可以試做[優惠到期練習](../dotnet/aicf-stryker.md)。設計案例時可以選用 AI Collaboration Framework，評估測試能否抓出程式改動時可以選用 Stryker.NET。

## 後續目標

| 方向 | 目標與狀態 |
|---|---|
| 判定精確度與效能 | 改進角色辨識，減少誤判，並為大型方案建立可重複的效能基準。部分[政策尚待定義](rule-design-rationale.md#尚未定義的政策)。 |
| 實體狀態與時間 | 辨識狀態屬性、轉換前置條件和重複的列舉狀態分組之前，先以業務案例確認哪些判斷有足夠依據。是否支援自訂時鐘契約也需要具體需求。 |
| 架構測試 | .NET 目前能檢查[組件的直接參考](../dotnet/architecture-testing.md)。獨立測試類別庫、間接相依圖、專案或命名空間層級的檢查仍待評估。 |
| 專案檢查結果 | .NET 已有[離線評估報告](../dotnet/scope-report.md)。更完整的持續整合結果彙整和覆蓋報告仍在規劃。是否阻擋建置或合併由採用端決定。 |
| 參考契約 | 當契約有獨立的生命週期、發布或維護責任，或授權需要隔離時，再評估拆分原始碼庫。批次操作、永久刪除、事件儲存和投影執行機制另依具體需求評估。 |
| 套件交付 | 依需求評估低風險的自動修正、相容性清單、軟體物料清單（SBOM）、簽章和建置來源證明。 |
