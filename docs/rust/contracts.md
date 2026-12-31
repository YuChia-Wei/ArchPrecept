# Rust 參考契約

Rust `0.1.0` 候選版提供五個選配契約。只做[架構分析](getting-started.md)時不必引入這些相依。從原始碼試用時，選取需要的 crate，將範例中的路徑改成相對於應用專案 `Cargo.toml` 的實際位置。

```toml
[dependencies]
archprecept-contracts-domain = { path = "../ArchPrecept/src/rust/crates/archprecept-contracts-domain" }
```

## 選擇套件

| crate | 提供的契約 | 直接相依 |
|---|---|---|
| [archprecept-contracts-domain](../../src/rust/crates/archprecept-contracts-domain/src/lib.rs) | 實體、聚合、值物件、事件與一般事件緩衝 | 無 |
| [archprecept-contracts-application](../../src/rust/crates/archprecept-contracts-application/src/lib.rs) | Use Case、聚合儲存庫、查詢 port、領域事件分派、分頁結果 | Domain |
| [archprecept-contracts-domain-event-sourcing](../../src/rust/crates/archprecept-contracts-domain-event-sourcing/src/lib.rs) | 重播、狀態轉換、待提交事件、版本確認 | Domain |
| [archprecept-contracts-messaging](../../src/rust/crates/archprecept-contracts-messaging/src/lib.rs) | 請求標記、整合事件發生時間 | 無 |
| [archprecept-contracts-application-messaging](../../src/rust/crates/archprecept-contracts-application-messaging/src/lib.rs) | 發布 port、訊息識別與分割鍵 | Messaging |

從 `src/rust` 執行 `cargo doc --workspace --locked --no-deps` 可以閱讀公開 API。這五個套件均不引入分析器、ORM、訊息代理或非同步執行環境。

## 實體、聚合與值物件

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
```

以 trait 搭配組合取代 .NET 基底類別。建構時就要能提供識別值，零可以是有效值。值物件由 `Eq` 與 `Hash` 定義等價關係，採用者負責確保兩者一致。實作 `DomainEvent` 時提供穩定的 16 位元組事件 ID 和 `SystemTime` 發生時間。不同種類的事件可以組成一個 enum。

一般實體能組合 `EventBuffer<E>`。透過 `DomainEventSource` 取得依記錄順序排列的切片。透過 `DomainEventBuffer` 新增、移除第一個相等事件或清空。借用切片不保證事件內容沒有內部可變性。

## 儲存與查詢

`AggregateRepository<A>` 的 `find_by_id` 使用 `A::Id`，找不到時回傳 `Ok(None)`。儲存失敗透過 `Err` 傳遞。`save` 接受可變借用，讓儲存端在成功後確認版本。讀取模型各自定義查詢介面，可用 `QueryRepository` 標記。`PageResult` 保留原來的項目順序、總筆數、索引和每頁大小。

`UseCase<Input>` 明列輸入、輸出和錯誤。`DomainEventDispatcher<E>` 負責程序內的事件分派。各 port 傳回可傳送的 Future，使用 Rust 的 `Result<T, E>` 或 `Result<(), E>`。執行環境、取消協議和儲存交易由採用者決定。

## 重播與提交

`EventSourced<S>` 持有一個實作 `EventState` 的狀態。只有 `when` 接受事件並改變這份狀態。應用程式可用外層領域型別封裝命令，控制哪些事件可以送進 `apply`。可執行的帳戶範例見[狀態與提交測試](../../src/rust/crates/archprecept-contracts-domain-event-sourcing/tests/behavior.rs)。

| 操作 | 已提交版本 | 待提交事件 |
|---|---|---|
| 建立實例並以 `load_from_history` 重播兩筆 | 2 | 空 |
| 用 `apply` 依序套用兩筆新事件 | 2 | 兩筆，順序不變 |
| 儲存失敗，或確認版本為 3 | 2 | 兩筆仍保留 |
| 儲存成功後呼叫 `mark_changes_as_committed(4)` | 4 | 空 |

空歷史也消耗一次重播機會。第一筆新事件之後不能再載入歷史。版本以 `u64` 計數並檢查溢位。重播或狀態轉換失敗時，狀態可能只更新了一部分，必須丟棄該實例。提交版本不符可以更正後再確認。事件儲存端仍須原子檢查預期版本並完成追加。詳見[事件生命週期設計](../product/event-sourcing-contract.md)。

## 訊息發布

`RequestContract` 與 `IntegrationEvent` 只描述資料。`IntegrationEventPublisher<E>` 的 `publish_with_delivery` 預設呼叫一次 `publish`，忽略 `IntegrationMessageDelivery`。需要使用訊息 ID 或分割鍵時，由 adapter 覆寫此方法。發布失敗會傳回呼叫端，契約沒有內建重試、去重或送達保證。詳見[訊息契約的責任分工](../product/messaging-contract.md)。
