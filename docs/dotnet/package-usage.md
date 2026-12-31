# 各套件的最小使用與責任

用 ArchPrecept 檢查既有的訂單模型，只需要[安裝分析器](#analyzer-only-與自有契約)。若還想共用實體、儲存庫或訊息的型別，可以再選下方的契約套件。只安裝契約也能使用這些型別。

本頁使用 [.NET 0.3.1](../releases/0.3.1.md#取得套件)。開始前先[設定套件來源](getting-started.md#選擇還原來源)。若從 0.2.0 或更早版本升級，請先看 [0.3.0 對官方契約、角色與報告格式的變更](../releases/0.3.0.md)。預覽版的做法見 [0.1.0-preview.2 手冊](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.1.0-preview.2/docs/package-usage.md)。

五個契約套件都提供 `net8.0` 組件。以下程式片段使用 SDK 預設的隱含命名空間匯入。試用各節的類別庫範例時，請分別在空目錄建立專案，避免重複宣告 `Order` 或 `OrderAccepted`。使用 .NET SDK 10 時，可以將目標框架改成 `net10.0`。

```sh
dotnet new classlib --framework net8.0 --no-restore
```

在專案檔的 `<Project>` 內新增 `<ItemGroup>`，放入該節的 `PackageReference`。將 `Class1.cs` 的內容換成該節的 C# 程式碼。確認目錄有 `NuGet.Config` 後執行下列指令。

```sh
dotnet restore --configfile NuGet.Config
dotnet build --no-restore
```

同時安裝分析器時，實作或繼承官方契約的型別會自動套用[對應規則](../product/analyzer-policy.md#目前預設與選用)。`[0.3.1]` 固定了直接參考的版本，間接帶入的相依仍可能使用較新版。若要固定整組版本，請對相依套件也指定精確版號，核對還原結果，並讓來源對應涵蓋所有套件。

## ArchPrecept.Templates

用 `dotnet new install` 把範本安裝到 .NET SDK。可以[建立起始專案、設定多個專案或新增單一型別](templates.md#安裝範本)，也可以在 xUnit 專案中加入[組件相依測試](architecture-testing.md)。應用程式不需要參考範本套件。

## Analyzer-only 與自有契約

把 `ArchPrecept.Analyzers.Core` 加入需要檢查的專案，由編譯器載入分析器。分析器以 `netstandard2.0` 為目標，使用 Roslyn 4.8 的 API。執行應用程式時，無須載入分析器或參考契約。

```xml
<PackageReference Include="ArchPrecept.Analyzers.Core" Version="[0.3.1]" PrivateAssets="all" />
```

先執行[查詢介面的練習](getting-started.md#首次安裝與診斷驗證)。若團隊已有自己的介面，請用 `Role` 指定[完整型別名稱和組件](getting-started.md#2-明確選規則與角色)。部分檢查還能從基底類別、介面或泛型條件約束辨識角色。`Expected` 只要求記錄辨識結果。

建置時若出現 `CS8032`、`CS9057` 或 `AD0001`，先排除分析器載入或執行失敗。設定有誤時，請先處理 [APDDD0001](../diagnostics/APDDD0001.md)。接著查看 [APDDD0002](../diagnostics/APDDD0002.md) 的評估範圍和[實際回報的違規](../diagnostics/README.md)。

套件內附的 PowerShell 工具可以[彙整編譯器輸出的靜態分析結果檔（SARIF）](scope-report.md)。`applicable` 只代表符合適用條件。若規則已停用、未評估（`not-evaluated`）或沒有執行紀錄，即使沒有違規，也無法據此確認符合規則。

### 多專案共用安裝

`PrivateAssets="all"` 讓分析器留在宣告參考的專案。舉例來說，即使基礎設施專案參考了領域專案，安裝在領域專案的分析器也不會一併傳過去。

可以在這些專案的共同上層放一份 `Directory.Build.props`，讓 MSBuild 分別替各個專案加入參考。已有設定時，請參考[共用範本與合併步驟](templates.md#產生儲存庫共用設定)。以下是未使用中央套件管理時的寫法。

`Directory.Build.props`

```xml
<Project>
  <PropertyGroup>
    <ArchPreceptVersion>0.3.1</ArchPreceptVersion>
    <ArchPreceptEnabled Condition="'$(MSBuildProjectExtension)' == '.csproj' and !$(MSBuildProjectName.EndsWith('.Tests')) and !$(MSBuildProjectName.EndsWith('.Analyzers'))">true</ArchPreceptEnabled>
  </PropertyGroup>
  <PropertyGroup Condition="'$(ArchPreceptEnabled)' == 'true'">
    <WarningsAsErrors>$(WarningsAsErrors);CS8032;CS9057;AD0001</WarningsAsErrors>
  </PropertyGroup>
  <ItemGroup Condition="'$(ArchPreceptEnabled)' == 'true'">
    <PackageReference Include="ArchPrecept.Analyzers.Core" Version="[$(ArchPreceptVersion)]" PrivateAssets="all" />
    <AdditionalFiles Include="$(MSBuildThisFileDirectory)archprecept.repository.xml" />
    <AdditionalFiles Include="$(MSBuildProjectDirectory)/archprecept.project.xml" Condition="Exists('$(MSBuildProjectDirectory)/archprecept.project.xml')" />
  </ItemGroup>
</Project>
```

在同一個目錄建立 `archprecept.repository.xml`。以下範例選用四個規則組，並關閉內建命名推測。若直接執行 `dotnet new ap-repo-config` 而省略參數，只會選用 `core`。請依專案名稱調整上方 `ArchPreceptEnabled` 的條件，確認是否要排除以 `.Tests` 或 `.Analyzers` 結尾的專案。

```xml
<ArchPrecept version="1" profiles="core,web-api,adapters,delivery" namingConventions="false" />
```

各專案可以在 `.csproj` 旁加入 `archprecept.project.xml`。例如，下列設定把該專案標為基礎設施層，並沿用共用設定的規則組。其他分層可填 `domain`、`application` 或 `delivery`。只有這個專案能解析的角色也放在這一份檔案。

```xml
<ArchPrecept version="1" layer="infrastructure" />
```

若已啟用 NuGet 中央套件管理，請在生效的 `Directory.Packages.props` 加入下列項目。已有同名 `PackageVersion` 時更新原項目。共用設定則改用 `<PackageReference Include="ArchPrecept.Analyzers.Core" PrivateAssets="all" />`，移除重複指定的版本。

```xml
<ItemGroup>
  <PackageVersion Include="ArchPrecept.Analyzers.Core" Version="[0.3.1]" />
</ItemGroup>
```

執行 `dotnet restore` 後，確認各專案實際匯入的套件和 `AdditionalFiles`。子目錄已有 `Directory.Build.props` 時，尤其要核對是否匯入上層設定。[四層方案與違規驗證](getting-started.md#多專案方案的集中掛載) · [合併既有建置設定](templates.md#合併現有組建與設定)

### 在既有方案調整診斷嚴重性

例如，基礎設施層有個對外轉接器，透過公開屬性讓呼叫端取得 `DbContext`。選用 `adapters` 並辨識出該角色後，[APDDD1020](../diagnostics/APDDD1020.md#適用範圍與觸發條件) 預設會發出警告。若要讓建置因此失敗，先找出這個檔案適用的 `.editorconfig`。

從 `.cs` 所在目錄往上找，遇到 `root = true` 就停止。在涵蓋這個檔案的 `[*.cs]` 區段加入或更新下面的設定。較靠近來源檔的設定、同一檔案中排在後面的相符區段，都可能覆寫前面的同名設定。

```ini
dotnet_diagnostic.APDDD1020.severity = error
```

提高嚴重性只會改變違規發生時的處理方式。若沒有收到診斷，請先確認[規則是否啟用、型別是否符合條件](../product/analyzer-policy.md)。

這些設定可以和團隊原有的 C# 風格並存。例如，保留[既有專案的主要建構子偏好](https://github.com/YuChia-Wei/dotnet-webapi-lab/blob/f3800c1bb7217b40e18d1efa29cd45fad5415b3f/.editorconfig)，相依物件要不要分別放入 `private readonly` 欄位，仍由團隊決定。

### 在 CI 核對各專案的組件摘要

持續整合（CI）要確認每個專案都有受檢時，可以把 `APDDD0002` 從資訊提高為警告。組件摘要沒有對應的來源位置，請在 `.globalconfig` 頂層加入以下設定，不加 `[*.cs]`。已有 `is_global = true` 時，保留一次即可。

```ini
is_global = true
dotnet_diagnostic.APDDD0002.severity = warning
```

把 `.globalconfig` 放在受檢專案的共同上層，例如原始碼庫根目錄。若放在其他位置，可以在 `Directory.Build.props` 用 `GlobalAnalyzerConfigFiles` 指定檔案。[.NET 全域分析器設定檔](https://learn.microsoft.com/dotnet/fundamentals/code-analysis/configuration-files#naming)

完整重建後，將預期受檢組件逐一對照本次的 `scopeKind=assembly` 摘要。例如，[這個應用程式的九個專案](https://github.com/YuChia-Wei/dotnet-webapi-lab/blob/f3800c1bb7217b40e18d1efa29cd45fad5415b3f/README.md#L69-L73)有七個預期受檢。即使其中一個組件沒有辨識出任何角色，仍能留下 `no-recognized-roles` 摘要。若完全缺少摘要，請先確認這次有編譯該專案，再查套件、`AdditionalFiles` 和全域嚴重性設定。[自動比對範例](getting-started.md#讓-ci-指出漏掛-analyzer-的專案) · [組件狀態說明](../diagnostics/APDDD0002.md#適用範圍與觸發條件)

### 從預覽版升級 Diagnostic ID

從 `0.1.0-preview.2` 升級至 `0.1.0` 時，診斷編號已採用 `APDDD`，可以沿用當時的規則組和 XML。若來源是 `0.1.0-preview.1` 或更早的版本，請將舊的 `DBA` 前綴換成 `APDDD`，保留四位數字。規則目錄裡的識別碼（如 `AP-REPOSITORY-001`）維持原值。升到 0.3.1 還要另外核對[後續的行為變更](../releases/0.3.0.md)。

| 用途 | 更新方式 |
|---|---|
| `.editorconfig` 與建置屬性 | 將 `dotnet_diagnostic.DBA1001.severity` 改為 `dotnet_diagnostic.APDDD1001.severity`。同步更新 `NoWarn` 和 `WarningsAsErrors` 清單。 |
| 程式碼與全域抑制設定 | 更新 `#pragma warning disable`、`#pragma warning restore` 和 `SuppressMessage` 中的診斷編號。舊編號無法抑制新診斷。 |
| `archprecept.repository.xml` 與 `archprecept.project.xml` | 將規則設定中的 `id="DBA1018"` 改成 `id="APDDD1018"`。保留舊值會觸發 `APDDD0001`。 |
| SARIF 與自動化建置 | 更新篩選條件中的 SARIF `ruleId`、自訂屬性 `diagnosticId` 和日誌查詢。自訂屬性裡另一個 `ruleId` 仍使用 `AP-*`。請用新版分析器重建比較基準，歷史報告可以依四位數字對照。 |

## Domain

`ArchPrecept.Contracts.Domain` 提供實體、聚合根、領域事件和值物件的契約，不依賴其他 ArchPrecept 套件。

```xml
<PackageReference Include="ArchPrecept.Contracts.Domain" Version="[0.3.1]" />
```

假設訂單在使用者按下確認時成立。由呼叫端傳入事件識別碼和當時的時間，`Order` 就不必在執行時[自行讀取時鐘](../diagnostics/APDDD1029.md)。對新訂單呼叫一次 `Confirm` 後，`DomainEvents.Count` 是 1，清除事件後回到 0。

```csharp
using ArchPrecept.Contracts.Domain;

public sealed record OrderConfirmed(Guid EventId, DateTime OccurredOn) : IDomainEvent;

public sealed class Order : AggregateRoot<Guid>
{
    public Order(Guid id) : base(id) { }
    public void Confirm(Guid eventId, DateTime occurredOn)
        => AddDomainEvent(new OrderConfirmed(eventId, occurredOn));
}
```

`DomainEntity<TId>` 的一般建構子會拒絕 `null` 識別碼。物件關聯對應工具、反序列化程式或事件重播需要先建立實例時，可以用受保護的無參數建構子。指派前就讀取 `Id` 會擲出 `InvalidOperationException`，指派 `null` 則擲出 `ArgumentNullException`。

基底類別另外記錄是否已指派，所以零、`Guid.Empty` 和空字串能否當作識別碼，要看模型自己的規則。若資料存取工具繞過屬性直接寫入私有欄位，需要實際驗證還原後能否正確讀取 `Id`。這裡沒有驗證特定工具的整合。

例如，文件第一次寫入資料庫時才取得正整數識別碼。可以明確傳入 `base(0)` 表示尚未儲存，寫入後再由儲存庫呼叫 `AssignIdentity`。重建時也會走這條路徑。下例只允許把已經取得的正數再次指派為相同的值。這是 `Document` 自己的限制。把下面的類別接在前面的 `Order` 後即可建置。

```csharp
public sealed class Document : AggregateRoot<int>
{
    public Document() : base(0) { }

    public void AssignIdentity(int id)
    {
        if (id <= 0) throw new ArgumentOutOfRangeException(nameof(id));
        if (Id != 0 && Id != id) throw new InvalidOperationException("Document identity cannot change.");
        Id = id;
    }
}
```

只需要讀取識別碼時，可以讓程式接受 `IDomainEntity<TId>`。需要讀取事件時，用 `IDomainEventSource.DomainEvents`。一般實體可以繼承 `BufferedDomainEntity<TId>` 取得事件集合，`AggregateRoot<TId>` 已經提供這項能力。

`IDomainEventBuffer` 的 `AddDomainEvent`、`RemoveDomainEvent` 和 `ClearDomainEvents` 都只修改目前實例的集合。唯讀檢視會跟著更新，也保留原本的事件物件。事件何時分派、是否要和資料一起提交、何時清除，仍由應用程式決定。

`IValueObject` 讓分析器辨識值物件。若繼承 `ValueObject`，請提供至少一個穩定且不為 `null` 的相等性比較元件。基底類別依實際型別和元件順序比對，不會複製元件或防止內容被修改。

## Application

`ArchPrecept.Contracts.Application` 會帶入領域契約。下面的 `IOrders` 依識別碼載入及儲存訂單，`IOrderReader` 則依狀態查詢訂單清單。兩者都需要自行實作資料存取。

```xml
<PackageReference Include="ArchPrecept.Contracts.Application" Version="[0.3.1]" />
```

```csharp
using ArchPrecept.Contracts.Application;
using ArchPrecept.Contracts.Domain;

public sealed class Order : AggregateRoot<Guid>
{
    public Order(Guid id) : base(id) { }
}
public interface IOrders : IAggregateRepository<Order, Guid> { }
public sealed record OrderRow(Guid Id, string Status);
public interface IOrderReader : IQueryRepository
{
    Task<IReadOnlyList<OrderRow>> FindByStatusAsync(string status, CancellationToken cancellationToken);
}
```

`FindByIdAsync` 找不到聚合根時回傳 `null`。即使清單曾顯示訂單仍可修改，執行命令前也要重新載入，依目前狀態判斷。`SaveAsync` 遇到並行修改、取消、交易或儲存錯誤時如何處理，由儲存庫實作決定。

- `Result<T>` 記錄操作結果。先檢查 `IsSuccess`，成功時讀 `Value`，失敗時讀 `ErrorMessage`。
- `PageResult<T>` 保存清單和分頁資訊。頁碼從哪裡開始要另行約定，原清單也不會自動複製。
- `IDomainEventDispatcher` 在同一個程序內分派領域事件。若要把待發訊息和資料一起保存，請另外實作交易式寄件匣（Outbox）和後續傳送流程。

## Domain.EventSourcing

`ArchPrecept.Contracts.Domain.EventSourcing` 會帶入領域契約。讓聚合根繼承 `EsAggregateRoot<TId>`，覆寫 `When(IDomainEvent)` 來改變狀態。`LoadFromHistory` 重播完整且已排序的歷史事件，`Apply` 則處理新事件並留下待提交紀錄。

```xml
<PackageReference Include="ArchPrecept.Contracts.Domain.EventSourcing" Version="[0.3.1]" />
```

[Basket 最小執行例與失敗情境](../product/event-sourcing-contract.md#執行-basket-範例)

儲存端透過 `IESAggregateRoot<TId>` 讀取識別碼、已提交版本與依序排列的待提交事件。確認整批寫入成功後，才呼叫 `MarkChangesAsCommitted` 確認版本並清空這批事件。若轉換失敗，請捨棄該實例。

事件儲存、原子寫入、跨程序並行控制、快照、舊事件格式轉換及重試都需要自行處理。[APDDD1009](../diagnostics/APDDD1009.md) 只能指出部分直接改動狀態的位置。

## Messaging

`ArchPrecept.Contracts.Messaging` 可單獨使用。`IIntegrationEvent` 表示已發生的事，`IRequestContract` 表示希望對方處理的請求。

```xml
<PackageReference Include="ArchPrecept.Contracts.Messaging" Version="[0.3.1]" />
```

```csharp
using ArchPrecept.Contracts.Messaging;
public sealed record OrderAccepted(Guid OrderId, DateTime OccurredOn) : IIntegrationEvent;
```

請讓收送雙方約定欄位、格式和版本，使用具體訊息型別還原資料。訊息內容能否被修改、如何序列化與傳送，都要由實作決定。[JSON 序列化與還原範例](../product/messaging-contract.md#執行訊息與發布範例)

## Application.Messaging

`ArchPrecept.Contracts.Application.Messaging` 只會帶入 `ArchPrecept.Contracts.Messaging`。應用程式透過 `IIntegrationEventPublisher` 發布事件。以下範例讓呼叫端保留原本的事件和訊息識別碼，重試時可以再次傳入相同資料。

```xml
<PackageReference Include="ArchPrecept.Contracts.Application.Messaging" Version="[0.3.1]" />
```

```csharp
using ArchPrecept.Contracts.Application.Messaging;
using ArchPrecept.Contracts.Messaging;

public sealed record OrderAccepted(Guid OrderId, DateTime OccurredOn) : IIntegrationEvent;
public static class Publication
{
    public static Task PublishAsync(
        IIntegrationEventPublisher publisher, OrderAccepted accepted, Guid stableMessageId)
        => publisher.PublishAsync(accepted, new IntegrationMessageDelivery(stableMessageId));
}
```

**預設的兩參數多載只會轉交事件。** 若要使用 `MessageId` 排除重複訊息，或用 `PartitionKey` 選擇傳送位置，轉接器必須自行實作這個多載，並把值傳給底層傳輸機制。

介面沒有 `CancellationToken`。發布工作完成時，訊息代理程式是否已確認、失敗後是否重試，以及有沒有保存待送訊息，都要依轉接器的約定判斷。[多載與例外處理範例](../product/messaging-contract.md#執行訊息與發布範例)

## 隨包文件與驗證

五個契約套件的組件和同名 XML 文件位於 `lib/net8.0/`。分析器的組件與 XML 在 `analyzers/dotnet/cs/`，另有 `schemas/` 供查閱設定結構。開發工具可以讀取 XML 顯示型別和成員說明。要查診斷原因，請使用編譯器提供的說明連結或套件內的 `docs/diagnostics/`。

七個套件都附上對應版本的 `docs/`、`rules/` 和部分範例。將 `samples/EventSourcing/` 或 `samples/Messaging/` 的程式碼複製到獨立的主控台專案，即可依[購物籃](../product/event-sourcing-contract.md#執行-basket-範例)或[訊息發布](../product/messaging-contract.md#執行訊息與發布範例)的步驟練習。完整的 Products 方案、規則實作與測試請依 `.nuspec` 的 `repository` 提交識別碼取得。

目前原始碼的建置與驗證入口是 `eng/dotnet/Build-Packages.ps1` 和 `eng/dotnet/Test-PackageConsumer.ps1`。若要重現已發布的 0.3.1，該版兩個腳本都在 `eng/` 下。請先核對[版本路徑差異](getting-started.md#5-理解規則與版本範圍)和[發布紀錄](../releases/0.3.1.md)。
