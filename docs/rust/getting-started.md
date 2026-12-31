# 用 Rust 檢查架構邊界

Rust 版目前從 ArchPrecept 的原始碼執行。分析核心與 CLI 可搭配[五個選配契約](contracts.md)使用。可以先用命令列掃描既有專案，也可以在架構測試的 `dev-dependencies` 裡引用同一個核心。兩種方式都能指定自有型別，無須實作 ArchPrecept 的 trait。

## 跑一次範例

使用含 Cargo、rustfmt 與 Clippy 的 stable Rust。從 repository 根目錄進入 `src/rust` 後執行以下指令。

```sh
cd src/rust
cargo test --workspace --locked
cargo run --locked -p cargo-archprecept -- check crates/archprecept-analyzers-core/tests/fixtures/shop --config crates/archprecept-analyzers-core/tests/fixtures/shop/roles.json --json
```

[Shop 範例](../../src/rust/crates/archprecept-analyzers-core/tests/fixtures/shop/src/lib.rs)刻意在 `Order` 放入持久化型別、時鐘欄位及讀取時間的呼叫。[角色設定](../../src/rust/crates/archprecept-analyzers-core/tests/fixtures/shop/roles.json)也指定了使用儲存庫的 `View`。第二個命令應回傳 `1`。`cargo run` 可能在標準錯誤串流提示子程序以非零狀態結束，請從標準輸出讀取報告。在 JSON 的 `checks` 中找到 `APDDD1029`，其 `findings` 會指出三次讀時的位置。單純保存 `Time::now` 函式的那一行不會出現。

將上一個命令的 `roles.json` 換成同目錄的 [clean.json](../../src/rust/crates/archprecept-analyzers-core/tests/fixtures/shop/clean.json)。以下設定只檢查 `Clean`，沒有命中時退出碼為 `0`。

```json
{
  "rules": ["APDDD1029"],
  "roles": { "entity": ["crate::domain::Clean"] }
}
```

## 掃描自己的專案

將上例的角色改為專案中實際的完整型別路徑，把設定存成受檢專案根目錄的 `archprecept.json`。從 `src/rust` 執行 `cargo build --locked -p cargo-archprecept`。可直接執行建置出的 `cargo-archprecept check <目錄>`，或將 Cargo 目標目錄的 `debug` 子目錄加到本次終端的 PATH，使用 [Cargo 子命令](https://doc.rust-lang.org/cargo/reference/external-tools.html#custom-subcommands)。

```sh
cargo archprecept check ../orders
cargo archprecept check ../orders --config orders.json --json
```

省略目錄時使用目前目錄。指定 `--config` 時，路徑相對於執行命令的目錄。省略時讀取受檢目錄下的 `archprecept.json`。設定的欄位和資料型別見 [JSON Schema](../../rules/rust/configuration.schema.json)。

### 單一 crate 與 workspace

單一 crate 以 `crate::` 開頭。掃描 workspace 時，在 `members` 指定相對於 workspace 根目錄的套件目錄，用 `/` 分隔。路徑以 Rust 程式碼裡的 crate 名稱開頭，例如 `order-service` 通常寫成 `order_service`。選用的型別、trait 和模組都要能在所選成員中找到。

以下設定要求訂單不能引用明列的持久化型別，也不應直接讀取現在時間。它還檢查領域模組及子模組是否引用應用層。請換成自己專案的目錄和名稱。

```json
{
  "members": ["crates/order-service", "crates/storage"],
  "rules": ["APDDD1003", "APDDD1029"],
  "roles": {
    "aggregate": ["order_service::domain::Order"],
    "db-context": ["storage::Session"]
  },
  "forbiddenDependencies": [
    { "from": "order_service::domain", "to": "order_service::application" }
  ]
}
```

只檢查模組方向時，可以單獨使用 `forbiddenDependencies`。每組 `from`、`to` 都是現有模組的完整路徑。這項檢查使用 `archprecept::forbidden_dependency`，沒有對應的 APDDD 編號。同一組相依可能有多處匯入、型別參考和模式比對。判讀時先看涉及哪些模組和型別。

### 目前能檢查的範圍

下列五條規則都是**部分支援**。共用 [Rule Catalog](../../rules/catalog.xml) 定義編號、角色與預設嚴重性。[Rust 映射](../../rules/rust/bindings.xml) 指定實作機制、檢查訊息和目標。設定時明列 `rules`，不會自動套用 .NET Profile 或 XML 設定。

| Diagnostic | 受檢角色 | 能指出的位置 |
|---|---|---|
| [APDDD1003](../diagnostics/APDDD1003.md) | `entity`、`aggregate` | 明列的 `db-context` 出現在型別、trait 約束、直接建立或關聯函式路徑的位置。 |
| [APDDD1008](../diagnostics/APDDD1008.md) | `mapper` | 型別、trait 約束或運算式路徑引用明列的 `repository`、`use-case` 或 `handler`。 |
| [APDDD1029](../diagnostics/APDDD1029.md) | `entity`、`aggregate` | 直接呼叫 `std::time::SystemTime::now`、`chrono::Utc::now` 或 `chrono::Local::now`。 |
| [APDDD1030](../diagnostics/APDDD1030.md) | `entity`、`aggregate` | 結構或列舉欄位、回傳自身的建構函式參數持有 `clock`。也辨識 `Option<Self>` 和 `Result<Self, E>`。 |
| [APDDD1031](../diagnostics/APDDD1031.md) | `entity`、`aggregate` | 有 `self` 接收者的方法參數含指定的 `clock`，包含能定位的 trait 實作。 |

受檢目標須對應到唯一的有效宣告。實體和聚合可使用 `struct` 或 `enum`，Mapper 也可指定獨立函式。相依目標可以是結構、列舉或 trait。取時 API 由映射指定，其他四條至少要設定一個適用目標。時鐘辨識涵蓋直接實作、部分型別別名、明確的泛型限制和 `where` 條件。分析器會檢查已知的標準容器如 `Box`、`Arc` 與 `Option`，不把函式指標的參數或 `PhantomData` 視為持有時鐘。

archrules 提供解析過的路徑與測試程式篩選。syn 用來辨識呼叫、參數和欄位。只取得函式值不會觸發讀時診斷。可以加入 `"target": "host"` 或具體的平台 triple，並以 `"features": ["audit"]` 指定啟用的 feature，空陣列表示全部關閉。兩項省略時，工具可能同時掃到多個條件分支。這裡的清單由掃描者提供，不會模擬完整的 Cargo 相依解析。

未追蹤間接呼叫、所有重新匯出、編譯器推斷與任意巨集展開。自訂容器、條件式或 blanket impl 等情況仍可能漏報。請保留專案本來的 Cargo 測試和 [Clippy 設定](https://doc.rust-lang.org/clippy/configuration.html)。本命令不會啟動 Clippy，也不讀取其 suppression。`#[allow(clippy::...)]` 不會關閉這些架構檢查。

## 判讀報告

`--json` 會列出語言、選取的 workspace 成員與每項檢查的編號、機制、支援範圍、角色型別和目標。`findings` 的檔案相對於受檢目錄，行、欄從 1 起算。模組或型別引用會列出目標路徑，欄位與方法則列出成員路徑。

| 退出碼 | 含義 |
|---|---|
| `0` | 選取的檢查沒有命中。範圍外的角色與規則仍未評估。 |
| `1` | 至少一處命中。預設嚴重性為 Info 或 Warning 的規則也會產生此狀態。 |
| `2` | 無法完成評估。設定錯誤、無法載入或缺少角色時，JSON 會有 `status: "not-evaluated"` 和 `reason`。若找到尚待確認的引用，請查看 `candidate: true`。此時仍保留其他命中。 |

## 從 cargo test 執行

假設 Rust 專案與 ArchPrecept 放在同一個父目錄，可在受檢 crate 的 `Cargo.toml` 加入開發相依。依本機目錄調整路徑。

```toml
[dev-dependencies]
archprecept-analyzers-core = { path = "../ArchPrecept/src/rust/crates/archprecept-analyzers-core" }
```

在該 crate 建立 `tests/architecture.rs` 與根目錄的 `archprecept.json`。下面的測試會在設定無法評估、出現候選或有命中時失敗。單獨執行 `cargo build` 不會觸發這個測試。

```rust
#[test]
fn architecture() {
    let report = archprecept_analyzers_core::check(
        env!("CARGO_MANIFEST_DIR"),
        include_str!("../archprecept.json"),
    ).expect("architecture checks could not run");
    assert!(report.is_clean(), "{report:#?}");
}
```
