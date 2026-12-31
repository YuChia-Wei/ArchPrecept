# 用 Rust 檢查架構邊界

Rust `0.1.0` 候選版可從 ArchPrecept 的原始碼執行，尚未發布至 crates.io。分析核心與 CLI 可搭配[五個選配契約](contracts.md)使用。可以先用命令列掃描既有專案，也可以在架構測試的 `dev-dependencies` 裡引用同一個核心。兩種方式都能指定自有型別，無須實作 ArchPrecept 的 trait。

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
cargo archprecept --version
cargo archprecept schema > archprecept.schema.json
cargo archprecept check ../orders
cargo archprecept check ../orders --config orders.json --json
```

省略目錄時使用目前目錄。指定 `--config` 時，路徑相對於執行命令的目錄。省略時讀取受檢目錄下的 `archprecept.json`。若沒有這份預設檔，會以 `{}` 嘗試辨識參考契約。明列不存在的設定檔會回報錯誤。`schema` 會輸出這一版內嵌的 [JSON Schema](../../rules/rust/configuration.schema.json)。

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

### 選取規則與設定嚴重性

可從[診斷範圍](diagnostics.md)查詢每條規則需要哪些角色。下例用 `ddd` 選取實體相關檢查，額外指定 `APDDD1003`，略過持有時鐘的規則，並將直接讀時列為錯誤。

```json
{
  "profiles": ["ddd"],
  "rules": ["APDDD1003"],
  "disabledRules": ["APDDD1030"],
  "severity": { "APDDD1029": "Error" },
  "roles": {
    "entity": ["crate::domain::Order"],
    "db-context": ["crate::data::Session"],
    "clock": ["crate::data::Clock"]
  }
}
```

這份設定可以直接套用在 Shop 範例。`APDDD1030` 會出現在 `skipped`，有接收者的方法傳入時鐘仍會觸發 `APDDD1031`。

- `rules` 啟用指定檢查。明列規則需要受檢角色與適用的目標。`profiles` 依[共用目錄](../../rules/catalog.xml)展開選取範圍，沒有對應主體的規則不會執行。可用的名稱是 `core`、`ddd`、`web-api`、`delivery`、`adapters`、`event-sourcing`、`messaging`、`framework` 和 `legacy`。
- 支援的參考契約會額外啟用對應的預設檢查，不會因為選了另一個 Profile 就消失。辨識過程可能在受檢目錄執行 `cargo metadata --no-deps --frozen`。只使用自有型別時，請同時設定 `roles` 與 `rules` 或 `profiles`。
- `disabledRules` 可停用 Profile 或契約帶入的規則。不能將相同編號同時列在 `rules` 與 `disabledRules`。`severity` 可設為 `Info`、`Warning` 或 `Error`，只會改變顯示等級。
- `target` 可填 `host` 或平台 triple。`features` 可給 `["audit"]` 等清單，`[]` 表示全部關閉。省略時，工具可能掃到多個條件分支。這些值由使用者指定，工具不會重建完整的 Cargo 相依解析。

保留專案的編譯、測試與 [Clippy 設定](https://doc.rust-lang.org/clippy/configuration.html)。本命令不會啟動 Clippy，也不讀取其 suppression。`#[allow(clippy::...)]` 不會關閉架構檢查。Rust 的 JSON 設定與 .NET consumer 的 XML 各自生效。

## 判讀報告

`--json` 會列出語言、選取的 workspace 成員與每項檢查的編號、機制、支援範圍、角色型別和目標。`findings` 的檔案相對於受檢目錄，行、欄從 1 起算。模組或型別引用會列出目標路徑，欄位與方法則列出成員路徑。`activation` 的 `configuration`、`profile`、`contract` 分別代表明列檢查、規則組和契約預設。

`skipped` 若有資料，請逐項查看原因。`disabled` 是設定停用，`no-mapped-target` 代表缺少相依角色，`not-implemented` 表示該規則還沒有 Rust 實作。沒有映射任何受檢主體的角色不會出現在清單中。完全沒有檢查可執行時，命令回傳 `2`。

| 退出碼 | 含義 |
|---|---|
| `0` | 已執行的檢查沒有命中。另查 `skipped` 及尚未映射的角色。 |
| `1` | 至少一處命中。預設嚴重性為 Info 或 Warning 的規則也會產生此狀態。 |
| `2` | 無法完成評估。設定錯誤、無法載入或缺少角色時，JSON 會有 `status: "not-evaluated"` 和 `reason`。若找到尚待確認的引用，請查看 `candidate: true`。此時仍保留其他命中。 |

## 從 cargo test 執行

假設 Rust 專案與 ArchPrecept 放在同一個父目錄，可在受檢 crate 的 `Cargo.toml` 加入開發相依。依本機目錄調整路徑。

```toml
[dev-dependencies]
archprecept-analyzers-core = { path = "../ArchPrecept/src/rust/crates/archprecept-analyzers-core" }
```

在該 crate 建立 `tests/architecture.rs` 與根目錄的 `archprecept.json`。下面的測試會在設定無法評估、出現候選或有命中時失敗。`is_clean()` 只看實際執行的檢查，需要特定規則時另核對 `checks` 和 `skipped`。單獨執行 `cargo build` 不會觸發這個測試。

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
