# 用 Rust 檢查架構邊界

如果訂單只需要知道「現在是否已過期」，可以讓呼叫端傳入時間，讓訂單專心做比較。要怎麼找出哪些訂單仍然自己讀取系統時間？先用 `cargo-archprecept` 掃描一個範例，看看診斷會出現在哪一行。

Rust `0.1.0` 是本機候選版，尚未發布至 crates.io。命令列工具和架構測試都使用 `archprecept-analyzers-core`。兩種方式都能指定自己的型別，可以先試用分析器，需要共用介面時再選用[五個參考契約](contracts.md)。

## 跑一次範例

準備含 Cargo 的 stable Rust 工具鏈，保留整個原始碼庫。分析核心在建置時會讀取 `rules/` 下的檔案。第一次執行需要能取得 `Cargo.lock` 指定的相依套件，或先備妥對應快取。[工作區清單](../../src/rust/Cargo.toml)使用 Rust 2024 edition，宣告最低版本為 1.88，這個宣告本身無法證明已在 1.88 或各平台通過驗收。執行整套開發檢查時還會用到 rustfmt 和 Clippy。

從原始碼庫根目錄執行下列指令。先跑測試，再用 [Shop 範例](../../src/rust/crates/archprecept-analyzers-core/tests/fixtures/shop/src/lib.rs)試一次命令列工具。

```sh
cd src/rust
cargo test --workspace --locked
cargo run --locked -p cargo-archprecept -- check crates/archprecept-analyzers-core/tests/fixtures/shop --config crates/archprecept-analyzers-core/tests/fixtures/shop/roles.json --json
```

最後一個命令預期回傳 `1`。讀取標準輸出的 JSON 就能看到檢查結果。`cargo run` 可能另外在標準錯誤輸出列出子程序的退出碼。

[roles.json](../../src/rust/crates/archprecept-analyzers-core/tests/fixtures/shop/roles.json) 把 `Order` 指定為實體，`View` 指定為資料轉換者，並列出持久化型別、時鐘和儲存庫。這次可以從 `checks` 看到五種診斷。

| 診斷 | 在範例裡看到的程式碼 |
|---|---|
| `APDDD1003`、`APDDD1030` | `Order` 的兩個欄位分別持有資料庫工作階段與時鐘。 |
| `APDDD1008` | 負責轉換資料的 `View` 持有儲存庫。 |
| `APDDD1029` | `Order::run` 呼叫了三次 `SystemTime::now`。`let _f = Time::now;` 只保留函式，沒有呼叫，所以只有三個位置。 |
| `APDDD1031` | `run` 另外從參數取得時鐘。只移除欄位，這一筆仍會出現。 |

把上一個命令的 `roles.json` 換成同目錄的 [clean.json](../../src/rust/crates/archprecept-analyzers-core/tests/fixtures/shop/clean.json)，退出碼會變成 `0`。原來的 `Order` 沒有改動。以下設定只要求對 `Clean` 執行 `APDDD1029`，這個型別直接接收時間值。

```json
{
  "rules": ["APDDD1029"],
  "roles": { "entity": ["crate::domain::Clean"] }
}
```

## 掃描自己的專案

將上例的角色改成專案內的完整型別路徑，存成受檢專案根目錄的 `archprecept.json`。在 `src/rust` 執行 `cargo build --locked -p cargo-archprecept`，將 Cargo 目標目錄的 `debug` 子目錄加入這次終端的 `PATH`，即可使用 [Cargo 子命令](https://doc.rust-lang.org/cargo/reference/external-tools.html#custom-subcommands)。沿用預設輸出位置時，PowerShell 可以在 `src/rust` 執行下列指令。

```powershell
$env:PATH = (Resolve-Path ./target/debug).Path + [IO.Path]::PathSeparator + $env:PATH
```

如果另外設定過 `CARGO_TARGET_DIR`，請改用該目錄底下的 `debug`。也可以直接指定執行檔路徑，例如在 Windows 用 `.\target\debug\cargo-archprecept.exe check <目錄>`。

以下假設目前目錄的上一層有 `orders` 專案，另外準備的 `orders.json` 放在目前目錄。請替換成自己的路徑。

```sh
cargo archprecept --version
cargo archprecept schema > archprecept.schema.json
cargo archprecept check ../orders
cargo archprecept check ../orders --config orders.json --json
```

省略目錄時使用目前目錄。指定 `--config` 時，路徑相對於執行命令的目錄。省略時讀取受檢目錄下的 `archprecept.json`。若沒有這份預設檔，會以 `{}` 嘗試辨識參考契約。明列不存在的設定檔會回報錯誤。`schema` 會輸出這一版內嵌的 [JSON Schema](../../rules/rust/configuration.schema.json)。

### 單一 crate 與 workspace

省略 `members` 時只掃描一個 crate，路徑以 `crate::` 開頭。要檢查工作區（workspace）時，在 `members` 列出相對於工作區根目錄的成員目錄。清單至少要有一項，使用 `/` 分隔，不要重複，也不能包含 `.` 或 `..` 路徑段。型別路徑以 Rust 程式碼裡的 crate 名稱開頭，例如 `order-service` 通常寫成 `order_service`。所選成員裡必須找得到指定的型別、trait 和模組。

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

如果只想檢查模組之間的相依方向，設定 `forbiddenDependencies` 就可以了。`from` 和 `to` 必須是兩個不同且存在的模組，同一方向只列一次。這項檢查使用 `archprecept::forbidden_dependency`，沒有對應的 APDDD 編號。同一組相依可能涉及多處匯入、型別參考和模式比對。

例如，在 `src/rust` 執行下列命令，省略 `--config` 後會讀取 Shop 內建的 [archprecept.json](../../src/rust/crates/archprecept-analyzers-core/tests/fixtures/shop/archprecept.json)。`domain` 引用了 `application::Command`，預期回傳 `1`。

```sh
cargo run --locked -p cargo-archprecept -- check crates/archprecept-analyzers-core/tests/fixtures/shop --json
```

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

在 `src/rust` 把這段內容存成 `orders.json`，就能沿用原本的 Shop 範例。傳入 `--config orders.json` 時，`APDDD1030` 會出現在 `skipped`，原因是 `disabled`。`APDDD1029` 的等級會改成 `Error`。從方法參數取得時鐘的 `APDDD1031` 仍然會出現。

- `rules` 明列要執行的檢查，必須提供對應的受檢角色和必要的目標。`profiles` 依[共用規則目錄](../../rules/catalog.xml)選取一組規則。可選 `core`、`ddd`、`web-api`、`delivery`、`adapters`、`event-sourcing`、`messaging`、`framework` 和 `legacy`。Rust 不會自動替自訂型別選取 `legacy`。
- 支援的參考契約會額外啟用對應的預設檢查，不會因為選了另一個 Profile 就消失。辨識過程可能在受檢目錄執行 `cargo metadata --no-deps --frozen`。只使用自有型別時，請同時設定 `roles` 與 `rules` 或 `profiles`。
- `disabledRules` 可停用規則組或契約帶入的預設檢查。同一編號不能重複，也不能同時出現在 `rules` 與 `disabledRules`。`severity` 只改變顯示等級，可用 `Info`、`Warning` 或 `Error`。這三個欄位都只接受已實作的 Rust 診斷。
- `target` 可填 `host` 或平台 triple。`features` 可給 `["audit"]` 等清單，`[]` 表示全部關閉。省略時，工具可能掃到多個條件分支。這些值由使用者指定，工具不會重建完整的 Cargo 相依解析。

`schema` 能協助檢查欄位名稱與資料格式。型別是否存在、規則和停用清單是否互相衝突，以及是否有可執行的檢查，仍要實際執行 `check`。保留專案的編譯、測試與 [Clippy 設定](https://doc.rust-lang.org/clippy/configuration.html)。本命令不會啟動 Clippy，`#[allow(clippy::...)]`、C# 的 `#pragma` 和 .NET 的 XML 設定都不會停用 Rust 規則。

## 判讀報告

先從 `checks` 確認 `diagnostic`、受檢主體 `subject` 和相依目標 `targets`，再看 `findings`。檔名相對於受檢目錄，行、欄從 1 起算。`activation` 依序以明列規則（`configuration`）、規則組（`profile`）、參考契約（`contract`）標示選取原因。

有共用編號時，`document` 是原始碼庫內的相對路徑，例如 [docs/diagnostics/APDDD1029.md](../diagnostics/APDDD1029.md)。先讀該頁的 Rust 說明，再對照[Rust 判定範圍](diagnostics.md)。模組相依檢查省略 `document`，`ruleId` 為 `null`。

`skipped` 中的 `disabled` 表示設定停用，`no-mapped-target` 表示缺少必要的相依目標，`not-implemented` 表示規則組選到尚未實作的規則。沒有辨識出受檢主體的規則可能完全不在報告內。若沒有任何檢查能執行，會回傳錯誤，不會得到一份空的成功報告。

| 退出碼 | 含義 |
|---|---|
| `0` | 已執行的檢查沒有命中。另查 `skipped` 及尚未映射的角色。 |
| `1` | 至少一筆確認命中，且沒有待確認的引用。`Info` 或 `Warning` 也會產生這個狀態。 |
| `2` | 設定或載入失敗、沒有可執行的檢查時，JSON 會有 `status: "not-evaluated"` 和 `reason`。如果拿到的是檢查報告，請找 `candidate: true` 的引用。即使同時有確認命中的項目，仍以 `2` 回報。 |

## 從 cargo test 執行

假設 Rust 專案與 ArchPrecept 放在同一個父目錄，可在受檢 crate 的 `Cargo.toml` 加入開發相依。依本機目錄調整路徑。

```toml
[dev-dependencies]
archprecept-analyzers-core = { path = "../ArchPrecept/src/rust/crates/archprecept-analyzers-core" }
```

假設 `src/lib.rs` 宣告了 `pub struct Order;`，請在該 crate 的根目錄建立 `archprecept.json`。

```json
{"rules":["APDDD1029"],"roles":{"entity":["crate::Order"]}}
```

接著建立 `tests/architecture.rs`。這裡先確認訂單確實受檢，再確認有沒有命中。只檢查 `is_clean()` 會漏掉只執行其他規則的情況。

```rust
#[test]
fn architecture() {
    let report = archprecept_analyzers_core::check(
        env!("CARGO_MANIFEST_DIR"),
        include_str!("../archprecept.json"),
    ).expect("architecture checks could not run");
    assert!(report.checks.iter().any(|check|
        check.diagnostic == "APDDD1029" && check.subject == "crate::Order"
    ));
    assert!(report.is_clean(), "{report:#?}");
}
```

在該 crate 執行 `cargo test --test architecture`，測試應通過。在 `src/lib.rs` 加入下列方法再跑一次，斷言應失敗，報告會指出讀取時間的位置。

```rust
impl Order {
    pub fn expired(&self, deadline: std::time::SystemTime) -> bool {
        std::time::SystemTime::now() >= deadline
    }
}
```

讓呼叫端取得現在時間並傳入，同一份設定就能驗證這個修改。請用下面的方法取代前例。

```rust
impl Order {
    pub fn expired(&self, now: std::time::SystemTime, deadline: std::time::SystemTime) -> bool {
        now >= deadline
    }
}
```

測試重新通過代表此處已不再直接讀時。到期當下究竟算不算過期，仍要用業務測試確認。單獨執行 `cargo build` 不會執行這個架構測試。
