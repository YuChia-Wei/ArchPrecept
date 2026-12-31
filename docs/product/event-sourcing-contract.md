# CT-005：Event Sourcing 核心契約與套件邊界

購物籃原本有兩件商品，這次再加三件。此時查詢購物籃會看到五件，但新事件可能還沒存進資料庫。若現在就把事件清掉，下一次重播只會還原成兩件。這是事件溯源（Event Sourcing）把「改變狀態」和「確認寫入」分開的原因。

本頁以 [.NET 0.3.1](../releases/0.3.1.md#取得套件) 說明事件重播、待提交事件與版本確認。可以先[執行購物籃範例](#執行-basket-範例)。Rust 候選版用 `EventSourced<S>` 包住狀態，版本是 `u64`，錯誤處理方式也不同，請看 [Rust 的重播與提交](https://github.com/YuChia-Wei/ArchPrecept/blob/main/docs/rust/contracts.md#重播與提交)。

## 責任與相依

安裝 `ArchPrecept.Contracts.Domain.EventSourcing` 時，NuGet 會帶入 `ArchPrecept.Contracts.Domain`。領域、應用、訊息契約和分析器都不依賴事件溯源套件。已經有自己的事件溯源模型時，可以只安裝分析器。

- 一般實體、聚合根、領域事件和值物件由 `ArchPrecept.Contracts.Domain` 提供。
- 事件溯源套件提供儲存端介面 `IESAggregateRoot<TId>`，以及在記憶體內管理狀態和事件的基底類別 `EsAggregateRoot<TId>`。
- 一般聚合根與事件溯源聚合根都實作 `IAggregateRoot<TId>`，可搭配 `ArchPrecept.Contracts.Application` 的 `IAggregateRepository<TAggregate, TId>`。
- [APDDD1009](../diagnostics/APDDD1009.md) 由 `ArchPrecept.Analyzers.Core` 提供。採用事件溯源套件本身不會執行檢查。

事件儲存、快照、舊事件格式轉換、投影更新、投影進度與外部事件發布，都由採用端整合。是否另建完整的執行環境，仍待具體需求確認。[APDDD1013](../diagnostics/APDDD1013.md) 的 `IProjection` 指的是提供查詢的介面。需要寫入讀取模型的投影更新程式，請另外指定它的責任，避免套用唯讀查詢規則。

## 共同語言與不變條件

| 名稱 | 本套件語意 | 責任 |
|---|---|---|
| 歷史事件 | 同一聚合從第一筆開始的完整事件，依儲存順序排列 | 儲存庫依原順序提供，不按時間戳記重新排序或自行刪除重複項目。 |
| 重播 | 衍生型別初始化後呼叫 `LoadFromHistory`，依序執行 `When` | 每個實例最多一次，必須在套用任何新事件前完成。 |
| 待提交事件 | `Apply` 已成功套用，但還沒確認寫入的事件 | 透過 `DomainEvents` 讀取，成功確認提交後才會清除。 |
| `Version` | 已重播或已確認提交的事件數。空事件流是 0，新增事件時暫不增加。 | 型別為 `int`，累計時會檢查溢位。儲存端若使用不同的版本編號方式，由轉接器換算。 |
| 預期版本 | 寫入前讀到的 `Version` | 儲存端必須在同一個原子操作內比對預期版本並寫入整批事件。 |
| 確認提交 | 呼叫 `MarkChangesAsCommitted`，傳入值必須等於原版本加上待提交事件數。 | 只有在確知整批寫入成功後才能確認。方法本身不會寫入資料。 |

`Version` 只計算這條事件流中的事件。事件格式、投影定義、投影進度、快照格式和整合訊息的版本需要另外管理。

**重播會再次呼叫 `When`。** 如果在裡面寄送通知，讀取舊訂單時就可能再次通知顧客。請讓 `When` 只更新聚合狀態，不寫入資料庫、不發布訊息，也不再呼叫 `Apply`。遇到未知事件，衍生類別應主動擲出例外，因為基底類別無法判斷事件是否處理完整。[狀態轉換的設計理由](rule-design-rationale.md#domain)

遇到失敗時，先分辨錯誤發生在哪一步。

- 列舉歷史事件或執行 `When` 時擲出例外，狀態可能已部分改變。基底類別不會回復先前狀態，並拒絕再套用、重播或確認提交。請捨棄實例，從已確認的歷史重建。
- 只是在確認提交時傳入錯誤版本，原版本與待提交事件會保留。核對儲存結果後，可以用正確的版本再確認。
- 儲存端拒絕寫入或回應逾時時，先確認是否真的寫入。若結果未知，依儲存端提供的查詢或防重複寫入機制處理，避免直接重送或清掉事件。

同一個實例不支援並行操作。請先複製當批事件清單並取得預期版本，等待寫入期間不要再執行命令。唯讀檢視和複製的陣列都保留原本的事件物件，事件內容應維持不變。

<a id="一般-domain-事件能力與-es-pending-的界線"></a>
## 一般領域事件與待提交事件有什麼差別

| 呼叫端 | 接受的型別 | 可用操作與條件 |
|---|---|---|
| 只要取得實體識別碼 | `IDomainEntity<out TId>` | 讀取 `Id`。參考實作在尚未指派時會拒絕讀取。 |
| 儲存聚合根 | `IAggregateRoot<out TId>` | 讀取 `Id` 和 `Version`。一般聚合根的版本由領域模型或儲存端維護。 |
| 讀取當批事件 | `IDomainEventSource` | 從 `DomainEvents` 取得唯讀檢視，必要時另存當批清單。 |
| 編輯一般事件集合 | `IDomainEventBuffer` | `AddDomainEvent` 依序加入，`RemoveDomainEvent` 移除第一筆相等的事件，`ClearDomainEvents` 清空集合。 |
| 儲存事件溯源聚合根 | `IESAggregateRoot<out TId>` | 先讀取識別碼、版本和待提交事件。儲存成功後，呼叫 `MarkChangesAsCommitted` 確認。 |
| 實作事件溯源命令與重建 | `EsAggregateRoot<TId>` | 衍生類別呼叫受保護的 `Apply` 或 `LoadFromHistory`，覆寫 `When` 更新狀態。 |

一般聚合根可以自行編輯事件集合，加入事件也不會自動遞增版本。事件溯源聚合根的待提交事件必須和已套用的狀態一致，因此不提供單獨移除或清空事件的操作。

[APDDD1009](../diagnostics/APDDD1009.md) 會核對 `When` 的覆寫關係。使用自有基底類別時，請將宣告可覆寫 `When` 的型別指定為 `event-sourced-aggregate`，並啟用規則。只實作 `IESAggregateRoot<TId>` 仍沒有宣告這個方法。

## 可驗證行為

以下的數量變化用正負數表示，例如 `+3` 代表加入三件商品。已提交的版本計算事件筆數，和購物籃裡的商品數量無關。

| 起點 | 操作 | 預期結果 |
|---|---|---|
| 歷史有 `+2` 和 `+3` | 初始化後重播 | 數量 5，版本 2，沒有待提交事件。 |
| 已重播 `+2` | 依序套用 `+3`、`-1` | 數量 4，版本仍為 1，兩個待提交事件依序保留。 |
| 版本 1，有一筆 `+3` | 儲存成功並確認版本 2 | 待提交事件清空。從完整歷史重新建立的數量和目前相同。 |
| 版本 1，有一筆待提交事件 | 以 2 以外的版本確認 | 擲出 `InvalidOperationException`，版本與待提交事件不變。 |
| 兩個實例讀到同一版本 | 第一個已寫入，儲存端拒絕第二個 | 第二個實例不應確認提交，待提交事件保留。 |
| 已重播或套用過新事件 | 再次載入歷史 | 拒絕，第一次重播的是空歷史也一樣。 |
| 讀者已取得 `DomainEvents` 檢視 | 儲存端成功寫入並確認正確版本 | 原來的唯讀檢視也會變空。要保留該批清單，須在確認前複製。 |
| 一般 `AggregateRoot<TId>` | 直接編輯事件集合 | 僅影響目前集合，不會改動版本。 |
| 重播時列舉出錯，或 `When` 擲出例外 | 操作中斷 | 失敗的事件不會加入待提交集合。請捨棄該實例。 |

重播或轉換期間再次要求套用事件，基底類別會拒絕。如果例外從 `When` 傳出，該實例也會失效。儲存端的交易、衝突和逾時處理則要用實際採用的機制驗證。

## 採用方式

1. 加入 `ArchPrecept.Contracts.Domain.EventSourcing`。需要靜態檢查時，再安裝分析器。
2. 讓聚合根繼承 `EsAggregateRoot<TId>`。重建時先完成衍生物件的初始化，再呼叫 `LoadFromHistory(events)`，避免在基底類別建構期間使用尚未初始化的欄位。
3. 命令先確認業務條件，再呼叫 `Apply`。歷史和新事件共用 `When` 來更新狀態。
4. 儲存庫以原版本為條件，一次寫入整批事件。確認儲存成功後，用新的事件總數呼叫 `MarkChangesAsCommitted`。
5. 用實際儲存和分派機制測試重播、寫入失敗、結果未知、版本衝突和分派失敗等情境。

使用 NuGet 中央套件管理時，在 `Directory.Packages.props` 指定版本。若逐一指定套件來源，請涵蓋事件溯源和領域兩個套件。相依宣告只指定最低版本，採用時請使用同一版並核對還原結果。

事件內容、序列化型別對應、儲存格式、快照和舊資料轉換都由採用端維護。從預覽版升級時，請對照上方型別表和該版本的 API 文件。[0.0.5-preview 到 0.0.6-preview 的升級紀錄](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.1.0-preview.1/docs/product/event-sourcing-contract.md#從-005-preview-升級) · [版本政策](../releases/version-policy.md)

### 執行 Basket 範例

解開同版 `.nupkg`，從 `samples/EventSourcing/Program.cs` 取得購物籃範例。在另一個空目錄放入 [NuGet.Config](../dotnet/getting-started.md#選擇還原來源) 並建立主控台專案。下例使用 SDK 8，使用 SDK 10 時可將 `net8.0` 換成 `net10.0`。

```sh
dotnet new console --framework net8.0 --no-restore
```

在專案檔的 `<Project>` 內新增 `<ItemGroup>`，放入下列參考，再用[購物籃範例](../../samples/EventSourcing/Program.cs)取代產生的 `Program.cs`。NuGet 會帶入領域契約，不用另裝分析器。

```xml
<PackageReference Include="ArchPrecept.Contracts.Domain.EventSourcing" Version="[0.3.1]" />
```

```sh
dotnet restore --configfile NuGet.Config
dotnet run --no-restore
```

成功時會印出 `EventSourcing replay, pending events and commit contracts passed.`。程式先重播一筆 `+2`，接著套用 `+3`。此時數量 5，版本仍是 1，待提交事件有一筆。

範例先故意確認版本 99。捕捉到 `InvalidOperationException` 後，它會核對版本和待提交事件都沒有改變，再於記憶體模擬寫入成功，確認版本 2。最後檢查待提交事件已清空，重新播放兩筆歷史後數量仍為 5。範例沒有連線到事件儲存服務。

<a id="既有訂單如何保留歷史事件與-dispatcher"></a>
### 如何保留既有訂單的歷史事件與分派器

只想檢查既有的事件溯源模型時，可以保留原來的基底類別，依 [APDDD1009](../diagnostics/APDDD1009.md) 設定角色。以下是已經決定繼承 `EsAggregateRoot<Guid>` 時的整合片段。它們假設專案已有訂單、舊事件介面、儲存庫與事件分派器，無法直接放進前面的購物籃專案執行。

**先讓新舊程式都能辨識事件。** 兩個 `IDomainEvent` 即使都有 `EventId` 和 `OccurredOn`，仍然是不同的 .NET 介面。讓每種會進入這條事件流的事件都實作套件介面，並保留原有的型別名稱、命名空間、組件和成員。以下用出貨事件示範。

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

儲存庫仍用原本的事件型別識別碼選取具體型別，沿用原有的 JSON 設定。範例中的 `Guid.NewGuid()` 只用來替新事件建立識別碼。讀取舊資料時，請確認還原出的 `EventId`、時間和內容都和原始資料一致。若舊格式缺少必要欄位，先決定轉換方式，避免每次重播產生不同的識別碼。

**保留既有的歷史建構子。** 下面兩個建構子放在 `Order : EsAggregateRoot<Guid>` 內，沿用上述型別別名，並匯入 `System.Linq`。舊模型允許讀取空訂單的 `Guid.Empty`，因此明確傳入 `base(Guid.Empty)`。重播訂單建立事件時，由 `When(PackageEvent)` 指派實際識別碼。

```csharp
public Order() : base(Guid.Empty) { }

public Order(IEnumerable<LegacyEvent> history) : this()
{
    LoadFromHistory(history.Cast<PackageEvent>());
}
```

`Cast<PackageEvent>()` 要求每筆舊事件都實作套件介面。若有事件無法直接轉型，請在重播入口逐筆轉換，保留識別碼、內容和順序。直接過濾掉這些事件會改變重建後的狀態和版本。

**由儲存庫確認提交。** 先找出原來呼叫 `AddDomainEvent`、`RemoveDomainEvent` 和 `ClearDomainEvents` 的地方。訂單命令改用 `Apply`，分派器只讀取當批事件。若舊儲存庫要求聚合根有可編輯的事件集合，可改用 `ArchPrecept.Contracts.Application.IAggregateRepository<Order, Guid>`，保留 `FindByIdAsync` 和 `SaveAsync`。

以下是 `SaveAsync` 的操作順序。`store.AppendAtVersionAsync` 代表應用程式自己的儲存方法，須在同一個原子操作中核對版本並寫入整批事件，交易提交後才傳回事件總數。若需要交易式寄件匣（Outbox），待送訊息也要在同一筆交易內寫入。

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

`ToArray()` 會在寫入前確認每個事件都能轉成 `LegacyEvent`，並保留原物件供舊分派器使用。版本衝突時，聚合仍保有待提交事件。如果已成功提交，後續的分派卻失敗，應依分派策略復原，避免把同一批事件再寫進歷史。

驗證遷移時，可以用舊版建立訂單並提交第一個事件，再由新版讀取、出貨和提交第二個事件，最後用舊版讀回同一條事件流。核對出貨狀態、版本 2、待提交事件數 0，以及每筆事件的識別碼、順序與發生時間。
