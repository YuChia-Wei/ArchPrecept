# Rust 參考契約

如果想共用實體的識別方式，可以先參考 `archprecept-contracts-domain`。只需要檢查既有程式碼時，直接使用[架構分析器](getting-started.md)就可以了。五個參考契約都不會引入分析器，安裝契約也不會自動執行架構測試。

Rust `0.1.0` 目前從原始碼試用，尚未發布到 crates.io。假設採用端和 `ArchPrecept` 目錄放在同一層，在採用端的 `Cargo.toml` 加入需要的 crate。以下以領域契約為例，請依實際目錄調整 `path`。

```toml
[dependencies]
archprecept-contracts-domain = { path = "../ArchPrecept/src/rust/crates/archprecept-contracts-domain" }
```

## 選擇套件

| 套件與公開介面 | 什麼時候使用 | 直接相依 |
|---|---|---|
| [archprecept-contracts-domain](../../src/rust/crates/archprecept-contracts-domain/src/lib.rs) | 表達實體、聚合根、值物件與領域事件，或暫存一般實體記錄的事件。 | 無 |
| [archprecept-contracts-application](../../src/rust/crates/archprecept-contracts-application/src/lib.rs) | 定義使用案例、聚合儲存庫、查詢介面與領域事件分派，或回傳分頁結果。 | `archprecept-contracts-domain` |
| [archprecept-contracts-domain-event-sourcing](../../src/rust/crates/archprecept-contracts-domain-event-sourcing/src/lib.rs) | 重播歷史、套用新事件、讀取待提交事件及確認版本。 | `archprecept-contracts-domain` |
| [archprecept-contracts-messaging](../../src/rust/crates/archprecept-contracts-messaging/src/lib.rs) | 標記請求、表達整合事件的發生時間。 | 無 |
| [archprecept-contracts-application-messaging](../../src/rust/crates/archprecept-contracts-application-messaging/src/lib.rs) | 定義整合事件發布介面，另外傳入訊息識別碼與分割鍵。 | `archprecept-contracts-messaging` |

要在自己的程式碼直接 `use` 另一個 crate 的 trait，請把該 crate 也列入 `[dependencies]`。例如，事件溯源範例同時用到 `EventSourced` 和 `DomainEventSource`，採用端就要直接列出事件溯源和領域兩個套件。

在 ArchPrecept 的 `src/rust` 執行以下命令，可以產生公開 API 文件，並驗證各套件說明中的 Rust 範例。預設從 `target/doc/archprecept_contracts_domain/index.html` 開啟領域契約。若另有設定 Cargo 輸出目錄，請改到該目錄底下的 `doc/` 查閱。

```sh
cargo doc --workspace --locked --no-deps
cargo test --workspace --locked --doc
```

## 實體、聚合與值物件

以下程式碼可以放在採用端的 `src/lib.rs`，用 `cargo test` 驗證。Cargo 套件名稱裡的連字號，在 `use` 路徑中改用底線。

```rust
use archprecept_contracts_domain::{AggregateRoot, DomainEntity, ValueObject};

#[derive(PartialEq, Eq, Hash)]
struct OrderId(u64);
impl ValueObject for OrderId {}

struct Order {
    id: OrderId,
    version: u64,
}

impl DomainEntity for Order {
    type Id = OrderId;
    fn id(&self) -> &OrderId { &self.id }
}
impl AggregateRoot for Order {
    fn version(&self) -> u64 { self.version }
}

#[test]
fn assigned_identity_and_version() {
    let order = Order { id: OrderId(0), version: 2 };
    assert!(order.id() == &OrderId(0));
    assert_eq!(order.version(), 2);
}
```

`DomainEntity::id` 借出既有的識別值。上例在建立訂單時就提供 `OrderId`，`0` 也可以是有效值。`AggregateRoot::version` 表示已提交的版本。實作 `ValueObject` 時，需要讓相等的值產生一致的雜湊值。這裡讓編譯器從相同欄位衍生 `Eq` 與 `Hash`。

實作 `DomainEvent` 時，提供穩定的 16 位元組事件識別碼和 `SystemTime` 發生時間。若同一個聚合會處理幾種不同事件，可以用一個列舉型別包住它們。

一般實體可以持有 `EventBuffer<E>`，透過 `DomainEventSource` 依記錄順序借用事件切片。`DomainEventBuffer` 可以新增、移除第一個相等的事件或清空暫存。切片無法保證事件內部沒有可變狀態。事件溯源聚合則有自己的提交程序。

## 儲存與查詢

`AggregateRepository<A>::find_by_id` 接受 `&A::Id`。找到時取得 `Ok(Some(aggregate))`，找不到是 `Ok(None)`，讀取失敗才是 `Err`。`save` 接受 `&mut A`，讓儲存端能在寫入成功後確認版本，契約不提供交易。

多筆查詢可用自訂介面搭配 `QueryRepository` 標記。`PageResult::new` 會接手傳入的 `Vec`、保留原有順序，並記下總筆數、頁碼和每頁大小。頁碼從 0 或 1 開始、筆數是否合理，都由查詢端決定並檢查。

`UseCase<Input>` 用 `execute` 接收輸入，透過關聯型別定義輸出和錯誤。`DomainEventDispatcher<E>` 借用事件切片，在應用程式內分派事件。分派之後何時清除一般事件暫存由呼叫端負責。這些非同步操作回傳實作 `Send` 的 `Future`，完成後用 `Result` 表示成功或失敗。執行環境和取消方式由採用端決定。

## 重播與提交

`EventSourced<S>` 持有實作 `EventState` 的狀態，重播與新增事件都呼叫 `when`。外層領域型別可先確認業務條件，再交給 `apply` 套用事件。以[帳戶測試](../../src/rust/crates/archprecept-contracts-domain-event-sourcing/tests/behavior.rs)為例，重播兩筆入帳後再新增兩筆。

| 操作 | 已提交版本 | 待提交事件 |
|---|---|---|
| 建立實例並以 `load_from_history` 重播兩筆 | 2 | 空 |
| 用 `apply` 依序套用兩筆新事件 | 2 | 兩筆，順序不變 |
| 尚未確認寫入，或呼叫 `mark_changes_as_committed(3)` 收到 `VersionMismatch` | 2 | 兩筆仍保留 |
| 儲存成功後呼叫 `mark_changes_as_committed(4)` | 4 | 空 |

空歷史也用掉一次重播機會。第一次 `apply` 後再呼叫 `load_from_history` 會得到 `AlreadyStarted`。版本使用 `u64` 並檢查溢位。

- `when` 失敗時，狀態可能只更新了一部分。收到 `Transition` 或後續的 `Faulted` 時，請捨棄這個實例，用已確認的歷史重新建立。
- `VersionMismatch` 會保留目前版本與待提交事件。先向儲存端核對是否已成功追加，再用實際版本確認。若收到逾時，不能直接假定寫入失敗而重送。

檢查預期版本與追加事件要由儲存端在同一個原子操作裡完成。`mark_changes_as_committed` 只核對數字並更新記憶體狀態。可在 `src/rust` 執行 `cargo test --locked -p archprecept-contracts-domain-event-sourcing` 查看上述情境。[.NET 事件溯源契約](../product/event-sourcing-contract.md)採用不同的型別與例外處理方式。

## 訊息發布

`RequestContract` 是請求標記。`IntegrationEvent::occurred_on` 記錄事件實際發生的時間，重新發布時仍應保留原值。

應用程式呼叫 `IntegrationEventPublisher<E>::publish_with_delivery` 時，可用 `IntegrationMessageDelivery` 傳入 16 位元組的 `message_id` 和選填的 `partition_key`。預設實作會忽略這兩個值，只呼叫一次 `publish`。若訊息代理需要分割鍵或用識別碼去重，轉接器要覆寫這個方法，並自行傳遞這些值。

發布失敗會回傳給呼叫端。序列化、重試、去重、待送訊息的持久化與送達確認都要由採用端實作。可對照[發布測試](../../src/rust/crates/archprecept-contracts-application-messaging/tests/behavior.rs)和 [.NET 訊息契約](../product/messaging-contract.md)。
