# 各套件的最小使用與責任

官方契約預設檢查、角色映射和報告格式的升級影響見 [0.3.0 版本說明](../releases/0.3.0.md)。

本頁使用 **0.3.1**。套件來源、認證、SDK 8／10 與 AdditionalFiles 接線見[安裝指南](getting-started.md)。[0.3.1 套件來源](../releases/0.3.1.md#取得套件) · [Preview.2 固定手冊](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.1.0-preview.2/docs/package-usage.md)

以下五個 Contracts 套件都提供 `lib/net8.0/` 資產，可用 `net8.0` 或 `net10.0` 練習。每個範例使用獨立專案。建立專案並在 csproj 的 `<ItemGroup>` 內加入該節的 `PackageReference`。Domain 與 Application 範例可直接放進 Class Library 建置，Event Sourcing 與 Messaging 的執行例使用 Console 專案。下列範例使用一般 SDK implicit usings。

```sh
dotnet new classlib --framework net8.0 --no-restore
dotnet restore --configfile NuGet.Config
dotnet build --no-restore
```

請在加入套件參考、範例程式及 [NuGet.Config](getting-started.md#選擇還原來源) 後執行 restore 與 build。同時安裝 Analyzer 時，實作或繼承官方契約的型別會自動套用[對應規則](../product/analyzer-policy.md#目前預設與選用)。在中央版本管理專案中，將 `[0.3.1]` 寫入 `Directory.Packages.props` 的 `PackageVersion`，專案的 `PackageReference` 省略 Version。NuGet 的傳遞相依宣告最低版號，若需鎖定整組套件，可在相依套件也使用精確版本，並核對還原後的套件清單。Source mapping 請涵蓋實際使用的直接及傳遞套件。

## ArchPrecept.Templates

以 `dotnet new install` 安裝 `ArchPrecept.Templates` 0.3.1 至 SDK，依 SDK 版本指定精確版號。可建立 starter、生成多專案共用設定、逐項新增 Domain／Application 型別與入口，也可為測試專案產生直接組件依賴測試。[範本使用指南](templates.md#安裝範本) · [直接組件依賴測試](architecture-testing.md)

## Analyzer-only 與自有契約

編譯完成後，可用套件內的 PowerShell 工具彙整受管專案的 Roslyn SARIF。[評估範圍報告與 JSON 範例](scope-report.md)

只加入 `ArchPrecept.Analyzers.Core` 即可檢查自有模型，無 Contracts runtime 相依。Analyzer 以 `netstandard2.0` 編譯，使用 Roslyn 4.8 API。套件由相容的編譯器載入。

```xml
<PackageReference Include="ArchPrecept.Analyzers.Core" Version="[0.3.1]" PrivateAssets="all" />
```

角色可沿介面、基底與 generic constraint 傳遞。用 `Expected` 宣告需要辨識的型別與角色，並核對實際 Diagnostic。[可執行的 Analyzer-only 範例](getting-started.md#首次安裝與診斷驗證) · [完整 metadata name 與 assembly 的自有契約設定](getting-started.md#2-明確選規則與角色) · [設定契約](../product/analyzer-policy.md)

建置後先處理 APDDD0001、CS8032／CS9057／AD0001，再判讀實際 Diagnostic 與 APDDD0002 scope。`applicable` 只表示宣告適用；`not-evaluated`、停用及零 Diagnostic 都不是完整合規證明。每條規則的理由、正反例、修正及 suppression 見[手冊](../diagnostics/README.md)。

### 多專案共用安裝

`PrivateAssets="all"` 讓 Analyzer 只供宣告套件參考的專案編譯使用。基礎層安裝的 Analyzer 不會隨 `ProjectReference` 傳給 Infrastructure 或 Delivery；單獨安裝 Contracts 也只提供對應 API。要集中掛載，在所有目標專案的共同上層放入 `Directory.Build.props`，讓 MSBuild 在評估每個專案時各自加入套件參考。可從 `ap-repo-config` 生成，或在沒有 CPM 的方案直接使用下列設定。[生成及安全合併](templates.md#產生儲存庫共用設定)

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

在 props 旁建立 `archprecept.repository.xml`，此例替全方案選定基礎與外圍規則。若直接執行 `dotnet new ap-repo-config` 且省略參數，生成的 XML 使用 `core` 並關閉命名慣例。可在既有 props 的 `ArchPreceptEnabled` 條件依實際專案名稱調整 `.Tests`、`.Analyzers` 排除項目。

```xml
<ArchPrecept version="1" profiles="core,web-api,adapters,delivery" namingConventions="false" />
```

在各專案 `.csproj` 旁可各放一份 `archprecept.project.xml`，例如 Infrastructure 用下列內容。其他專案可同樣以 `domain`、`application` 或 `delivery` 宣告。省略 `profiles` 時沿用 repository 的設定，可在專案 XML 增加該次編譯可解析的自有角色 mapping。

```xml
<ArchPrecept version="1" layer="infrastructure" />
```

使用 CPM 時，在目標專案實際匯入的 `Directory.Packages.props` 加入下列 `<ItemGroup>` 內的 `PackageVersion`，並把共用 props 的 Analyzer 參考改成 `<PackageReference Include="ArchPrecept.Analyzers.Core" PrivateAssets="all" />`。已有同名 `PackageVersion` 時更新原項目。

```xml
<ItemGroup>
  <PackageVersion Include="ArchPrecept.Analyzers.Core" Version="[0.3.1]" />
</ItemGroup>
```

選好套件來源後執行 `dotnet restore`。已有子目錄 props 的方案，先核對每個受檢專案的 import 鏈與 AdditionalFiles。[四層實作與違規驗證](getting-started.md#多專案方案的集中掛載) · [合併既有組建設定](templates.md#合併現有組建與設定)

### 在既有方案調整診斷嚴重性

以 Infrastructure 專案的一個 Adapter 來源檔為例。從該 `.cs` 檔所在目錄往上找適用的 `.editorconfig`，遇到 `root = true` 即停止。找到涵蓋該檔案的既有 `[*.cs]` 區段，核對同一 diagnostic 是否在同檔後面的相符區段或更靠近來源檔的子目錄另有設定。這些設定會覆寫上層或前面的同名鍵。

假設 ArchPrecept XML 已選用 `adapters` Profile。當 Analyzer 辨識出 Outbound Adapter，發現其公開屬性暴露了 `DbContext` 時，APDDD1020 預設回報 Warning。若團隊希望這項違規使建置失敗，在適用的既有 `[*.cs]` 區段只加入下一行。若已有同名鍵，直接更新其值，保留原有的 `root`、格式與團隊風格設定。

```ini
dotnet_diagnostic.APDDD1020.severity = error
```

ArchPrecept 的 Profile 選擇啟用的規則，角色辨識決定哪些型別適用。Roslyn 的 severity 調整已啟用規則回報違規時的等級。[APDDD1020 適用範圍](../diagnostics/APDDD1020.md#適用範圍與觸發條件) · [Analyzer 設定優先序](../product/analyzer-policy.md)

團隊可保留自己的 C# 風格，例如 `dotnet-webapi-lab` 以 `csharp_style_prefer_primary_constructors = false:suggestion` 關閉改用 primary constructor 的建議，相依是否逐一存入 `private readonly` 欄位仍須另行檢查。[採用端的風格設定](https://github.com/YuChia-Wei/dotnet-webapi-lab/blob/f3800c1bb7217b40e18d1efa29cd45fad5415b3f/.editorconfig)

### 在 CI 核對各專案的組件摘要

APDDD0002 的組件摘要屬於整次編譯，沒有可供 `[*.cs]` 比對的來源位置。日常開發可維持預設 Info。需要在 CLI 建置日誌或 SARIF 留下範圍證據時，將下列設定放在 `.globalconfig` 的頂層，省略 `[*.cs]`。若已有此檔，確認 `is_global = true` 並合併 severity 鍵。

```ini
is_global = true
dotnet_diagnostic.APDDD0002.severity = warning
```

把 `.globalconfig` 放在所有受檢專案來源檔的共同上層，例如 repository 根目錄，讓 .NET SDK 在各專案編譯時自動載入。若要把檔案集中放在其他位置，可在各受檢專案都會匯入的 `Directory.Build.props` 透過 `GlobalAnalyzerConfigFiles` 指定路徑。[.NET 全域 Analyzer 設定檔](https://learn.microsoft.com/dotnet/fundamentals/code-analysis/configuration-files#naming)

完整重建後，逐一比對預期受檢組件與本次的 `scopeKind=assembly` 摘要。例如 `dotnet-webapi-lab` 的 9 個專案中有 7 個受檢，各有一筆組件摘要。Observability 的 `no-recognized-roles` 表示該次編譯已載入有效的 ArchPrecept 設定，來源型別沒有命中角色。若預期受檢的組件缺少摘要，請核對該專案的 Analyzer、XML AdditionalFiles 與全域 severity。[採用端的組件摘要說明](https://github.com/YuChia-Wei/dotnet-webapi-lab/blob/f3800c1bb7217b40e18d1efa29cd45fad5415b3f/README.md#L69-L73) · [逐專案比對的 CI 範例](getting-started.md#讓-ci-指出漏掛-analyzer-的專案) · [APDDD0002 狀態說明](../diagnostics/APDDD0002.md#適用範圍與觸發條件)

### 從預覽版升級 Diagnostic ID

從 Preview.2 升級至 `0.1.0`，只需更新已採用套件的版號，可沿用現有的 `APDDD` ID、Profile 與專案 XML。從 Preview.1 或更早版本升級時，另須將設定、例外與報告條件中的舊 `DBA` ID 改成相同四位數字的 `APDDD` ID。Catalog 的 `AP-*` Rule ID 保留原值，例如 `AP-REPOSITORY-001`。

| 用途 | 更新方式 |
|---|---|
| `.editorconfig` 與建置屬性 | 將 `dotnet_diagnostic.DBA1001.severity` 改為 `dotnet_diagnostic.APDDD1001.severity`。同步更新 `NoWarn`、`WarningsAsErrors` 等清單中的相同 ID。 |
| 程式碼與全域 suppression | 更新 `#pragma warning disable`／`restore`、`SuppressMessage` 等例外裡的診斷 ID。舊 ID 的例外將無法抑制新 ID。 |
| `archprecept.repository.xml` 與 `archprecept.project.xml` | 將如 `<Rule id="DBA1018" … />` 的 `id` 改成 `APDDD1018`。舊值會被當作未知診斷 ID，回報 `APDDD0001`。 |
| SARIF 與 CI 報告 | 以新 ID 更新 SARIF 原生 `ruleId`、ArchPrecept `diagnosticId` 屬性及建置日誌中用於篩選的值。用新 Analyzer 重新產生基準；比較歷史報告時，可依四位數字對照新舊 ID。ArchPrecept 自訂屬性 `ruleId` 仍使用 Catalog 的 `AP-*` ID。 |

## Domain

Domain 無其他 ArchPrecept 套件相依，提供 Entity／Aggregate、Domain Event 與選配的 ValueObject 基底。

```xml
<PackageReference Include="ArchPrecept.Contracts.Domain" Version="[0.3.1]" />
```

下例的 `Order.Confirm()` 在聚合上留下 `OrderConfirmed` 事件。執行命令後 `DomainEvents.Count` 為 1，呼叫 `ClearDomainEvents()` 後為 0。

```csharp
using ArchPrecept.Contracts.Domain;

public sealed record OrderConfirmed(Guid EventId, DateTime OccurredOn) : IDomainEvent;

public sealed class Order : AggregateRoot<Guid>
{
    public Order(Guid id) : base(id) { }
    public void Confirm() => AddDomainEvent(new OrderConfirmed(Guid.NewGuid(), DateTime.UtcNow));
}
```

`DomainEntity<TId>` 的一般建構路徑要求非 null identity。保留 protected 無參數建構子供 ORM／序列化／ES 重建：指派前讀 `Id` 擲 `InvalidOperationException`，指派 null 擲 `ArgumentNullException`。零、`Guid.Empty` 或空字串是否合法由你的 Domain invariant 決定；不拿 `default(TId)` 代替初始化狀態，也不新增「Id 永不再指派」政策。ORM 若繞過 setter 直接寫私人欄位，必須由 adapter 驗證其 materialization 接線。此版的驗收範圍未涵蓋特定 ORM 整合。

若儲存端產生正整數 Id，而且模型用零表示尚未持久化，建立物件時請明確傳入 `base(0)`。首次儲存由 repository 取得產生的正數並交給物件。重建時先經相同建構路徑，再指派儲存所得的 Id。已取得正數 Id 的物件只能再次確認相同識別碼。以下是此種領域模型的選擇，採用 UUID 或合法零值的模型可以定義自己的生命週期。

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

僅讀取 identity 的程式使用 `IDomainEntity<TId>`。需要觀察事件時，接受 `IDomainEventSource` 並讀取 `DomainEvents`。採用可編輯事件集合的普通 Entity 可繼承 `BufferedDomainEntity<TId>`，一般 `AggregateRoot<TId>` 已提供這項能力。`IDomainEventBuffer` 的 Add／Remove／Clear 只修改本機集合；dispatcher、交易與何時清除由 consumer 擁有。唯讀檢視保留事件物件的原參考。

`IValueObject` 是選定政策 marker，`ValueObject` 提供依相等性元件比較的基底。領域模型負責維持不可變狀態，元件序列須穩定且符合 XML 所列非空／非 null 條件。

## Application

NuGet 會帶入 Domain。`Result<T>`／`PageResult<T>` 為傳輸中立結果。Repository 與 dispatcher 是由 consumer 實作的 port。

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

Aggregate port 保留 `FindByIdAsync`／`SaveAsync`。不存在的 identity 以 null 表達；Save 的 optimistic concurrency、錯誤、取消與交易由 adapter 實作。Query port 可查 criteria／分頁並回傳 read model；查得 ID 後的 command 必須重新載入並驗證目前 Aggregate 狀態。`IDomainEventDispatcher` 是程序內 port，Outbox 與可靠交付由採用端另行實作。使用 `Result<T>` 先檢查 `IsSuccess` 再讀 `Value`，失敗時讀 `ErrorMessage`。各 API 的所有權、缺值與失敗語意由隨包 XML 說明。

## Domain.EventSourcing

NuGet 會帶入 Domain。從 `EsAggregateRoot<TId>` 衍生，在初始化完成後用 `Apply` 處理新事件，或以 `LoadFromHistory` 重播完整有序歷史。覆寫 `When(IDomainEvent)` 處理狀態。

```xml
<PackageReference Include="ArchPrecept.Contracts.Domain.EventSourcing" Version="[0.3.1]" />
```

[Basket 最小執行例與失敗情境](../product/event-sourcing-contract.md#執行-basket-範例)

儲存端接受 `IESAggregateRoot<TId>`，可讀取 Id、已提交版本及依套用順序排列的 pending events。重播只重建狀態。成功 append 本批全部事件後，才以 `MarkChangesAsCommitted` 確認版本並清除 pending。append 的原子性及結果由儲存 adapter 驗證；轉換失敗的實例須丟棄。Event Store、snapshot、upcasting、跨程序並行與 retry 亦由 adapter 定義。APDDD1009 檢查宣告的局部 state mutation。

## Messaging

只加入 `ArchPrecept.Contracts.Messaging` 即可定義對外事件／request，無其他 ArchPrecept 相依。

```xml
<PackageReference Include="ArchPrecept.Contracts.Messaging" Version="[0.3.1]" />
```

```csharp
using ArchPrecept.Contracts.Messaging;
public sealed record OrderAccepted(Guid OrderId, DateTime OccurredOn) : IIntegrationEvent;
```

事件代表已發生的事實，request 表達請求。序列化、schema、payload 的不可變性與傳輸皆由採用端負責。反序列化時需使用實際的具體訊息型別，並保持訊息生產端與接收端的序列化契約一致。[JSON 往返執行例與契約責任](../product/messaging-contract.md#執行訊息與發布範例)

## Application.Messaging

NuGet 只帶入 Messaging。Application 依賴 `IIntegrationEventPublisher`，外層 adapter 實作。

```xml
<PackageReference Include="ArchPrecept.Contracts.Application.Messaging" Version="[0.3.1]" />
```

```csharp
using ArchPrecept.Contracts.Application.Messaging;
using ArchPrecept.Contracts.Messaging;

public sealed record OrderAccepted(Guid OrderId, DateTime OccurredOn) : IIntegrationEvent;
public static class Publication
{
    public static Task PublishAsync(IIntegrationEventPublisher publisher, Guid orderId, Guid stableMessageId)
        => publisher.PublishAsync(new OrderAccepted(orderId, DateTime.UtcNow), new IntegrationMessageDelivery(stableMessageId));
}
```

同一邏輯訊息的 MessageId 應跨 retry 穩定。兩參數 overload 預設只將事件委派至單參數方法。需要 MessageId 或 PartitionKey 時，由 adapter 實作兩參數 overload 並映射至實際傳輸。介面沒有 CancellationToken，完成與錯誤依 adapter 契約。Broker acknowledgment、Outbox 或重試語意應由實際機制驗證。[發布 overload 與例外執行例](../product/messaging-contract.md#執行訊息與發布範例)

## 隨包文件與驗證

Contracts 的 DLL/XML 位於 `lib/net8.0/`；Analyzer 位於 `analyzers/dotnet/cs/`。每包攜帶同一來源的 `docs/` 與 `rules/`，Analyzer 另在 `schemas/` 提供設定 schema。API 說明使用原生 C# XML 文件註解，由編譯器生成 DLL 旁的 XML，供 IDE 讀取；Analyzer 以規則 HelpLink 與隨包 Markdown 解說，不要求將 Analyzer 當 runtime reference。

解壓同版 `.nupkg` 後，可依手冊從 `samples/EventSourcing/` 和 `samples/Messaging/` 複製練習原始碼。請在獨立的 Console 專案依各練習指定的套件還原。完整的 Products 方案、規則實作與測試可從 `.nuspec` 的 repository commit 取得。[Basket 練習](../product/event-sourcing-contract.md#執行-basket-範例) · [訊息與發布練習](../product/messaging-contract.md#執行訊息與發布範例)

工程入口為 `eng/dotnet/Build-Packages.ps1` 與 `eng/dotnet/Test-PackageConsumer.ps1`。封裝檢查確認 XML、Catalog、schema 與規則說明確實隨包提供。當版套件來源與驗收紀錄見[0.3.1 發布說明](../releases/0.3.1.md)。
