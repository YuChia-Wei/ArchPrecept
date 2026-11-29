# CT-005：Event Sourcing 核心契約與套件邊界

本文件定義 ArchPrecept 0.1.0-preview.2 的記憶體內事件生命週期及公開 API。[本版套件來源](../releases/0.1.0-preview.2.md#取得套件) · [事件重播與副作用隔離的規則設計理由](rule-design-rationale.md)

## 責任與相依

`ArchPrecept.Contracts.Domain.EventSourcing` → `ArchPrecept.Contracts.Domain`。
Domain、Application、Messaging、Analyzer 不反向參考 EventSourcing。
Analyzer 可獨立安裝，ES 套件也可不搭配 Analyzer 使用。

- Domain 保留一般 Entity、Aggregate、Domain Event、Value Object。
- EventSourcing 定義 Domain 聚合的擴充介面 `IESAggregateRoot<TId>`，並提供記憶體內參考實作 `EsAggregateRoot<TId>`。
- 一般及 ES 聚合均實作 `IAggregateRoot<TId>`，可作為 `IAggregateRepository<TAggregate, TId>` 的型別引數。
- APDDD1009 由 `ArchPrecept.Analyzers.Core` 提供；實際判定與限制見[規則說明](../diagnostics/APDDD1009.md)。
- Event Store、snapshot、upcasting、projection runner、checkpoint、外部事件發布均不在此契約範圍。
  完整 runtime 的獨立產品／repository 決策留待實際需求確立。

現行 APDDD1013 的 `IProjection` 是查詢端 Port；不可將更新 read model 的 ES projection handler
直接視為同一角色。

## 共同語言與不變條件

| 名稱 | 本套件語意 | 責任 |
|---|---|---|
| History | 同一聚合事件流從起點開始的完整、有序歷史 | Repository 提供；不以時間戳重新排序、不自行去重 |
| Replay | 在衍生型別初始化完成後呼叫 `LoadFromHistory`，依序執行 `When` | 每個實例最多一次，且必須早於任何新事件 |
| Pending events | 已透過 `Apply` 成功套用、尚未確認持久化的事件；由 `DomainEvents` 唯讀檢視取得 | `Apply` 加入，成功 commit 確認才清除 |
| Version | 已重播或確認提交的事件數；空流是 0；新事件尚未提交時不增加 | `int`，加法檢查溢位；不同儲存供應商的 revision 由 adapter 轉換 |
| Expected revision | Append 前所讀到的 Version | Event Store 必須原子檢查；本機版本算術不代表並行控制 |
| Commit confirmation | 呼叫 `MarkChangesAsCommitted`，版本必須等於 Version + pending count | 只在所有 pending events 已成功 append 後執行 |

Version 不是 event schema version、projection definition version、projection checkpoint、
snapshot schema version 或 integration contract version。本版不實作這些額外版本機制。

`When` 應只轉換聚合狀態，不呼叫儲存、訊息發布或其他外部副作用，也不再呼叫 `Apply`。
無法識別的事件由衍生型別明確擲回例外；基底無法判斷一個事件是否已被完整處理。
事件 payload 必須由消費端維持不可變；唯讀集合不代表深層複製事件。

重播或轉換失敗後，衍生型別的狀態可能已部分變更；基底不嘗試回滾。
它會拒絕後續 Apply、Replay、Commit，呼叫端必須丟棄實例並重新載入。
單純 commit 版本不符則保持原狀，可在釐清結果後使用正確版本確認。

此基底不支援多執行緒共用。同一實例在 append 等待期間不得再執行命令；
應先取得 pending events 陣列與 expected revision，再將整批送交 adapter。
若 append 結果未知，先依儲存端的冪等／查詢策略確認，不可盲目重送或直接清除 pending events。

## 一般 Domain 事件能力與 ES pending 的界線

| 呼叫端 | 接受的型別 | 可用操作與條件 |
|---|---|---|
| 只需識別 Entity | `IDomainEntity<out TId>` | 讀已指派的 `Id`。參考實作在尚未指派時拒絕讀取。 |
| Aggregate repository | `IAggregateRoot<out TId>` | 讀 `Id` 與 `Version`。具體 adapter 依聚合模型選擇儲存策略。 |
| 批次事件讀者 | `IDomainEventSource` | 讀 `DomainEvents`；儲存前可複製當批快照。事件物件仍由領域擁有。 |
| 一般事件緩衝的擁有者 | `IDomainEventBuffer` | 依序 Add、按相等性 Remove 第一個相符項目、處理成功後 Clear。操作只修改本機集合。 |
| ES 儲存 adapter | `IESAggregateRoot<out TId>` | 讀 identity、已提交版本及有序 pending。以該版本原子 append，成功後才呼叫 `MarkChangesAsCommitted`。版本不符時保留 pending。 |
| 實作 ES 領域命令及重建 | `EsAggregateRoot<TId>` | 子類別依 CT-005 呼叫 protected Apply、LoadFromHistory 並實作 When；失敗時依上節丟棄已失效實例。 |

這套能力分配是 ArchPrecept 對 consumer 使用方式的選擇。一般事件緩衝提供可編輯集合；ES pending 必須與已套用的狀態一致。只有一般緩衝的擁有者取得清除操作。

APDDD1009 辨識提供 When 的 ES 參考基底或精確映射的自有根。單獨實作讀取或儲存端介面並未宣告 canonical When。Analyzer-only 的自有模型仍可直接設定角色。詳見 [APDDD1009](../diagnostics/APDDD1009.md)。

## 可驗證行為

以下情境說明採用端可以觀察的重播、版本與提交行為。

| Given | When | Then |
|---|---|---|
| 歷史數量變更 +2、+3 | 初始化衍生物件後重播 | 狀態為 5、Version 為 2、pending 為空 |
| 已重播 +2 | 命令新增 +3、-1 | 狀態為 4、Version 仍為 1，pending 依序為 +3、-1 |
| Version 1、pending +3 | 成功 append 並確認 Version 2 | pending 清空；完整歷史重播與目前狀態相同 |
| Version 1、一個 pending event | 確認不符的版本 | 拒絕，版本與 pending 不變 |
| 兩個物件讀取相同 revision | 第二次 append 被儲存端拒絕 | 第二個物件不確認 commit，pending 保留 |
| 已重播或已套用新事件 | 再次載入歷史 | 拒絕，避免重複計算；空歷史也只能載入一次 |
| ES 有 pending events | 讀者取得唯讀事件檢視，儲存端確認成功 append | 讀者只能觀察；儲存端用符合的版本確認後 pending 才會清空 |
| 一般 Aggregate | 使用原有事件 mutator | 行為維持不變 |
| 未知事件、讀取歷史失敗或 When 重入 | 重播或 Apply 失敗 | 不記錄失敗事件，實例不能繼續使用 |

儲存端決定交易、並行衝突與失敗處理。採用端需用自己的儲存機制驗證這些行為。Analyzer 對 ES 基底及自有角色的判定見 [APDDD1009](../diagnostics/APDDD1009.md)。

## 採用方式

1. 加入 `ArchPrecept.Contracts.Domain.EventSourcing`，依需要選用 Analyzer；採用自有 ES 基底時不必改用此參考實作。
2. 由 `EsAggregateRoot<TId>` 衍生領域聚合。重建入口先建立已初始化物件，再呼叫受保護的 `LoadFromHistory(events)`，避免在基底建構時呼叫衍生行為。
3. 命令以 `Apply` 套用新事件，`When` 只轉換狀態；不直接呼叫一般事件 mutator。
4. Repository 以 expected revision 原子 append，確認全部 pending events 已成功持久化後，才以事件總數呼叫 `MarkChangesAsCommitted`。
5. 驗證自己的 replay、初始化、append 失敗／未知結果、並行衝突與 dispatcher 路徑；記憶體測試替身不取代真實 Event Store 驗證。

使用 Central Package Management 時，在 `Directory.Packages.props` 設定所選版本；精確列舉 Package ID 的 NuGet source mapping 須涵蓋 EventSourcing 與 Domain。套件相依宣告最低版本，未保證任意版本混搭；使用端應明確統一並驗證所選套件組合。

事件 payload、serializer 型別映射、儲存端 schema、snapshot 及資料演進由 consumer 擁有。從預覽版升級時，請依使用的事件能力對照型別表及 API 文件。[0.0.5-preview 到 0.0.6-preview 的升級紀錄](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.1.0-preview.1/docs/product/event-sourcing-contract.md#從-005-preview-升級) · [版本政策](../releases/version-policy.md)

### 執行 Basket 範例

從同版 `.nupkg` 解壓縮後，可在 `samples/EventSourcing/Program.cs` 取得 Basket 原始碼。在與來源檔分開的空目錄建立 Console 專案，並放入 [NuGet.Config](../getting-started.md#選擇還原來源)。下例使用 SDK 8／`net8.0`，SDK 10 可改用 `net10.0`。

```sh
dotnet new console --framework net8.0 --no-restore
```

把下列參考放入 csproj 的 `<ItemGroup>`，再用 [Basket 的 Program.cs](../../samples/EventSourcing/Program.cs) 取代產生的 `Program.cs`。Domain 由套件相依引入，此練習可單獨使用契約。

```xml
<PackageReference Include="ArchPrecept.Contracts.Domain.EventSourcing" Version="[0.1.0-preview.2]" />
```

```sh
dotnet restore --configfile NuGet.Config
dotnet run --no-restore
```

輸出為 `EventSourcing replay, pending events and commit contracts passed.`。程式先重播數量 +2 的歷史，再透過命令套用 +3。此時數量 5、Version 1、pending 1 筆。確認錯誤的版本 99 會擲出 `InvalidOperationException`，保留版本與 pending。範例在記憶體中模擬 append 成功後才確認版本 2，並核對 pending 清空、重播結果仍為 5。

實際儲存端若回報版本衝突，保留 pending 並依採用端策略處理衝突。若 `When` 或重播途中失敗，丟棄實例並重載。Basket 只驗證記憶體內契約，持久化與並行衝突需用實際 Event Store 驗證。

### 既有訂單如何保留歷史事件與 dispatcher

單獨採用 Analyzer 的專案可以保留自有 ES 基底，依 [APDDD1009 說明](../diagnostics/APDDD1009.md) 啟用規則及設定角色。以下範例適用於已決定改繼承 `EsAggregateRoot<Guid>`、仍須讀取舊訂單並沿用既有 dispatcher 的專案。

**沿用已儲存的事件型別。** 即使兩個 `IDomainEvent` 都宣告 `EventId` 和 `OccurredOn`，CLR 仍視為兩個介面。讓每一種會進入這條事件流的既有事件也實作套件介面，並保留具體事件原來的 namespace、組件與成員。下例示範如何調整出貨事件。

```csharp
using LegacyEvent = Shop.Domain.IDomainEvent;
using PackageEvent = ArchPrecept.Contracts.Domain.IDomainEvent;

namespace Shop.Orders.Events;

public sealed record OrderShippedDomainEvent(Guid OrderId, string Reason, DateTime OccurredOn)
    : LegacyEvent, PackageEvent
{
    public Guid EventId { get; init; } = Guid.NewGuid();
}
```

Repository 仍以原本的事件型別識別碼選取具體型別，並沿用既有 JSON 設定，從舊資料還原原本的 `EventId`、時間和內容。若有只能實作舊介面的事件，須在重播入口明確轉接並保留這些值。略過無法轉型的事件會改變重播所得的狀態與版本。

**保留公開的歷史建構子。** 以下是 `Order : EsAggregateRoot<Guid>` 的兩個建構子，沿用上例的型別別名。舊模型允許讀取空訂單的 `Guid.Empty`，因此在此明確傳入 `base(Guid.Empty)`。訂單建立事件在 `When(PackageEvent)` 中指派實際訂單 ID。

```csharp
public Order() : base(Guid.Empty) { }

public Order(IEnumerable<LegacyEvent> history) : this()
{
    LoadFromHistory(history.Cast<PackageEvent>());
}
```

**讓儲存端擁有提交確認。** 先盤點 `AddDomainEvent`、`RemoveDomainEvent`、`ClearDomainEvents` 的呼叫端。訂單命令改由 `Apply` 記錄事件，dispatcher 只讀取當批事件。若舊 repository 的泛型約束要求可編輯事件緩衝，訂單寫入 port 可以採用 `ArchPrecept.Contracts.Application.IAggregateRepository<Order, Guid>`，保留 `FindByIdAsync` 與 `SaveAsync`。

以下是 `SaveAsync` 中的順序。`store.AppendAtVersionAsync` 代表採用端的儲存操作，須以預期版本原子寫入整批事件，在交易提交後才傳回已儲存的事件總數。若同次寫入 outbox，該筆寫入也由這項交易完成。

```csharp
IESAggregateRoot<Guid> stream = order;
var expectedVersion = stream.Version;
var batch = stream.DomainEvents.Cast<LegacyEvent>().ToArray();
if (batch.Length == 0)
{
    return;
}

var committedVersion = await store.AppendAtVersionAsync(order.Id, expectedVersion, batch, cancellationToken);
stream.MarkChangesAsCommitted(committedVersion);
await dispatcher.DispatchAsync(batch, cancellationToken);
```

`ToArray()` 在開啟交易前確認整批事件皆可交給舊 dispatcher，並保留原事件物件。版本衝突時，聚合仍保有 pending events。若交易已成功、後續分派失敗，事件已持久化，應依採用端的分派策略復原。Broker 投遞與重試由採用端負責。

驗證遷移時，可讓舊程式建立訂單並提交第一個事件，再由新版讀取、出貨並提交第二個事件，最後用舊版讀回同一條事件流。核對出貨狀態、版本 `2`、待提交事件數 `0`，以及儲存中的事件識別碼、順序與時間。
