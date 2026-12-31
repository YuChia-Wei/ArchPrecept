# Rust 靜態分析、套件與技術驗證

2026-12-31 完成第一階段技術驗證。現有 [Rust 原始碼](../../src/rust/Cargo.toml) 可在本機執行，尚未發布。

## 目前的產品邊界

[本機試用指南](../../docs/rust/getting-started.md)說明兩個入口與可重現的正反例。兩個 crate 都禁止上傳，版本 `0.1.0-dev.1` 只用於本機開發。契約名稱保留為候選，沒有建立空套件。採用者可以明列自有的 struct 與 trait。

| 用途 | 位置與責任 |
|---|---|
| 共用規則 | [Catalog](../../rules/catalog.xml) 與 [schema](../../rules/catalog.xsd) 保存 Rule ID、Diagnostic ID、標題、意圖、角色、種類、文件、預設 severity 和 Profile。語意相同沿用 APDDD 編號。 |
| 語言實作 | [.NET](../../rules/dotnet/bindings.xml) 和 [Rust](../../rules/rust/bindings.xml) 共用 [bindings.xsd](../../rules/bindings.xsd)。以 Diagnostic ID 連接機制、覆蓋程度、訊息、實作和測試路徑。`Target` 表示指定符號，`TargetRole` 由 consumer 映射到具體宣告。各語言負責判定演算法。 |
| Consumer | [.NET XML](../../rules/dotnet/configuration.xsd) 與 [Rust JSON](../../rules/rust/configuration.schema.json) 分開驗證。Rust 只檢查明列的規則和模組方向，沒有自動啟用 .NET Profile。 |
| .NET | 根目錄的 [Solution](../../ArchPrecept.slnx) 使用 `src/dotnet/` 和 `tests/dotnet/`。七個套件沿用原有 ID，Roslyn 讀取內嵌的共用目錄與 .NET 映射。 |
| Rust | [Cargo workspace](../../src/rust/Cargo.toml) 共用鎖檔。兩個 crate 各自存放測試。命令列和架構測試共用核心，不要求 consumer 安裝參考契約。 |
| 文件與驗證 | `docs/product/`、`docs/diagnostics/` 保存共用政策與診斷入口，`docs/dotnet/`、`docs/rust/` 分別說明使用方法。`eng/dotnet/`、`eng/rust/` 提供各自的建置入口。[跨語言對照](../../tests/conformance/Get-RuleCoverage.ps1)從目錄和映射即時計算支援程度。 |

Catalog 結構由 v1 改為 v2。直接讀 XML 的工具要改用同一版的兩份輸入，例如先讀取 `rules/dotnet/bindings.xml` 的 `diagnostic`，再連到 `rules/catalog.xml`。語言特定的 `description` 優先用於該語言的顯示訊息。.NET Analyzer 的 DiagnosticDescriptor、consumer XML 格式與原有套件內設定檔路徑維持不變。已發布的套件和標籤仍對應原始版本。

### 採用順序

先保留專案原有的 Cargo、Clippy、測試和相依樹檢查。這些做法可作為 AICF 通用基線的建議。需要限定角色和模組方向時，再選用 archrules 或 ArchPrecept。原始 Clippy 訊息保留原生 lint 名稱與 suppression，Rust 架構掃描只回報自己執行的檢查。兩邊的命中不能直接相加。

### 下一步

1. 審核初版的實際適用範圍。APDDD1003、1008、1029、1030、1031 只完成限定子集。優先蒐集萬用重新匯出、巨集、別名、條件編譯和工作區選擇造成的誤報與漏報。每次擴充先用正反例說明原本看不到的行為。
2. 依[逐條盤點](rust-diagnostics.md)挑選下一項有採用需求的能力。涉及型別代入、接收者或間接呼叫時，先確認穩定工具能提供的證據。模組方向維持獨立的 `archprecept::forbidden_dependency`，不借用 APDDD 編號。
3. 在 crate 名稱、發行數量和公開 API 確認後，依[獨立發行規劃](../releases/cicd-plan.md#rust-release)驗證實際封裝與 registry consumer。尚未承諾 crate 名稱可用性、最低 Rust 版本或跨版本相容性。

## 第一階段的工具評估

以 Clippy 辨識編譯器解析出的指定 API、欄位與型別，以 archrules 檢查模組關係和宣告。ArchPrecept 負責把使用位置對回架構角色，說明規則何時適用，以及哪些程式碼確實受檢。原始工具的候選需要先確認適用角色和觸發條件。

[逐條盤點](rust-diagnostics.md)涵蓋 32 條產品診斷。4 條能以 archrules 先做限定子集，17 條需補政策或使用位置的判斷，7 條需專門分析，4 條沒有直接移植的理由。Clippy 可單獨列出指定符號的使用位置，本次未找到只靠官方 lint 即可完整套用的產品規則。28 條有針對個別條件的實測，沒有一條據此宣告與 .NET 完全等價。

## 在 Workflow Board 看見的差異

驗證使用 ArchPrecept `9ed6786eca1ae35c07304383fe43f50d3404694e`。從 Workflow Board 取出三份已提交的 `src/`，不納入工作目錄裡的未提交內容。下文的 Board 路徑相對於 `src/`，行號以第一份開發快照為準。

| Workflow Board 快照 | 提交 | 額外 Clippy 檢查的 lib／bin 目標 |
|---|---|---:|
| 本機 main | `a9b566c9626bfe7e31219bb7e055c07301f1a43f` | 21 |
| 第一份開發快照 | `47c3a4a8862effba70e182159a5104b75d3072a0` | 22 |
| 後續開發快照 | `adceccb767135074fb42832aca47c722db9d0a5a` | 22 |

環境為 Windows x64 MSVC、Rust 與 Cargo 1.101.0、Clippy 0.1.101、[archrules 0.10.1](https://crates.io/crates/archrules/0.10.1)。本次未使用 Dylint。archrules 採預設語法分析，未啟用需要 rust-analyzer 的 `resolving_members()`，也未驗證其巨集展開行為。

三份快照的結果一致。下表列出每一版的數量。比對時按來源檔、引用種類、目標與解析結果分組，容許行號隨編輯位移。這些是各項檢查找到的程式位置，並未對 Board 套用完整 32 條規則。

| 受檢範圍 | 每版結果 | 可下的結論 |
|---|---|---|
| Board 既有檢查 | 27 個 workspace 成員通過 Clippy。原有 `Tooling/Architecture/rust.mjs` 通過 19 個產品套件與五組 Cargo 相依樹檢查。 | 既有程式碼品質與選定的套件相依條件成立。Cargo 的套件邊界無法看見同一 crate 內的方向。 |
| 五個核心的技術相依 | archrules 對指定的儲存、HTTP 和 GUI 路徑查不到直接或傳遞的禁止相依。正向對照在 `planning-sqlite` 找到直接的 `rusqlite` 和傳遞的 `libsqlite3-sys`。 | 可沿用 Board 的套件邊界檢查。不能推論所有 Entity 均無 I/O。 |
| 五處明列的 Domain 模組 | 19 處引用全在 `Delivery/DomainCore/Delivery.Rust/src/domain.rs`，含 4 個匯入、8 個型別位置與 7 個模式。 | 可確認一組 Domain → Application 相依。由採用端確認四個型別的歸屬，不計為 19 個獨立缺陷。 |
| Web API、Desktop 與儲存 | 直接搜尋 `rusqlite`、`libsqlite3_sys`、`diesel`、`sqlx` 的來源引用為 0。加入 `sqlite_support` 後有 48 處，Desktop 30 處精確引用，API 13 處精確引用與 5 處候選。 | 指向重新匯出的錯誤型別或其候選。無法據此判定直接開庫或寫入。 |
| 19 個產品套件的 lib／bin 目標 | 以獨立目錄跑指定 Clippy 政策，12 筆方法與 11 筆型別提示，五個核心均為 0。組裝層 2、Desktop 9、API 1、SQLite 支援 5、封存檔案 2、Sprint 來源 4。 | 此清單刻意包含各層。外圍取得時間、讀取檔案可能是職責內的操作。 |
| Domain 的公開欄位 | 五處模組共 116 個公開欄位，含 ProductRegistry 的 `Product` 三個。 | 未判斷每個型別是 Entity、事件或資料容器，不得批次標為 APDDD1025。 |

### 兩個值得審查的邊界

**Delivery 的輸入型別。** `Delivery/DomainCore/Delivery.Rust/src/lib.rs` 同時匯出兩層。`domain.rs` 第 1 行引用 `Attempt`、`Change`、`Observe`、`Selection`，其定義在 `application.rs`。例如第 90 行 `Observation.event` 持有 `Observe`，第 205 行接收 `Change`。反向也有 Application 引用 Domain 的情況。若這些型別描述領域事實，可考慮由 Domain 擁有。若是入口命令，則在 Application 轉換成領域輸入。先確定責任，不因檔名或引用次數要求拆 crate。

**OpenError 的來源。** `Board/Composition/WorkflowBoard.Composition.Rust/src/lib.rs` 第 35 行將 `sqlite_support::Error` 重新匯出為 `OpenError`。Web API 的 `src/lib.rs` 第 117–125 行據此對應 HTTP 錯誤，Desktop 的 `src/workspace.rs` 第 9 行也匯入此型別。若希望更換儲存端不影響入口，應討論錯誤契約的擁有者。API 第 125 行的 `board_wire::Fault::new` 甚至被列為可能來自列舉的萬用匯入，說明為何要分開顯示精確結果和候選。

另在 `WorkflowCollaboration/DomainCore/WorkflowCollaboration.Rust/src/domain/mod.rs` 第 260 行看見 `Uuid::new_v4()` 產生識別碼。若要限制領域行為使用隨機來源，需要獨立說明理由。`APDDD1029` 只管讀取現在時間，不能用它回報這一行。

### 用 Product 複核外部寫入

另取 main 的 19 個產品套件，以全新的輸出目錄及 `clippy::disallowed_fields` 指定 `product_planning::product_registry::domain::Product` 的三個欄位。對不含該型別的目標設定 `allow-invalid = true`。這是額外的角色假設，並未將 `Product` 登記為 Board 的 Entity。

21 個 lib／bin 目標共出現 80 處提示，`id` 47 處、`name` 19 處、`revision` 14 處。逐一比對後，3 處定位在欄位宣告行，其餘 77 處為取值、借用、比較或傳遞，未見直接指派給原有實體欄位。舉例來說，`state.selected = Some(p.id)` 寫入的是選取狀態。領域函式 `decide` 讀取目前的 revision，再建立新 `Product`。

因此這批提示沒有可直接認定的 [APDDD1027](../../docs/diagnostics/APDDD1027.md) 違規。對照案例的外部 `account.id = 42` 確實會被同一 lint 找到。這兩組證據只涵蓋指定欄位與本次受檢目標，未涵蓋所有可變借用、解構或間接修改。

## 哪些判斷可以信任

| 問題 | 已核對行為 | 對實作的影響 |
|---|---|---|
| 掃描是否真的載入了目標？ | `Workspace::load` 在只含整合測試的 `desktop-tests` 因缺少根檔而失敗。共六個成員沒有 lib／bin，另有兩個量測套件。以 Cargo metadata 選出 19 個產品目錄後，`Workspace::options(...).members(...)` 才成功。 | 先列出預期目標及被排除原因。載入錯誤、缺角色與無命中分開。套件載入失敗時保留原因。 |
| 萬用匯出能追到原始宣告嗎？ | 在第二份副本的 ProductRegistry，`use super::Store;` 搭配 `&impl Store` 可編譯，archrules 沒報。改成 `&impl super::Store` 有 1 處，直接匯入 `super::application::Store` 有 2 處。只調換模組宣告及匯出順序，或明列重新匯出，也會得到 2 處。 | 不能靠要求消費者改變宣告順序修補。Clippy 使用定義路徑 `product_planning::product_registry::application::Store` 能認出上述匯入與別名。還須限定呼叫端，以免誤報 Application 自身的合法使用。 |
| API 路徑等於實際執行嗎？ | 兩工具都抓到直接讀時、別名讀時，也都標出只取得 `SystemTime::now` 函式值的情形。相同名稱的自有方法和傳入時間值沒有命中。對 `s.write()` 與 `Session::write(s)`，Clippy 抓到兩者，archrules 預設只抓到後者。 | APDDD1029 需要確認確有呼叫。指定方法宜優先使用 Clippy 的型別資訊。路徑、匯入和呼叫不能互換計數。 |
| 哪些程式碼在這次建置中生效？ | Windows 下的 Clippy 略過 Linux 分支，開啟 `emit-clock` 後才看到對應位置。archrules 預設原始碼分析同時看到兩者。函式上的 `#[allow(clippy::disallowed_methods)]` 只抑制 Clippy。 | 分開報告語法掃描、編譯目標、feature 和 suppression。不要把兩份結果直接相加，也不要把抑制後無訊息視為已評估通過。 |

### 工具的分工

- **Clippy** 適合已知 API 的辨認，尤其是接收者方法和別名。用 [既有 lint 設定](https://doc.rust-lang.org/stable/clippy/lint_configuration.html#disallowed-methods)可先保護整個 crate。呼叫端若有合法例外，需從診斷位置辨認角色，不能把整份清單當成全域禁令。
- **archrules** 可重用它的模組載入、相依、`impl`、欄位及方法選取。先做 APDDD1003、1008、1030、1031 中角色與型別明確的部分。篩出候選後按完整型別路徑比對，避免同一模組中的 `Scheduler` 被當成 `Account`。
- **ArchPrecept** 維護規則適用條件、受檢範圍和報告。以 APDDD1029 為例，對 `SystemTime::now` 和 `SystemTime::now()`，archrules 都回傳 `expr`，Clippy 也都標記。此處可依工具提供的位置補讀 Rust 語法，區分名稱與呼叫。涉及型別別名、泛型代入或接收者的問題，不能只靠補讀語法解決。

### 重現檢查時的選擇

在獨立的 Board 副本使用上述工具鏈及原 `Cargo.lock`。先在 `src/` 執行既有入口。下列指令不會啟用驗證用的額外政策。

```sh
cargo clippy --workspace --all-targets --all-features --locked -- -D warnings
node Tooling/Architecture/rust.mjs
cargo metadata --locked --no-deps --format-version 1
```

額外的 Clippy 檢查將 `CLIPPY_CONF_DIR` 指向含 `clippy.toml` 的隔離目錄。對 metadata 中不在 `Tests/` 下的每個產品套件各傳一個 `-p`，在同一次 `cargo clippy` 使用 `--locked --lib --bins --all-features --no-deps`，再傳 `-- -W clippy::disallowed_methods -W clippy::disallowed_types`。以下列出等效路徑，省略每條訊息的說明文字。這是驗證用清單，未加入 Board 或 Framework。

```toml
disallowed-methods = ["std::time::SystemTime::now", "chrono::Utc::now", "chrono::Local::now", "std::fs::read"]
disallowed-types = ["std::fs::File", "std::cell::RefCell"]
```

**不要只看退出碼。** 在第一份開發快照，沿用先前選過部分套件的輸出目錄時，22 個目標有 18 個沿用產物，只見 10 筆提示。全新目錄得到 23 筆，原條件重跑時 22 個目標皆沿用產物，仍得到相同 23 個位置。不加 `--no-deps` 的對照也得到相同位置。

兩個本地套件即可重現。外層依賴內層，兩者都呼叫 `SystemTime::now()`。先用 `--no-deps -p check-outer`，再沿用相同目錄改為 `--no-deps --workspace`，只見外層。改用空目錄直接跑後者就看得到兩層。正式驗收時，範圍或政策變動須能辨識哪些產物可重用。未確認前以獨立輸出目錄複核有疑義的結果。

跨版本重用目錄也有風險。在 main 與後續快照共用的輸出目錄裡，Cargo 將 `board_composition`、`board_desktop` 函式庫判定為可沿用，但後續快照的 Desktop 目標因找不到 `Session::SNAPSHOT` 等成員而出現 `E0599`。兩份快照各自使用全新目錄重跑完整 Clippy 都通過。沒有據此認定 Board 存在編譯缺陷。

archrules 以各套件目錄相對於 workspace 的路徑選取成員。原始碼檢查排除測試程式，另用 `reading_dependencies()`、`target("x86_64-pc-windows-msvc")` 和 `Kind::Dependency`、`Kind::TransitiveDependency` 比對套件相依。僅備妥本機平台相依時，後者因缺少其他平台的 metadata 所需套件而失敗。備妥完整鎖定相依後可離線重跑，鎖檔未變。

- 核心為 `product-planning`、`delivery`、`external-sources`、`collaboration`、`work-records`。禁止的外部技術清單取自受檢版本 `Tooling/Architecture/rust.mjs` 的儲存、HTTP 及 GUI 群組。原始碼檢查另含各核心的 SQLite adapter 和 `sqlite_support`。
- Domain 選取 `product_planning::product_registry::domain`、`product_planning::product_backlog::domain`、`delivery::domain`、`external_sources::source_archive::domain` 與 `collaboration::domain` 及各自子模組，禁止引用這些位置同層的 `application` 及 `work_records::application`。五處模組涵蓋四個核心。WorkRecords 未套用此方向檢查。
- 正向對照刻意禁止 `planning_sqlite` 依賴資料庫，讀到直接的 `rusqlite` 與經它引入的 `libsqlite3_sys`。另在組裝層驗到兩處 `chrono::Utc::now()`。先確認工具抓得到已知相依和呼叫，才解讀核心的零命中。
- 對 `product_planning::product_registry::Store` 直接套用目標條件時，archrules 回傳 `PatternMatchesNothing`。這次另以宣告所在的 `application::Store` 及其模組檢查。匯出路徑找不到的那一次屬未評估，並未計入通過。

要複現重新匯出的漏報，可在另一份副本的 `ProductPlanning/DomainCore/ProductPlanning.Rust/src/product_registry/domain.rs` 加入以下兩行。保留父模組原本先宣告及匯出 `domain`、再宣告及匯出 `application` 的順序。

```rust
use super::Store;
pub fn leak(_s: &impl Store) {}
```

對載入上述成員的 `ws` 執行下列檢查，直接匯入 `super::application::Store` 可當作正向對照。

```rust
use archrules::{any_of, rule};

let result = rule("Domain should not use Application")
    .modules(any_of(["product_planning::product_registry::domain::**"]))
    .must_not_use(any_of(["product_planning::product_registry::application"]))
    .except_in_test_code()
    .evaluate(&ws);
```

## 套件分工與命名

沿用 [ArchPrecept 的獨立採用原則](../../docs/product/README.md#已確認的產品決策)。目前使用同一個 repository，分別驗證各語言的適用範圍。下列前兩個 crate 已建立，其餘五個契約逐項評估。公開發行的名稱與數量待確認。

| 時機 | crate 名稱 | 使用者取得的能力 |
|---|---|---|
| 首批函式庫 | `archprecept-analyzers-core` | 以 dev-dependency 引入，用一般 `cargo test` 執行架構測試。封裝角色、規則與結構化結果，避免公開 API 綁死 archrules 型別。 |
| 首批命令列 | `cargo-archprecept` | 依賴同一個核心，負責選取 workspace、讀入設定、呈現位置與退出狀態。無須修改採用端的 `Cargo.toml` 即可掃描。 |
| 首個契約候選 | `archprecept-contracts-domain` | 有具體跨專案需求時，再決定哪些 Entity、Aggregate 與值物件的共通條件適合用 trait 表達。不要預設所有 Aggregate 皆有版本欄位。 |
| 依個別需求評估 | `archprecept-contracts-application`、`archprecept-contracts-domain-event-sourcing` | 分開應用 port 與事件重播、待提交事件、版本責任。由採用端擁有持久化與交易。 |
| 依個別需求評估 | `archprecept-contracts-messaging`、`archprecept-contracts-application-messaging` | 訊息資料和應用層發布 port 分開，契約不保證 broker 交付。 |

兩個入口共用同一個核心。暫不建立同名門面包 `archprecept`，範本也先用文件範例，未排定 `archprecept-templates`。保留 `contracts` 能直接看出參考契約的責任。現階段只採用明確角色映射，契約套件不成為必要相依。

### 第一階段的雙入口原型

最初以兩個 `publish = false` 的本機套件和一個測試 consumer 試跑。測試只在 dev-dependencies 加入核心，`cargo tree -e normal` 沒有分析器。子命令以程序內 PATH 找到 `cargo-archprecept`，未安裝。這兩個入口透過 `cargo test` 與 `cargo archprecept check <目錄>` 共用同一段限定 `Product` 的路徑檢查，並未整合完整 Clippy 流程。

| 測試輸入 | 架構測試 | CLI 原型 |
|---|---|---|
| 比較傳入時間值，另有無關同名方法與合法外層取時 | 通過 | 0，沒有命中 |
| 指定型別內三處直接或別名讀時 | 預期失敗，列出三處位置 | 1，三處檔案、行、欄與測試相同 |
| 不存在指定的模組與型別 | 預期失敗，保留映射原因 | 2，未評估 |

以 [Cargo 子命令](https://doc.rust-lang.org/cargo/reference/external-tools.html#custom-subcommands)發行時，必要的是執行檔名稱 `cargo-archprecept`。套件採同名可讓安裝與使用方式容易辨識。若分成兩個公開套件，先發布核心，再讓 CLI 宣告可由 registry 取得的核心版本。套件名稱與數量確認前，以本機 path 相依驗證即可，無須先建立 crates.io 帳號。一般 `cargo build` 不會自動執行這兩個入口。要讓編譯器直接檢查必要簽章，採用端可選用具體的 trait。現階段不在 `build.rs` 內啟動巢狀 Cargo，也未驗證 IDE 即時診斷。
