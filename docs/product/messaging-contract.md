# CT-004：Messaging 責任、相依與使用

假設訂單成立後要通知出貨系統。出貨系統只需要看得懂這筆事件，訂單系統才需要知道怎麼交給訊息代理程式。兩邊都可以參考訊息契約，只有要發布事件的一方需要發布介面。

以下說明 [.NET 0.3.1](../releases/0.3.1.md#取得套件)。Rust 候選版的 `IntegrationEventPublisher<E>`、`publish_with_delivery` 和訊息識別碼型別，請看 [Rust 訊息發布](https://github.com/YuChia-Wei/ArchPrecept/blob/main/docs/rust/contracts.md#訊息發布)。[設計理由](rule-design-rationale.md#application)

## 套件與型別歸屬

| 套件／來源 | 型別 | 責任 |
|---|---|---|
| `ArchPrecept.Contracts.Messaging` | `IIntegrationEvent`、`IRequestContract` | 發送端與接收端共用的訊息契約 |
| `ArchPrecept.Contracts.Application.Messaging` | `IIntegrationEventPublisher`、`IntegrationMessageDelivery` | 應用層發布整合事件的介面和傳遞參數 |
| 套件內的 `samples/Messaging/Host` | `MessagingTransportOptions`、`MessagingTransportProfile` | 示範應用程式主機如何選擇傳輸方式與讀取設定，僅附原始碼。 |

`ArchPrecept.Contracts.Application.Messaging` 只依賴 `ArchPrecept.Contracts.Messaging`。名稱雖然包含 `Application`，安裝時不會一併取得 `ArchPrecept.Contracts.Application`。兩個訊息套件都不需要領域契約、事件溯源、分析器、組態套件或訊息代理程式的開發套件。

`IIntegrationEvent` 表示其他系統需要知道的業務事實。`OccurredOn` 記錄實際發生時間，可能比送出時間早。若來源是領域事件，請另外決定哪些欄位適合對外交換。

`IRequestContract` 用來標示跨系統請求。如何執行請求、配對回應或取消操作，仍要由雙方約定。實作這個介面不會自動註冊使用案例或訊息處理程式。

<a id="發布-port-的語意"></a>
## 發布介面會傳遞哪些資料

應用程式透過 `IIntegrationEventPublisher` 呼叫 `PublishAsync`。只傳入 `IIntegrationEvent` 時，轉接器收到事件本身。需要傳遞訊息識別碼和選用的分割鍵時，可以再傳入 `IntegrationMessageDelivery`。

**兩參數的預設實作會忽略傳遞參數。** 它只把原事件交給單參數方法一次，並傳回該方法的 `Task`。若需要利用 `MessageId` 排除重複訊息，或利用 `PartitionKey` 選擇傳送位置，轉接器必須實作兩參數多載，將它們轉成所用傳輸機制的設定。分割鍵只是分組提示，本身不會決定 Kafka 的實際分割區。

在發布工作結束前，請讓事件內容保持不變。介面沒有 `CancellationToken`，也不會自動重試。若轉接器擲出例外或傳回失敗的 `Task`，呼叫端仍要處理錯誤。正常完成時，能否確認訊息已保存、代理程式已收到或接收端已處理，取決於實際的交付約定。

### 重試時如何比較傳遞參數

重送同一筆訊息時應保留原來的 `MessageId` 和 `PartitionKey`。`IntegrationMessageDelivery` 是 C# 記錄型別（`record`）。兩個欄位都相同時，兩個 `Equals` 多載和 `==` 都回傳 `true`，`!=` 回傳 `false`。分割鍵區分大小寫，`null` 和空字串也不同。

下面刻意改變分割鍵，示範為什麼識別碼相同時，兩筆傳遞參數仍可能不同。可在參考了 `ArchPrecept.Contracts.Application.Messaging` 的主控台專案中，將這段程式放入 `Program.cs`。

```csharp
using System;
using ArchPrecept.Contracts.Application.Messaging;

var messageId = Guid.NewGuid();
var first = new IntegrationMessageDelivery(messageId, "north");
var retry = first with { };
var changed = first with { PartitionKey = "south" };
var (id, key) = changed;
Console.WriteLine(retry == first);                 // True
Console.WriteLine(changed.MessageId == messageId); // True
Console.WriteLine(changed == first);               // False
Console.WriteLine(id == messageId && key == "south"); // True
```

接收端要約定識別碼的有效範圍、保留多久，以及如何判斷重複交付。`GetHashCode()` 供雜湊集合使用，可能碰撞，跨程序也未必相同。`ToString()` 的偵錯文字包含分割鍵，記錄前請先確認能否留下這項資料。傳送訊息時，請分別對應兩個屬性。

## 傳輸設定的責任

[MessagingTransportOptions.cs](../../samples/Messaging/Host/MessagingTransportOptions.cs) 放在套件的 `samples/Messaging/Host/` 目錄。檔案裡的 `MessagingSample.Host` 型別是可複製的範例原始碼，沒有編入訊息契約組件。

範例從 `Messaging:Profile` 選擇傳輸方式。`FromConfiguration` 只檢查所選方式需要的欄位。這個設定和分析器用來選擇規則組的 `profiles` 無關。

| `Messaging:Profile` | 要提供的設定 | 範例檢查到哪裡 |
|---|---|---|
| `InMemory` | 無須連線字串 | 能讀取選定的設定。 |
| `Kafka` | `Messaging:Kafka:ConnectionString` | 必須是非空白字串，沒有驗證伺服器是否可用。 |
| `RabbitMq` | `Messaging:RabbitMq:ConnectionString` | 必須是使用 `amqp` 或 `amqps` 的絕對 URI。 |

只在選用 Kafka 並通過檢查後呼叫 `GetRequiredKafkaConnectionString()`。同樣地，`GetRequiredRabbitMqUri()` 只適用於已驗證的 RabbitMQ 設定。使用其他傳輸方式時，這些值可能不存在。

範例在記憶體內提供測試設定，不會連線。實際採用時，將需要的類別放進自己的主機或轉接器專案，由該專案引用組態套件並註冊服務。

## 採用方式

1. 只要交換事件或請求，安裝 `ArchPrecept.Contracts.Messaging` 即可。需要發布事件時，改為直接安裝 `ArchPrecept.Contracts.Application.Messaging`，由 NuGet 帶入訊息契約。
2. 在轉接器實作傳送、傳遞參數對應、錯誤處理與重試策略。需要交易式寄件匣（Outbox）時，請另行約定業務資料和待送訊息如何一併保存。
3. 在主機完成傳輸設定與相依注入。使用實際的訊息代理程式，驗證打算提供的連線、持久化、重試、去重和分割行為。
4. 收送雙方共同確認訊息欄位、序列化格式與版本。若透過組件限定名稱還原型別，也要驗證舊資料與遷移方式。[版本政策](../releases/version-policy.md)

若使用中央套件管理、[NuGet 套件來源對應](https://learn.microsoft.com/en-us/nuget/consume-packages/package-source-mapping)、鎖定檔或容器建置，請確認直接和間接相依都能還原。主機範例直接參考 `Microsoft.Extensions.Configuration` 8.0.0，實際專案請依主機版本選擇相依。

### 執行訊息與發布範例

解開同版 `.nupkg` 後，能在 `samples/Messaging/` 找到下表的原始碼。每個練習都要在另一個空目錄放入 [NuGet.Config](../dotnet/getting-started.md#選擇還原來源)，建立獨立的主控台專案。使用 SDK 10 時可將 `net8.0` 改成 `net10.0`。

```sh
dotnet new console --framework net8.0 --no-restore
```

選擇一列，把第一個檔案的內容複製到專案的 `Program.cs`。主機範例要另外複製 `MessagingTransportOptions.cs`。在專案檔的 `<Project>` 內加入 `<ItemGroup>`，將表中的套件參考放在裡面。

| 練習 | 來源 | 直接套件參考 |
|---|---|---|
| 訊息 JSON 往返 | [Messages.cs](../../samples/Messaging/Messages.cs) | `<PackageReference Include="ArchPrecept.Contracts.Messaging" Version="[0.3.1]" />` |
| 發布多載與失敗傳遞 | [Publisher.cs](../../samples/Messaging/Publisher.cs) | `<PackageReference Include="ArchPrecept.Contracts.Application.Messaging" Version="[0.3.1]" />` |
| 主機設定 | [Host/Program.cs](../../samples/Messaging/Host/Program.cs) 和 [MessagingTransportOptions.cs](../../samples/Messaging/Host/MessagingTransportOptions.cs) | `<PackageReference Include="Microsoft.Extensions.Configuration" Version="[8.0.0]" />` |

```sh
dotnet restore --configfile NuGet.Config
dotnet run --no-restore
```

- **訊息**　`Standalone message contracts and JSON round trips passed.` 表示具體事件和請求都能序列化成 JSON 再還原，事件的 `OccurredOn` 也維持原值。
- **發布**　`Publisher overloads, metadata and failure propagation passed.` 表示只實作單參數的轉接器收到一次原事件，另有實作兩參數的轉接器也收到識別碼與分割鍵。故意回傳失敗的轉接器會讓呼叫端收到 `IOException`。
- **主機**　`Host-owned messaging configuration valid/invalid cases passed; no broker connection attempted.` 表示三種設定能依條件讀取，且會拒絕範例中的未知選項、缺漏欄位和不合規定的 RabbitMQ 位址。

若訊息還原結果不同，先核對具體型別和兩端的序列化選項。若訊息傳遞參數沒有生效，先查轉接器是否實作兩參數多載，再查底層傳輸收到的值。若主機拒絕設定，請對照上方的必要欄位。

## 可驗證行為

| 情境 | 可觀察結果 |
|---|---|
| 只安裝訊息契約 | 具體事件與請求可用 JSON 交換，無須提供發布介面或主機組態。 |
| 安裝應用層發布契約 | 還原時會帶入訊息契約。實作兩參數多載的範例會同時收到原事件與傳遞參數。 |
| 只實作單參數多載 | 從介面呼叫兩參數多載時，單參數方法收到一次事件，沒有收到傳遞參數。 |
| 轉接器回傳失敗的 `Task` | 呼叫端等待工作完成時會收到原始例外。 |
| 主機載入設定 | 範例可分別驗證選項與必要欄位，全程不需要連線。 |

上述範例能驗證呼叫、資料與錯誤的傳遞。若要確認接收順序、交付次數或代理程式的持久化結果，請另外用實際傳輸機制驗證。[傳輸設定的責任](#傳輸設定的責任)
