# Rust 的 Diagnostic 對照與實作缺口

本表供[第一階段技術選型](rust-analysis.md)使用。依[第一階段的 Rule Catalog](https://github.com/YuChia-Wei/ArchPrecept/blob/9ed6786eca1ae35c07304383fe43f50d3404694e/rules/catalog.xml)與當時各診斷的觸發條件評估。設定錯誤 `APDDD0001` 與評估範圍 `APDDD0002` 另屬工具診斷。下表保留選型時的技術可行性分類。Rust `0.1.0` 候選版已對其中 28 條實作部分條件，其餘 4 條維持 .NET 專屬。實際支援範圍見 [Rust 映射](../../rules/rust/bindings.xml)、[逐條判定條件](../../docs/rust/diagnostics.md)與[試用指南](../../docs/rust/getting-started.md)。

| 分組 | 條數 | 如何理解 |
|---|---:|---|
| 現成子集 | 4 | 指定受檢角色與確切目標後，既有工具已在樣本辨識核心條件。先做窄範圍的產品規則，仍須處理設定、例外與未評估狀態。 |
| 補判斷 | 17 | 可取得有用的引用、呼叫或宣告資訊。還需自己判斷適用角色、語法位置、例外或能力，才能產生可信的診斷。 |
| 專門分析 | 7 | 要判定有效契約、跨成員關係、物件建立或狀態寫入。先定義 Rust 版本的可觀察條件，現有規則組合不足。 |
| 不直移 | 4 | 現有條件綁定 .NET 的特定 API 或語言機制。保留原 ID 的 .NET 行為，不在 Rust 硬造對應。 |

**讀表方式**　28 條以可編譯的小案例或 Board 原始碼查過個別條件。「實測」只涵蓋當列明寫的現象。其餘 4 條依現行 .NET 機制評估，不設虛擬的 Rust 對等測試。一次命中代表一個位置，不能推論整條規則已完成。對照中的名稱均為測試角色，未要求採用者改用官方 trait。

## Repository、交付入口與應用責任

| Diagnostic | 分組 | Clippy 或 archrules 可提供的證據 | Rust 仍須決定或實作 |
|---|---|---|---|
| [APDDD1001](../../docs/diagnostics/APDDD1001.md) | 專門分析 | 實測。`QueryOnly: AccountWriter` 能經由 `AccountWriter: Write<Account>` 取得寫入能力。archrules 找到兩個直接約束，對 `QueryOnly` 禁用 `Write` 卻是零命中。 | 解析 supertrait、泛型代入、關聯型別與每個 port 的有效方法，分辨依身分載入、儲存、查詢及可寫能力。Board 的 `Store` 未映射為 Aggregate Repository，不能只因有 `list` 就報錯。 |
| [APDDD1002](../../docs/diagnostics/APDDD1002.md) | 不直移 | 現行條件只認 BCL `IServiceProvider`。 | 不用 Rust 同名型別取代 BCL 身分。自有 locator 另看 APDDD1010。 |
| [APDDD1003](../../docs/diagnostics/APDDD1003.md) | 現成子集 | 實測。archrules 對明寫 `impl Entity for Account` 的欄位找到 `db::Session`，Clippy 可禁該型別。 | 明列 Entity、Aggregate 及資料庫角色。注意 blanket impl 漏配。禁止 crate 依賴資料庫僅為另一道邊界檢查。 |
| [APDDD1004](../../docs/diagnostics/APDDD1004.md) | 不直移 | 現行條件檢查 ASP.NET Core 的有效 `ApiControllerAttribute`。 | Rust Router 的註冊行為無此屬性。若有路由要求，另定義可核實的條件。 |
| [APDDD1005](../../docs/diagnostics/APDDD1005.md) | 補判斷 | 實測。Clippy 找到模擬入口 `Api::get` 內的 `s.write()`。archrules 可定位簽章與重新匯出的型別。 | 先映射 HTTP 入口、資料庫角色和寫入 API。匯入錯誤列舉不代表直接寫庫。 |
| [APDDD1006](../../docs/diagnostics/APDDD1006.md) | 補判斷 | 實測。Clippy 找到 `Job::new()`，漏掉 `Job { value: 1 }`，也標出組裝層。archrules 將前兩者標為運算式，注入的 `&Job` 標為型別。 | 區分 Handler、Use Case 的實際建立、單純參數、型別別名及組裝層。Rust struct literal 不必呼叫 `new`。 |
| [APDDD1007](../../docs/diagnostics/APDDD1007.md) | 不直移 | 現行條件要求 static class。 | 自由函式和關聯函式都可能有副作用。另檢視 APDDD1008 的相依政策。 |
| [APDDD1008](../../docs/diagnostics/APDDD1008.md) | 現成子集 | 實測。archrules 對指定的 `View` 找到 `from` 參數對 `db::Repository` 的引用。 | 讓採用端指定 Mapper 函式或型別及禁止的角色。不能由函式名稱或此檢查推論映射純度。 |
| [APDDD1009](../../docs/diagnostics/APDDD1009.md) | 專門分析 | 實測。`apply` 與 `rename` 寫入 `self.id`，另一個方法寫入 `other.id`。Clippy 的 `disallowed_fields` 三處全報，archrules 預設路徑比對為零。 | 找出受檢 Aggregate、指定事件轉換方法、`self` 寫入和可變借用。區分其他實例、建構及 helper，不宣稱已驗證重播或交易。 |
| [APDDD1010](../../docs/diagnostics/APDDD1010.md) | 補判斷 | 實測。Clippy 與 archrules 都能找到映射的 `Locator` 欄位。 | 保留欄位、方法與建構參數的範圍。屬性注入要有具體 Rust 框架及巨集展開證據。 |
| [APDDD1011](../../docs/diagnostics/APDDD1011.md) | 專門分析 | 實測。archrules 的 `taking` 可找出分散在兩個 `impl` 的 Command 和 Query。也會把第二個參數才是 Query 的同一方法選進兩組。 | 針對同一接收型別彙整多個 `impl`，辨認第一個業務參數的 Command／Query 角色。不能只計算方法數。 |
| [APDDD1012](../../docs/diagnostics/APDDD1012.md) | 補判斷 | 實測。Clippy 與 archrules 都找到指定的 `Repository::connect()`。 | 區分具體 port 實作的建立、工廠取得、借用及注入。驗證 literal、別名與合法組裝案例。 |
| [APDDD1013](../../docs/diagnostics/APDDD1013.md) | 補判斷 | 實測。對同一個寫入，Clippy 同時命中 `s.write()` 與 `Session::write(s)`。archrules 預設只命中後者。 | 限於已確認的唯讀 Projection 與寫入符號。區分會維護 read model 的 Projector。 |
| [APDDD1014](../../docs/diagnostics/APDDD1014.md) | 補判斷 | 實測。Clippy 與 archrules 都能定位模擬 HTTP 入口的 `State<Reader>` 內的 Reader。兩者也會找出背景入口的直接欄位。 | 辨認 HTTP State／extractor 實際注入的角色與包裝，只有精確選用 PureQuery 才開放查詢例外。 |
| [APDDD1015](../../docs/diagnostics/APDDD1015.md) | 專門分析 | 實測。archrules 篩選 `async` 與回傳路徑，能從兩個 `execute` 中選出回傳 `Result<http::Response, ()>` 的一個。 | 先定義 Rust 的輸入、回傳、錯誤、取消及 transport-neutral 邊界。不能直接要求 `ExecuteAsync`、`Task` 或 `CancellationToken`。 |
| [APDDD1016](../../docs/diagnostics/APDDD1016.md) | 補判斷 | 實測。對明確實作 UseCase 的型別，archrules 能定位 Bus 欄位。Clippy 也辨識已指定的 Bus 型別。 | 分別判斷 transport、其他 Use Case 和允許的 outbound port，處理同角色不同型別及呼叫來源。 |
| [APDDD1017](../../docs/diagnostics/APDDD1017.md) | 專門分析 | 實測。`Job` 加上同型別的 `Alias` 與 `Job` 加上另一型別 `Inspect`，archrules 各找到兩個相異路徑。 | 以型別身分去重，核對恰好一種 Use Case，排除 Repository 和 Domain Service。相依型別數不能證明執行次數。 |

## 值物件、Adapter 與其他入口

| Diagnostic | 分組 | Clippy 或 archrules 可提供的證據 | Rust 仍須決定或實作 |
|---|---|---|---|
| [APDDD1018](../../docs/diagnostics/APDDD1018.md) | 補判斷 | 實測。Clippy 可找到 `RefCell`，archrules 可列公開欄位及 `Vec` 路徑。 | 區分值擁有權、公開可變借用、內部可變性及建構後的可觀察變更。單獨持有 `Vec` 不足以證明違規。 |
| [APDDD1019](../../docs/diagnostics/APDDD1019.md) | 補判斷 | 實測。archrules 在 `Option<Vec<Product>>` 的欄位中找到 `Product`。 | 同時辨識 VO 與 Entity，核對已支援的容器與型別別名。任意泛型出現某型別不必然代表儲存它。 |
| [APDDD1020](../../docs/diagnostics/APDDD1020.md) | 補判斷 | 實測。archrules 的 `returning` 同時選中 `&Session` 和 `Option<&Session>`。 | 辨識公開 Adapter 成員、自有方法與 port 方法，分開處理直接暴露、包裝及合法建構注入。 |
| [APDDD1021](../../docs/diagnostics/APDDD1021.md) | 不直移 | .NET 的條件是外部可見且可繼承的具體 Adapter。 | Rust struct 沒有 class 繼承。額外禁止公開 struct 或要求 sealed trait 都會改變政策。 |
| [APDDD1022](../../docs/diagnostics/APDDD1022.md) | 補判斷 | 實測。模擬背景工作 `Task::run` 的 `s.commit()` 被 Clippy 辨識，archrules 預設只查到 `Session` 的型別位置。 | 另映射 gRPC 與背景執行入口。本例未使用實際 host 或 gRPC 巨集，不能由 async 推斷角色。 |
| [APDDD1023](../../docs/diagnostics/APDDD1023.md) | 補判斷 | 實測。對 `Task`，archrules 找到 `Job::new()`、直接建立 struct 和參數三處。指定方法的 Clippy 規則只找到第一處。 | 辨認 gRPC 或背景入口中的實際建立，不能把組裝根的建構歸責入口。 |
| [APDDD1024](../../docs/diagnostics/APDDD1024.md) | 補判斷 | 實測。對同一個 `Reader`，archrules 的 `of_type` 同時選中 `Task` 與 `Api` 的欄位。 | 判斷非 HTTP 入口的依賴角色與包裝，不沿用 HTTP PureQuery 例外。 |

## Entity 與 Aggregate

| Diagnostic | 分組 | Clippy 或 archrules 可提供的證據 | Rust 仍須決定或實作 |
|---|---|---|---|
| [APDDD1025](../../docs/diagnostics/APDDD1025.md) | 補判斷 | 實測。archrules 可用 `ItemKind::Field` 與可見性篩選欄位。 | Rust 沒有 C# setter。需辨識真正的 Entity、有效可見性、可變存取和模組邊界。不得對所有公開欄位套此 ID。 |
| [APDDD1026](../../docs/diagnostics/APDDD1026.md) | 補判斷 | 實測。archrules 可找到公開 `Vec` 欄位，也會選到外層為 `Option` 的巢狀型別。 | 分別判斷 `&[T]`、`&mut Vec<T>`、轉移所有權及內部可變性。型別路徑不等於可修改原集合。 |
| [APDDD1027](../../docs/diagnostics/APDDD1027.md) | 專門分析 | 實測。Clippy 的 `disallowed_fields` 同時標出讀取 `self.id`、內部 `self.id += 1` 及外部 `account.id = 42`。archrules 預設路徑規則未回報外部寫入。 | 需辨認接收者、寫入位置與所有者。私有欄位可先由編譯器限制跨模組操作，同模組仍能寫入。 |
| [APDDD1028](../../docs/diagnostics/APDDD1028.md) | 專門分析 | 實測。archrules 限定 `Kind::Expr` 可選出直接建立 `Account` 的位置，且不含 `&Account` 參數。這一類也涵蓋關聯函式等運算式。 | 辨認 struct literal、更新語法、建立與還原角色及測試範圍。不能把所有建構或每個 `cfg` 分支當違規。 |
| [APDDD1029](../../docs/diagnostics/APDDD1029.md) | 補判斷 | 實測。Clippy 和 archrules 都能找到別名讀時，但連只取得 `SystemTime::now` 函式值也會命中。 | 先確認呼叫位置與有效 `cfg`。排除同名方法及傳入時間值。直接路徑規則沒有追到 helper 內的間接讀時。 |
| [APDDD1030](../../docs/diagnostics/APDDD1030.md) | 現成子集 | 實測。archrules 的 `of_type` 分別列出 `Account::timer` 與 `Scheduler::timer`，可用完整擁有者路徑區分同名欄位。 | 只檢查明列 Entity 與指定時鐘路徑的交集，排除 Scheduler。工廠參數、泛型、trait object 與間接持有需另驗。 |
| [APDDD1031](../../docs/diagnostics/APDDD1031.md) | 現成子集 | 實測。archrules 的 `taking` 選出 `Account::check` 與 `Scheduler::check`，兩者第二個業務參數才是 `&Clock`。 | 限於指定方法與時鐘路徑。區分建構、一般方法、trait 實作與傳入時間值，不能只按 `Clock` 尾碼篩選。 |
| [APDDD1032](../../docs/diagnostics/APDDD1032.md) | 補判斷 | 實測。archrules 能選出 async 方法，Clippy 可辨識 `File` 與指定檔案 API。 | 另處理推斷區域型別、已知 I/O、Repository 與訊息角色。async 簽章和執行 I/O 是兩種不同證據。 |

## 判斷邊界

- **角色來源**　樣本的 `Account` 明寫 `impl Entity`，另一個型別經 `impl<T: Local> Entity for T` 取得同一契約。兩者都通過編譯，archrules 的 `implementing` 只列第一個。角色未被辨識時保留證據缺口。
- **分析範圍**　編譯器、Clippy、archrules 各自看到不同的宣告與使用。先確認目標、條件編譯、來源位置與語意，才將同一問題的多處引用合併。若找不到目標、只取得候選或未支援對應形狀，不能回報已全面檢查。
- **共用編號**　沿用 [Diagnostic 定義](../../docs/diagnostics/README.md)與[角色政策](../../docs/product/analyzer-policy.md)。Rust 的新條件若改變適用對象、違規含義或修正方式，先保留工具的原始名稱或提出獨立規則，不藉用相近的 APDDD 編號。
