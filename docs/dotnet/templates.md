# 建立 starter、集中掛載 Analyzer 與新增程式碼

新專案可以用 `ap-starter` 建立一個能執行的主控台程式。已有多個專案，想共用分析器設定時，請用 `ap-repo-config`。如果只想在現有專案加入一個值物件、使用案例或測試，可以直接用[項目範本](#在既有專案加入一個型別)或[組件相依測試](architecture-testing.md)。

以下使用 `ArchPrecept.Templates` **0.3.1**，搭配 .NET SDK 8 和 `net8.0`，或 SDK 10 和 `net10.0`。需要舊版指令時，請查 [0.1.0-preview.2 的範本手冊](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.1.0-preview.2/docs/templates.md)。

## 安裝範本

在練習目錄建立 [NuGet.Config](getting-started.md#選擇還原來源)，選擇[套件來源](../releases/0.3.1.md#取得套件)。從 NuGet.org 可以匿名還原，GitHub Packages 需要套件讀取權限。安裝範本後也請保留這份設定，因為產生的專案還要還原同版的 `ArchPrecept.Analyzers.Core`，選用參考契約時也會還原 `ArchPrecept.Contracts.Domain`。

從套件來源安裝時，SDK 8 使用雙冒號指定版本。

```sh
dotnet new install ArchPrecept.Templates::0.3.1
```

SDK 10 使用下列語法。

```sh
dotnet new install ArchPrecept.Templates@0.3.1
```

已經有本機套件時，兩個版本的 SDK 都能使用檔案路徑。請換成實際位置，並在 `NuGet.Config` 指向同一次建置的套件目錄。

```sh
dotnet new install "./packages/ArchPrecept.Templates.0.3.1.nupkg"
```

安裝後確認 SDK 可找到範本，並查看參數。

```sh
dotnet new list ap-
dotnet new ap-starter --help
dotnet new ap-repo-config --help
dotnet new ap-vo --help
```

需要換版時，先執行 `dotnet new uninstall ArchPrecept.Templates`，再安裝選定的版本。已經產生的專案和檔案都會保留。

若專案檔或 `Directory.Build.props` 仍含有 `ARCHPRECEPT_PACKAGE_VERSION`，通常是直接從原始碼目錄安裝了範本。這個值要到封裝時才會換成精確版號。請移除該份範本，改由 `.nupkg` 安裝，再於空目錄建立專案。若仍找不到套件，核對 `NuGet.Config` 是否提供同一版的分析器和契約。

## 產生儲存庫共用設定

從 0.1.0-preview.2 起，可以在受檢專案的共同上層目錄執行 `ap-repo-config`。若只想套用到 `src/` 以下的專案，請加上 `-o src`。先用 `--dry-run` 確認會產生哪些檔案。

```sh
dotnet new ap-repo-config --help
dotnet new ap-repo-config --profiles core,web-api,adapters,delivery --naming-conventions false --dry-run
dotnet new ap-repo-config --profiles core,web-api,adapters,delivery --naming-conventions false
```

| 項目 | 預設與用途 |
|---|---|
| `--profiles` | 預設為 `core`。用逗號分隔多個[規則組（Profile）](../product/analyzer-policy.md)。上例也會檢查控制器、對外轉接器和應用程式入口。 |
| `--naming-conventions` | 預設為 `false`。傳入 `true` 才會使用內建命名慣例推測角色。 |
| `Directory.Build.props` | 用 `ArchPreceptVersion` 指定分析器版號，保留 `PrivateAssets="all"`，將 `CS8032`、`CS9057`、`AD0001` 視為錯誤。向編譯器提供共用設定檔，以及各專案已有的設定檔。 |
| `archprecept.repository.xml` | 記錄選定的規則組和命名慣例。分層與專案特有的角色請寫在各自的 `archprecept.project.xml`。 |

**使用共用範本會改變預設值。** 沒有 XML 設定時，分析器使用 `legacy` 並開啟命名慣例。直接執行 `ap-repo-config` 會改用 `core` 並關閉命名慣例。若原本靠型別名稱辨識角色，請先補上角色設定，或保留命名慣例。

共用設定預設套用到 C# 專案，排除專案名稱以 `.Tests` 或 `.Analyzers` 結尾的項目。若命名方式不同，請調整 `ArchPreceptEnabled` 的 `Condition`，再用[四層方案的組件摘要](getting-started.md#多專案方案的集中掛載)核對哪些專案實際受檢。

### 合併現有組建與設定

範本預設不會覆寫同名檔案。遇到衝突時，先在另一個空目錄產生檔案，再依下列方式合併。

```sh
dotnet new ap-repo-config -o ./repo-config-example
```

1. 把產生的屬性與項目併入 `Directory.Build.props` 的 `<Project>`，保留原有的 `Import` 和 `WarningsAsErrors`。核對各專案是否只引用一次分析器，每個設定檔也只加入一次 `AdditionalFiles`。
2. 在 `archprecept.repository.xml` 的同一個 `<ArchPrecept>` 下合併共用規則。把 `layer`、只有該組件能解析的型別，以及要追蹤的 `Expected` 放在專案設定檔。請留意[兩層設定如何合併](../product/analyzer-policy.md#設定合併)。
3. 若子目錄已有 `Directory.Build.props`，MSBuild 往上找到最近的一份就會停止。需要上層設定時，可在 `src/Directory.Build.props` 加入 `<Import Project="$(MSBuildThisFileDirectory)../Directory.Build.props" />`。依實際層級修改路徑，避免重複匯入。[MSBuild 階層式設定](https://learn.microsoft.com/en-us/visualstudio/msbuild/customize-by-directory#use-case-multi-level-merging)
4. 使用 [NuGet 中央套件管理](https://learn.microsoft.com/en-us/nuget/consume-packages/central-package-management)時，把 `[0.3.1]` 放入生效的 `Directory.Packages.props`，移除 `PackageReference` 上的 `Version`，保留 `PrivateAssets="all"`。各子目錄有自己的版本檔時，需核對實際匯入哪一份。[完整設定](package-usage.md#多專案共用安裝)

合併後，執行 `dotnet msbuild path/to/Project.csproj '-getItem:PackageReference,AdditionalFiles'`，查看[實際匯入的項目](https://learn.microsoft.com/en-us/visualstudio/msbuild/evaluate-items-and-properties)。再執行 `dotnet restore` 和 `dotnet build`，核對每個受檢專案的 [APDDD0002 組件摘要](../diagnostics/APDDD0002.md)。

## 參考契約

用 `reference` 建立 `Shop` 後，先預覽 `ap-vo` 會寫入的檔案，再產生實作 `ArchPrecept.Contracts.Domain.IValueObject` 的 `Price`。

```sh
dotnet new ap-starter -n Shop --framework net8.0 --contracts reference -o Shop
cd Shop
dotnet new ap-vo -n Price --namespace Shop.Domain --contracts reference -o Domain --dry-run
dotnet new ap-vo -n Price --namespace Shop.Domain --contracts reference -o Domain
dotnet build
dotnet run --no-build -- Paper
```

## 自有契約

另開一個有相同 `NuGet.Config` 的空目錄。`custom` 會在專案內建立 `MyShop.Domain.IDomainValue`，並透過 `AdditionalFiles` 把型別和組件名稱交給分析器，對應到 `value-object` 角色。執行程式時無須參考任何 `ArchPrecept.Contracts.*` 套件。

```sh
dotnet new ap-starter -n MyShop --framework net8.0 --contracts custom -o MyShop
cd MyShop
dotnet new ap-vo -n Price --namespace MyShop.Domain --contracts custom -o Domain
dotnet build
dotnet run --no-build -- Paper
```

兩個範例用 SDK 10 時，都可以把 `--framework` 改成 `net10.0`。傳入 `Paper` 會印出 `Created: Paper`。改執行 `dotnet run --no-build`，預期看到 `Product name is required.`，退出碼為 1。

`Price` 只保存一個唯讀數值。幣別和合法範圍由你的領域決定。若自訂的標記介面位於其他命名空間，請為 `ap-vo` 指定 `--marker` 和完整 C# 型別名稱，並確認專案能參考該介面，分析器也有正確的角色設定。

## 確認 APDDD1018 確實執行

將任一範例 `Domain/Price.cs` 的 `public decimal Value { get; }` 改成 `public decimal Value { get; set; }`，再執行 `dotnet build`。

起始專案選用了 `ddd` 規則組，並把 [APDDD1018](../diagnostics/APDDD1018.md) 提高為錯誤。建置應該會指出 `Price.Value` 可以被修改，然後失敗。移除 `set;` 再建置，這筆診斷應該消失。在採用預設嚴重性的專案，這條規則只會發出警告。

## 在既有專案加入一個型別

以下命令在前面使用參考契約的 `Shop` 目錄執行。要全部試一次，請依表格順序建立型別。每個命令都能先加上 `--dry-run`。項目範本只會產生檔案，套件參考和角色設定要自行加入。

`ap-repository` 和 `ap-query-port` 預設使用應用層契約，起始專案只參考領域契約。請在 `Shop.csproj` 的 `<Project>` 內加入下列項目。只有要試 `ap-controller`，且專案尚未參考 ASP.NET Core 時，才需要其中的 `FrameworkReference`。

```xml
<ItemGroup>
  <PackageReference Include="ArchPrecept.Contracts.Application" Version="[0.3.1]" />
  <FrameworkReference Include="Microsoft.AspNetCore.App" />
</ItemGroup>
```

執行 `dotnet restore` 後再建立下面的型別。加入框架參考能讓主控台專案編譯控制器，啟動 HTTP 服務仍需要設定網站主機。

| 生成命令 | 產物及需要完成的工作 |
|---|---|
| `dotnet new ap-aggregate -n Order --namespace Shop.Domain -o Domain` | `Order(Guid id)` 把識別碼交給 `AggregateRoot<Guid>`。要改用其他型別，可傳入 `--id-type`。由聚合根決定空值、零值或 `Guid.Empty` 是否有效。 |
| `dotnet new ap-domain-event -n OrderPlaced --namespace Shop.Domain -o Domain` | `OrderPlaced` 記錄已發生的事。建立事件時必須提供 `Guid EventId` 和 `DateTime OccurredOn`，請自行補上訂單資料。產生型別後，仍需要實作事件儲存與通知。 |
| `dotnet new ap-repository -n IOrders --namespace Shop.Application --aggregate Shop.Domain.Order -o Application` | `IOrders` 繼承 `IAggregateRepository<Order, Guid>`，可依識別碼載入聚合根，再用 `SaveAsync` 儲存。若變更了 `Order` 的識別碼型別，此處要傳入相同的 `--id-type`。 |
| `dotnet new ap-query-port -n IFindOrders --namespace Shop.Application --model Shop.Application.CreateProductOutput -o Application` | `IFindOrders.FindAsync` 回傳查詢結果，找不到時回傳 `null`。為了讓範例能直接編譯，這裡借用專案現有的 `CreateProductOutput`。實際使用時，請將 `--model` 換成查詢訂單的結果型別。 |
| `dotnet new ap-usecase -n PlaceOrder --namespace Shop.Application --base IUseCase --port IOrders -o Application` | 建立 `PlaceOrderInput`、`PlaceOrderOutput`、`IPlaceOrderUseCase` 與實作。建構子接收 `IOrders`，省略 `--port` 就沒有這項相依。請補上下單流程，否則呼叫 `ExecuteAsync` 會擲出 `NotImplementedException`。 |
| `dotnet new ap-mapper -n OrderMapper --namespace Shop.Application --source-type PlaceOrderInput --target-type PlaceOrderOutput -o Application` | `OrderMapper.Map` 將輸入轉成輸出。範本先擲出 `NotImplementedException`，請填入欄位轉換。需要查詢的資料先由使用案例取得。宣告為 `static` 仍可能存取外部資源。 |
| `dotnet new ap-handler -n PlaceOrder --namespace Shop.Dispatch --application Shop.Application -o Dispatch` | `PlaceOrderHandler` 將收到的命令轉成 `PlaceOrderInput`，再呼叫使用案例。訊息接收、註冊與錯誤處理由應用程式接手。 |
| `dotnet new ap-controller -n PlaceOrder --namespace Shop.Http --application Shop.Application -o Http` | `PlaceOrderController` 收到 HTTP POST 請求後呼叫使用案例，再把結果轉成回應。請在 ASP.NET Core 應用程式註冊控制器、使用案例和儲存庫，並設定路由。 |

### 沿用專案已有的型別

使用案例已有共用的雙泛型介面時，將開放泛型名稱傳給 `--base`，例如上表的 `IUseCase`。若省略這個選項，範本會建立獨立的 `IPlaceOrderUseCase`，請把它對應到 `use-case` 角色。

要沿用輸入與輸出，可指定 `--input-type Shop.Application.ExistingInput --output-type Shop.Application.ExistingOutput`，範本就會引用這兩個型別。控制器和訊息處理程式預期 `<Name>Input` 可以從一個字串建立，`<Name>Output` 有 `Value` 屬性。換成自訂型別時，請一併調整實際用到的轉換。

聚合根的 `--base` 接受開放泛型類別名稱，例如 `Shop.Domain.IdentityRoot`，建構子要能接收識別碼。儲存庫的 `--base` 可指定有 `FindByIdAsync` 和 `SaveAsync` 的雙泛型契約。查詢介面則可指定自己的標記介面。傳入開放泛型名稱時，請省略型別引數。事件範本的 `--contract` 可換成具有唯讀 `EventId` 和 `OccurredOn` 的介面。

### 讓分析器辨識新增的型別

起始專案選用了 `core,framework,ddd` 並關閉命名推測。要檢查上例新增的轉換和訊息處理程式，可以將下面的節點加入 `archprecept.project.xml` 現有的 `<ArchPrecept>`。`Role` 指定角色，`Expected` 用來追蹤辨識結果。若型別在其他組件，請換成實際的組件名稱。

```xml
<!-- 起始專案已將 Shop.Application.IUseCase 的雙泛型契約指定為 use-case。 -->
<Role name="mapper" metadataName="Shop.Application.OrderMapper" assembly="Shop" />
<Role name="dispatch-handler" metadataName="Shop.Dispatch.PlaceOrderHandler" assembly="Shop" />
<Expected type="Shop.Application.PlaceOrderUseCase" role="use-case" />
<Expected type="Shop.Application.IOrders" role="aggregate-repository" />
```

執行 `dotnet build -t:Rebuild -p:ErrorLog=checks.sarif` 後，從[評估報告](scope-report.md)查看兩個 `Expected` 型別。若使用自有的聚合根、寫入或查詢契約，還要把實際的組件和中繼資料名稱（例如 ``Shop.Domain.IdentityRoot`1``）分別對應到 `aggregate`、`aggregate-repository` 或 `query-repository`。

一個角色可以對應多個型別。若專案另行設定同一個角色，就要列出該專案想保留的**所有**對應。重複宣告相同的角色、型別與組件會觸發 [APDDD0001](../diagnostics/APDDD0001.md)。詳見[設定合併](../product/analyzer-policy.md#設定合併)。若要限制組件之間的直接參考，請另外建立[組件相依測試](architecture-testing.md)。

## 在既有介面加入 ExecuteAsync

已有使用案例介面，只缺少 `ExecuteAsync` 時，可以單獨產生方法宣告。先確認介面或它繼承的契約還沒有這個操作。

```sh
dotnet new ap-execute --input-type Shop.Application.PlaceOrderInput --output-type Shop.Application.PlaceOrderOutput -o snippets
```

`snippets/ExecuteAsync.txt` 只包含一個方法宣告，輸入與輸出型別都是必要參數。把內容貼進介面的大括號內，再補上實作。使用完整型別名稱就不必另外匯入命名空間。

在 `framework` 規則組下，若介面已辨識為 `use-case`，將 `CancellationToken` 改成選用參數會觸發 [APDDD1015](../diagnostics/APDDD1015.md)。請讓呼叫端明確傳入取消權杖。

新建使用案例可以選 `ap-usecase`，它會一起產生介面與實作。`ap-execute` 只提供可貼上的文字，不會修改原有檔案。0.3.1 沒有提供 VS Code 或 Rider 的編輯器專用範本。
