# Rust 診斷的判定範圍

選用規則前，先確認受檢型別的角色和要禁止的相依。例如 `APDDD1008` 需要知道哪個函式負責轉換、哪個型別是儲存庫。同一個 `Store` 出現在 Mapper 和應用服務裡，只有前者在本規則的範圍。

`0.1.0` 候選版對共用目錄的 28 條規則提供部分檢查，另有 4 條沒有 Rust 實作。每項檢查都使用 [Catalog](../../rules/catalog.xml) 的編號與預設嚴重性。可查閱 [Rust 映射](../../rules/rust/bindings.xml)中各自的實作與測試。共用編號代表同一個設計意圖。各語言能直接辨識的程式位置仍有差異。

## 先設定角色

- [使用方式與設定](getting-started.md)說明單一 crate 和 workspace 的路徑。`roles` 的鍵是下表中的角色，值是完整宣告路徑的清單。目標是 trait 時，分析器也會使用能確認的實作關係。
- 受檢型別要能找到唯一的有效宣告。領域物件為 `struct` 或 `enum`，`mapper`、`persistence-mapper` 也能指向獨立函式。`dispatch-handler` 同時具有 `handler` 角色，`aggregate-repository` 和 `query-repository` 都屬於 `repository`，`event-sourced-aggregate` 也屬於 `aggregate`。
- [參考契約](contracts.md)可提供角色證據。分析器比對實際的 trait 實作與該套件的一般相依，包含明確更名的相依。只有同名的本地 trait 不會自動啟用檢查。自有契約可直接用 `roles`。
- 除非另有說明，下表列出多個相依目標時，會檢查其中已映射的部分。有多項相依卻只映射一項時，其他項目仍未評估。

| 已辨識的參考契約 | 自動提供的角色 |
|---|---|
| `DomainEntity`、`AggregateRoot`、`ValueObject` | 分別對應 `entity`、`aggregate`、`value-object` |
| `EventState`、`EventSourcedAggregate` | 前者對應 `event-sourced-aggregate`，後者對應 `aggregate`。狀態轉換檢查跟隨持有狀態的型別。 |
| `UseCase`、`AggregateRepository`、`QueryRepository` | 分別對應 `use-case`、`aggregate-repository`、`query-repository` |
| `DomainEventDispatcher`、`IntegrationEventPublisher` | 分別對應 `domain-event-dispatcher`、`integration-event-publisher` |

## 實體與值物件

下表的實體含 `entity` 和 `aggregate`。`APDDD1009` 只檢查 `event-sourced-aggregate`。

| 診斷 | 會指出的位置與限制 |
|---|---|
| APDDD1003 | 實體內的型別、trait 約束或運算式路徑引用 `db-context`，包括直接建立及關聯函式。 |
| APDDD1009 | 在事件轉換之外直接指派或複合指派 `self` 欄位。正式 `EventState` 或已映射的 `event-state` trait 中，允許單一事件參數的 `when`。 |
| APDDD1018 | `value-object` 的對外公開欄位、從可變接收者直接提供可變借用的無參數方法，以及能辨識的 `Cell`、`RefCell`、`Mutex`、`RwLock` 欄位。 |
| APDDD1019 | `value-object` 的結構或列舉欄位持有已映射的實體。只儲存獨立 ID 不觸發。 |
| APDDD1025 | 可從 crate 外存取的實體結構公開欄位。這是外部可以寫入的介面，無須已有寫入呼叫。 |
| APDDD1026 | 實體公開欄位持有已知可變集合、陣列或可變切片，或無其他參數的方法從 `&mut self` 回傳其可變借用。回傳擁有所有權的 `Vec` 和唯讀切片不算。 |
| APDDD1027 | 外部函式或方法直接指派已明列實體型別的參數欄位，包括複合指派。單純取值或比較不觸發。 |
| APDDD1028 | 在實體之外以結構初始值直接填入欄位。儲存庫與明列的 `persistence-mapper` 可用這種方式重建實體。一般 `mapper` 沒有這項例外。 |
| APDDD1029 | 實體直接呼叫 `std::time::SystemTime::now`、`chrono::Utc::now` 或 `chrono::Local::now`。只取得函式值和傳入時間值都不觸發。 |
| APDDD1030 | 結構或列舉欄位持有 `clock`，或建立實體的關聯函式接受 `clock`。會檢查回傳自身、`Option` 的內容與 `Result` 的成功值。 |
| APDDD1031 | 有接收者的實體方法接受 `clock`，包含可定位的 trait 實作。函式指標的參數與 `PhantomData` 不視為持有時鐘。 |
| APDDD1032 | 實體的 `async fn`、能辨識的 `impl Future`、指定檔案或網路 API、已映射的儲存庫、`bus`、事件分派、發布或 `outbox-port` 參考。內建 API 清單見 Rust 映射的 `Target`。 |

## 應用操作、儲存與轉換

| 診斷 | 會指出的位置與限制 |
|---|---|
| APDDD1001 | `aggregate-repository` 公開建構操作以外多出的非 `find_by_id`、`save` 方法。`query-repository` 則檢查已知寫入動詞與已映射的實體回傳值。正式聚合儲存庫的識別型別由編譯器檢查。 |
| APDDD1008 | `mapper` 的型別、trait 約束或運算式路徑引用 `repository`、`use-case` 或 `handler`。 |
| APDDD1010 | `use-case` 或 `handler` 在欄位或參數直接使用 `service-locator`。 |
| APDDD1011 | 同一 `handler` 的 `handle` 或 `handle_async` 以首個業務參數處理兩種角色。需要同時映射 `command` 和 `query`。 |
| APDDD1012 | `use-case` 或 `handler` 內直接建立 `repository`，包括可定位且回傳自身的 `new` 呼叫。 |
| APDDD1013 | `projection` 對已知的 `db-context` 或 `db-set` 參數、欄位直接呼叫已宣告的 `add`、`add_async`、`update`、`remove`。Context 也查 `save_changes` 及其非同步版本。 |
| APDDD1015 | `use-case` 缺少或有多個公開 `execute`、沒有接收者、使用型別或常數泛型、業務參數超過一個、輸入輸出含 `transport`，或同時有處理入口。受檢 trait 還會查額外方法。未強制套用 .NET 取消權杖。 |
| APDDD1016 | `use-case` 欄位或參數依賴其他 `use-case`、`bus` 或 `transport`。 |
| APDDD1017 | `dispatch-handler` 的欄位和參數沒有指向恰好一種 `use-case`，或又依賴 `repository`、`domain-service`。同一個 Use Case 型別只計一次。需要先提供可辨識的 Use Case。 |
| APDDD1020 | 對外公開的 `repository`、`domain-event-dispatcher`、`integration-event-publisher` 或 `outbox-port` 在欄位或非建構方法簽章直接暴露 `db-context` 或 `db-set`。未遞迴檢查任意泛型。 |

## HTTP 與背景服務

| HTTP 的 `controller` | `grpc-service` 或 `background-service` | 會指出的位置 |
|---|---|---|
| APDDD1005 | APDDD1022 | 直接引用 `db-context` 的型別、約束或運算式路徑。 |
| APDDD1006 | APDDD1023 | 直接建立 `handler` 或 `use-case`。單純持有建構函式值不算建立。 |
| APDDD1014 | APDDD1024 | 建構操作的參數直接依賴 `handler`、`bus`、`domain-event-dispatcher`、`domain-service`、`repository` 或 `query-service`。沒有命中仍無法證明實際呼叫路徑通過 Use Case。 |

## 尚未涵蓋的行為

`APDDD1002` 的 `IServiceProvider`、`APDDD1004` 的 `ApiControllerAttribute`、`APDDD1007` 的靜態類別，以及 `APDDD1021` 的外部繼承限制依賴 .NET 特定條件。這四條在 Rust 是 `not-implemented`。明列在 `rules` 時會收到設定錯誤。透過 Profile 選到有對應角色的規則時，會記錄在 `skipped`。

分析器結合 archrules 的宣告與參考、syn 的語法位置，會排除可辨識的測試程式。它能處理部分型別別名、明確的泛型約束、`where`、已知標準容器和來源唯一的重新匯出。欄位寫入與持久化呼叫只處理方法體頂層能直接確認的陳述式。區域變數更名、條件區塊、任意容器或巨集、部分條件式 trait 方法、間接呼叫與編譯器型別推斷都可能造成漏報。角色對應錯誤也會產生誤報。判讀時一併查看 `subject`、`targets`、`candidate` 和 `skipped`。
