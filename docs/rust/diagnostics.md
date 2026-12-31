# Rust 診斷的判定範圍

看到 `APDDD1008` 時，先看 `subject` 是誰，再確認 `targets` 裡有沒有實際使用的儲存庫。相同的 `Store` 出現在資料轉換函式和應用服務裡，只有前者屬於這條規則的檢查範圍。

Rust `0.1.0` 候選版對 28 條規則提供部分檢查，另外 [4 條尚未實作](#尚未涵蓋的行為)。每條規則沿用[共用目錄](../../rules/catalog.xml)的編號、規則組（Profile）與預設嚴重性。[Rust 映射](../../rules/rust/bindings.xml)記錄判定機制、訊息、目標與測試。下表的編號會連到各篇的 Rust 案例。C# 的設定、抑制方式與語法例外只適用於 .NET。

## 先設定角色

- [使用方式與設定](getting-started.md)說明單一 crate 和 workspace 的路徑。`roles` 的鍵是下表中的角色，值是完整宣告路徑的清單。目標是 trait 時，分析器也會使用能確認的實作關係。
- 一條路徑必須對應到一個有效宣告。領域型別、交付入口、`projection`、`dispatch-handler` 需要 `struct` 或 `enum`，`event-state` 需要 trait，`mapper` 和 `persistence-mapper` 也可以指定獨立函式。支援的角色見[設定結構](../../rules/rust/configuration.schema.json)。
- `dispatch-handler` 同時具有 `handler` 角色。`aggregate-repository` 和 `query-repository` 都屬於 `repository`。`event-sourced-aggregate` 也屬於 `aggregate`。反過來，只標記 `repository` 並不會替你選擇聚合儲存庫或查詢儲存庫。
- [參考契約](contracts.md)可提供角色證據。分析器比對 trait 實作與該套件在 Cargo 清單裡的一般相依，包含明確更名的相依。專案內同名的 trait 不會自動啟用檢查。自有契約可用 `roles` 指定。
- 除非另有說明，下表列出多個相依目標時，會檢查其中已映射的部分。有多項相依卻只映射一項時，其他項目仍未評估。

| 已辨識的參考契約 | 自動提供的角色 |
|---|---|
| `DomainEntity`、`AggregateRoot`、`ValueObject` | 分別對應 `entity`、`aggregate`、`value-object` |
| `EventState`、`EventSourcedAggregate` | 前者對應 `event-sourced-aggregate`，後者對應 `aggregate`。狀態轉換檢查跟隨持有狀態的型別。 |
| `UseCase`、`AggregateRepository`、`QueryRepository` | 分別對應 `use-case`、`aggregate-repository`、`query-repository` |
| `DomainEventDispatcher`、`IntegrationEventPublisher` | 分別對應 `domain-event-dispatcher`、`integration-event-publisher` |

要重現表裡的例子，可以先讀 [Shop 的角色設定](../../src/rust/crates/archprecept-analyzers-core/tests/fixtures/shop/roles.json)。[應用與入口範例](../../src/rust/crates/archprecept-analyzers-core/tests/fixtures/shop/src/boundaries.rs)和[寫入位置範例](../../src/rust/crates/archprecept-analyzers-core/tests/fixtures/shop/src/changes.rs)各有獨立的角色設定，請參考[應用測試](../../src/rust/crates/archprecept-analyzers-core/tests/application.rs)與[寫入測試](../../src/rust/crates/archprecept-analyzers-core/tests/mutation.rs)。[契約辨識測試](../../src/rust/crates/archprecept-analyzers-core/tests/model.rs)則使用[另一個 crate](../../src/rust/crates/archprecept-analyzers-core/tests/fixtures/contracts/src/lib.rs)。

## 實體與值物件

下表的實體含 `entity` 和 `aggregate`。`APDDD1009` 只檢查 `event-sourced-aggregate`。

| 診斷 | 會指出的位置與限制 |
|---|---|
| [APDDD1003](../diagnostics/APDDD1003.md#rust-的判定與限制) | 實體內的型別、trait 約束或運算式路徑引用 `db-context`，包括直接建立及關聯函式。 |
| [APDDD1009](../diagnostics/APDDD1009.md#rust-的判定與限制) | 在事件轉換之外直接指派或複合指派 `self` 欄位。正式 `EventState` 或已映射的 `event-state` trait 中，允許單一事件參數的 `when`。 |
| [APDDD1018](../diagnostics/APDDD1018.md#rust-的判定與限制) | `value-object` 的對外公開欄位、從可變接收者直接提供可變借用的無參數方法，以及能辨識的 `Cell`、`RefCell`、`Mutex`、`RwLock` 欄位。 |
| [APDDD1019](../diagnostics/APDDD1019.md#rust-的判定與限制) | `value-object` 的結構或列舉欄位持有已映射的實體。只儲存獨立 ID 不觸發。 |
| [APDDD1025](../diagnostics/APDDD1025.md#rust-的判定與限制) | 可從 crate 外存取的實體結構公開欄位。這是外部可以寫入的介面，無須已有寫入呼叫。 |
| [APDDD1026](../diagnostics/APDDD1026.md#rust-的判定與限制) | 實體公開欄位持有已知可變集合、陣列或可變切片，或無其他參數的方法從 `&mut self` 回傳其可變借用。回傳擁有所有權的 `Vec` 和唯讀切片不算。 |
| [APDDD1027](../diagnostics/APDDD1027.md#rust-的判定與限制) | 外部函式或方法直接指派已明列實體型別的參數欄位，包括複合指派。單純取值或比較不觸發。 |
| [APDDD1028](../diagnostics/APDDD1028.md#rust-的判定與限制) | 在實體之外以結構初始值直接填入欄位。儲存庫與明列的 `persistence-mapper` 可用這種方式重建實體。一般 `mapper` 沒有這項例外。 |
| [APDDD1029](../diagnostics/APDDD1029.md#rust-的判定與限制) | 實體直接呼叫 `std::time::SystemTime::now`、`chrono::Utc::now` 或 `chrono::Local::now`。只取得函式值和傳入時間值都不觸發。 |
| [APDDD1030](../diagnostics/APDDD1030.md#rust-的判定與限制) | 結構或列舉欄位持有 `clock`，或建立實體的關聯函式接受 `clock`。會檢查回傳自身、`Option` 的內容與 `Result` 的成功值。 |
| [APDDD1031](../diagnostics/APDDD1031.md#rust-的判定與限制) | 有接收者的實體方法接受 `clock`，包含可定位的 trait 實作。函式指標的參數與 `PhantomData` 不視為持有時鐘。 |
| [APDDD1032](../diagnostics/APDDD1032.md#rust-的判定與限制) | 實體的 `async fn`、能辨識的 `impl Future`、指定檔案或網路 API、已映射的儲存庫、`bus`、事件分派、發布或 `outbox-port` 參考。內建 API 清單見 Rust 映射的 `Target`。 |

## 應用操作、儲存與轉換

| 診斷 | 會指出的位置與限制 |
|---|---|
| [APDDD1001](../diagnostics/APDDD1001.md#rust-的判定與限制) | `aggregate-repository` 的公開方法限於 `find_by_id`、`save` 及可辨識的建構操作。`query-repository` 會檢查已知的寫入動詞及已對應的實體回傳值。寫入動詞按第一段名稱比對，例如 `purge_items` 的 `purge`。自訂儲存庫的完整簽章仍要另外核對。 |
| [APDDD1008](../diagnostics/APDDD1008.md#rust-的判定與限制) | `mapper` 的型別、trait 約束或運算式路徑引用 `repository`、`use-case` 或 `handler`。 |
| [APDDD1010](../diagnostics/APDDD1010.md#rust-的判定與限制) | `use-case` 或 `handler` 以欄位或方法參數引用 `service-locator`。 |
| [APDDD1011](../diagnostics/APDDD1011.md#rust-的判定與限制) | 同一 `handler` 的 `handle` 或 `handle_async` 操作中，第一個業務參數分別出現命令和查詢。需要同時映射 `command` 和 `query`。 |
| [APDDD1012](../diagnostics/APDDD1012.md#rust-的判定與限制) | `use-case` 或 `handler` 內直接建立 `repository`，包括可定位且回傳自身的 `new` 呼叫。 |
| [APDDD1013](../diagnostics/APDDD1013.md#rust-的判定與限制) | `projection` 對已知的 `db-context` 或 `db-set` 參數、欄位直接呼叫已宣告的 `add`、`add_async`、`update`、`remove`。`db-context` 還會檢查 `save_changes` 和 `save_changes_async`。 |
| [APDDD1015](../diagnostics/APDDD1015.md#rust-的判定與限制) | `use-case` 缺少或有多個公開 `execute`、缺少接收者、使用型別或常數泛型、業務參數超過一個、輸入輸出含 `transport`，或同時有處理入口。受檢 trait 還會查其他公開方法。沒有要求 `async` 或 .NET 的取消權杖。 |
| [APDDD1016](../diagnostics/APDDD1016.md#rust-的判定與限制) | `use-case` 欄位或參數依賴其他 `use-case`、`bus` 或 `transport`。 |
| [APDDD1017](../diagnostics/APDDD1017.md#rust-的判定與限制) | `dispatch-handler` 的欄位和參數沒有指向恰好一種 `use-case`，或又依賴 `repository`、`domain-service`。同一個 Use Case 型別只計一次。需要先提供可辨識的 Use Case。 |
| [APDDD1020](../diagnostics/APDDD1020.md#rust-的判定與限制) | 對外公開的 `repository`、`domain-event-dispatcher`、`integration-event-publisher` 或 `outbox-port` 在欄位或非建構方法簽章直接暴露 `db-context` 或 `db-set`。未遞迴檢查任意泛型。 |

## HTTP 與背景服務

| HTTP 的 `controller` | `grpc-service` 或 `background-service` | 會指出的位置 |
|---|---|---|
| [APDDD1005](../diagnostics/APDDD1005.md#rust-的判定與限制) | [APDDD1022](../diagnostics/APDDD1022.md#rust-的判定與限制) | 直接引用 `db-context` 的型別、約束或運算式路徑。 |
| [APDDD1006](../diagnostics/APDDD1006.md#rust-的判定與限制) | [APDDD1023](../diagnostics/APDDD1023.md#rust-的判定與限制) | 直接建立 `handler` 或 `use-case`。單純持有建構函式值不算建立。 |
| [APDDD1014](../diagnostics/APDDD1014.md#rust-的判定與限制) | [APDDD1024](../diagnostics/APDDD1024.md#rust-的判定與限制) | 建構操作的參數直接依賴 `handler`、`bus`、`domain-event-dispatcher`、`domain-service`、`repository` 或 `query-service`。沒有命中仍無法證明實際呼叫路徑通過 Use Case。 |

## 尚未涵蓋的行為

[APDDD1002](../diagnostics/APDDD1002.md#rust-的判定與限制) 的 `IServiceProvider`、[APDDD1004](../diagnostics/APDDD1004.md#rust-的判定與限制) 的 `ApiControllerAttribute`、[APDDD1007](../diagnostics/APDDD1007.md#rust-的判定與限制) 的靜態類別，以及 [APDDD1021](../diagnostics/APDDD1021.md#rust-的判定與限制) 的外部繼承限制都依賴 .NET 特定條件。

這四個編號不能直接填入 `rules`、`disabledRules` 或 `severity`。透過規則組選到這類規則，且有對應的受檢主體時，`skipped` 會列出 `not-implemented`。如果沒有任何檢查能執行，就會回傳未評估錯誤。請依[退出碼和報告內容](getting-started.md#判讀報告)判讀。

分析器結合 archrules 的宣告與參考、syn 的語法位置，排除可辨識的測試程式。它能處理部分型別別名、明確的泛型約束、`where`、已知標準容器和來源唯一的重新匯出。

欄位寫入與持久化呼叫只檢查方法本體最外層能直接確認的陳述式。區域變數更名、條件區塊、自訂容器、巨集、部分有條件的 trait 方法、間接呼叫與編譯器型別推斷都可能造成漏報。角色對應錯誤也可能造成誤報。看到 `candidate: true` 時先確認引用指向哪個宣告。
