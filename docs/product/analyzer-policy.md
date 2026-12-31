# Analyzer 設定、角色與評估契約

同一個專案有兩種訂單。`Order` 實作 `IAggregateRoot<Guid>`，`ArchivedOrder` 只實作團隊自己的介面。安裝分析器後，前者會自動接受聚合根的檢查。要讓後者也適用相同規則，請先確認它的[角色設定](#設定合併)和選用的規則組。

本頁說明 [.NET 0.3.1](../releases/0.3.1.md) 的 Roslyn 分析器。Rust 有自己的[角色設定、執行方式與限制](https://github.com/YuChia-Wei/ArchPrecept/blob/main/docs/rust/getting-started.md)，不會讀取下列 XML。[規則設計依據](rule-design-rationale.md) · [方法論來源](methodology-references.md)

## 目前預設與選用

從 0.3.0 起，只要受檢型別實作或繼承下表的官方契約，編譯器載入分析器後就會啟用對應規則。這些預設檢查不需要 XML、`Role` 或 `Expected`，改選其他規則組（Profile）或關閉內建命名慣例也會保留。[用實際建置驗證](../dotnet/getting-started.md#驗證官方契約的預設檢查)

| 官方契約或基底 | 自動啟用的規則 | 受檢對象 |
|---|---|---|
| `IDomainEntity<T>`、`DomainEntity<T>`、`IAggregateRoot<T>`、`AggregateRoot<T>` | APDDD1003、APDDD1025–APDDD1032 | 型別、成員及對該型別的寫入或初始化 |
| `IESAggregateRoot<T>` | APDDD1003、APDDD1025–APDDD1032 | 繼承聚合根契約。儲存端使用的介面沒有宣告 `When`。 |
| `EsAggregateRoot<T>` | 上列規則及 APDDD1009 | 另檢查[事件轉換以外的直接狀態修改](../diagnostics/APDDD1009.md) |
| `IValueObject`、`ValueObject` | APDDD1018、APDDD1019 | 值物件的狀態與對實體的參考 |
| `IAggregateRepository<,>`、`IDomainRepository<,>`、`IQueryRepository` | APDDD1001、APDDD1020、APDDD1021 | 儲存庫的有效契約與實作這些介面的轉接器 |
| `IDomainEventDispatcher`、`IIntegrationEventPublisher` | APDDD1020、APDDD1021 | 實作這些介面的轉接器 |

啟用規則後，還要看程式是否符合觸發條件。例如 [APDDD1021](../diagnostics/APDDD1021.md) 只要求對外公開的具體轉接器宣告 `sealed`，[APDDD1028](../diagnostics/APDDD1028.md) 會略過符合條件的測試專案。要檢查哪個專案的寫入操作，就得在那個專案安裝分析器。只參考套件、把介面當作欄位型別，或實作沒有對應規則的事件資料介面，都不會讓整個專案套用表內所有規則。

使用自己的契約時，可以透過規則組或個別規則選擇要檢查的項目。沒指定規則組時，採用 `legacy`，啟用 `APDDD1001` 至 `APDDD1017`。內建命名慣例預設開啟，只靠名稱推測的角色會標為低可信度。自訂介面若也繼承官方契約，即使報告優先顯示 `configured-contract`，仍保留官方契約的預設檢查。

用逗號分隔多個規則組就能一起選用。以下列出各組選入的規則，方便先決定要開啟哪些檢查。預設嚴重性、適用角色和來源見[共用規則目錄](../../rules/catalog.xml)。個別觸發條件和例外見[診斷目錄](../diagnostics/README.md)。

| `profiles` | 選入的診斷編號 | 檢查內容 |
|---|---|---|
| `legacy` | APDDD1001–APDDD1017 | 未指定時啟用的既有規則 |
| `core` | APDDD1001–APDDD1003、APDDD1008、APDDD1010、APDDD1012、APDDD1013 | 儲存庫、應用流程、領域物件、轉換與投影 |
| `web-api` | APDDD1004–APDDD1006 | 控制器的標記、資料存取與直接建立相依物件 |
| `messaging` | APDDD1011 | 同一處理程式同時接收命令與查詢 |
| `event-sourcing` | APDDD1009 | 事件轉換以外的直接狀態修改 |
| `framework` | APDDD1007、APDDD1014–APDDD1017、APDDD1021 | 資料轉換、控制器相依、使用案例、訊息轉接和轉接器封裝 |
| `ddd` | APDDD1018、APDDD1019、APDDD1025–APDDD1032 | 值物件、實體和聚合根的狀態與相依 |
| `adapters` | APDDD1020 | 對外轉接器公開的持久化型別 |
| `delivery` | APDDD1022–APDDD1024 | gRPC 服務與背景服務的資料存取、物件建立和相依 |

`framework` 是 ArchPrecept 定義的一組架構慣例。選用它不需要安裝 AI Collaboration Framework，也不能據此判斷團隊採用了哪些協作流程。

同一條穩定線的修補版會保留診斷編號、判定語意、預設規則組與嚴重性、設定結構和公開報告欄位的相容性。若變更會讓原本受支援的建置失敗，就要依[版本政策](../releases/version-policy.md#穩定版相容與維護)使用新的版本線。

## 選定政策與精確度改進

- **儲存與查詢**　聚合儲存庫依識別碼載入和儲存聚合根。依條件搜尋或回傳讀取模型，請使用查詢介面。批次載入和永久刪除需要各自約定失敗與一致性行為，有需要時再另設介面。
- **資料轉換**　純物件轉換採用 `static` 類別。需要的資料由使用案例事先取得。宣告為靜態仍可能產生副作用，負責物件與資料庫對應的類別也要另外判斷。
- **請求處理**　控制器預設將請求交給使用案例。轉接訊息的處理程式只依賴一種使用案例。使用案例以 `ExecuteAsync` 接收專屬輸入和必要的 `CancellationToken`，保留[無輸入與標準純量的例外](../diagnostics/APDDD1015.md)。多步驟流程由自己的使用案例協調領域物件和所需介面，避免串接其他使用案例。
- **型別辨識**　儲存庫會依每組聚合根和識別碼型別檢查，包含繼承、泛型代換和實作對應。使用案例也會檢查繼承、覆寫與明確介面實作。這些局部檢查無法涵蓋所有相依或證明方法沒有副作用。

[規則設計文件](rule-design-rationale.md)分別說明採用這些做法的理由與成本。其他架構也可能合理，要由工具判定前，仍需要先定義適用條件和例外。

### 尚未實現的判定範圍

- XML 設定版本 1 的 `PureQuery` 只接受完整的控制器型別，無法單獨選取一個方法或端點。[APDDD1014](../diagnostics/APDDD1014.md) 還要確認實際注入的介面只提供查詢能力。
- [APDDD1017](../diagnostics/APDDD1017.md) 計算的是相依的使用案例型別數，無法推斷執行時是否剛好呼叫一次。
- [APDDD1004](../diagnostics/APDDD1004.md) 能辨識繼承或在組件宣告的屬性，但一般 MVC 控制器也可能受檢。請對照專案是否真的將它當成 HTTP API。
- 目前無法任意指定狀態轉換方法、切換成允許聚合儲存庫依條件搜尋的模式，或自動證明轉換函式是純函式。

## 設定合併

編譯器只會把列在 MSBuild `AdditionalFiles` 的設定交給分析器。可以傳入共用的 `archprecept.repository.xml`、專案自己的 `archprecept.project.xml`，或兩者都傳。每種檔名至多一份，內容須符合 [.NET 設定結構](../../rules/dotnet/configuration.xsd)。檔案讀取失敗、重複項目、未知角色或規則組、無效值，以及無法解析的明確對應，都會觸發 [APDDD0001](../diagnostics/APDDD0001.md)。沒有傳入的檔案則完全不會受檢。

分析器先讀共用檔，再讀專案檔。後者只覆寫明確提供的項目。

| 設定 | 專案層如何覆寫 |
|---|---|
| `profiles`、`namingConventions` | 規則組整組替換。是否啟用內建命名慣例另外設定。 |
| `Role` | 依 `name` 分組。專案列出某個角色，就會取代共用檔中該角色的所有型別對應。 |
| `Convention`、`Expected` | 前者按 `role` 取代命名條件，後者按 `type` 取代預期角色。 |
| `Rule` | 依診斷編號 `id` 分別覆寫 `enabled` 和 `severity`。只改嚴重性會保留原本的啟用設定。 |
| `PureQuery` | 依控制器型別 `type` 和組件 `assembly` 一起比對，`enabled` 必填。 |

接著取規則組與受檢型別的官方契約預設規則，再套用個別 `Rule`。`id` 要填 `APDDD1018` 這類診斷編號。`enabled="false"` 或 `severity="none"` 都能停用規則，包括官方契約預設啟用的規則。若嚴重性仍為 `none`，單獨改成 `enabled="true"` 也不會執行。

XML 的 `severity` 可填 `error`、`warning`、`suggestion`、`silent` 或 `none`。`enabled="true"` 可以讓其他符合條件的型別接受這條檢查。最後由 Roslyn 套用 `dotnet_diagnostic.APDDDxxxx.severity` 和命令列設定。[只提高嚴重性](../dotnet/package-usage.md#在既有方案調整診斷嚴重性)不會啟用已排除的規則。

`layer` 只能寫在專案檔，允許 `domain`、`application`、`infrastructure`、`persistence`、`delivery` 和 `composition-root`。寫在共用檔、填空值或未知名稱都會觸發 `APDDD0001`。省略時不會從專案名稱推測分層，規則仍依各自的適用條件判斷。

以下設定讓 `ProductQueryController` 選用純查詢例外。只有這個控制器適用，衍生控制器要另外指定。專案可用 `enabled="false"` 撤回共用設定。若型別無法唯一解析，或分析器沒有辨識出這是控制器，會回報 `APDDD0001`。

```xml
<ArchPrecept version="1" profiles="web-api,framework" namingConventions="false">
  <Role name="query-service" metadataName="My.Application.IProductReader" assembly="My.Application" />
  <PureQuery type="My.Api.ProductQueryController" assembly="My.Api" enabled="true" />
</ArchPrecept>
```

這個例子關閉了內建命名推測，因此 `ProductQueryController` 要繼承 ASP.NET Core 的 `ControllerBase`，或另有可辨識的 `controller` 角色設定。分析器會檢查它收到的查詢介面，包括繼承的公開方法、屬性、索引子、欄位和事件。若出現寫入操作、參考傳遞或回傳、公開可變狀態、實體或其他禁止的能力，例外就不適用。方法內部是否寫入資料仍需另外確認。[純查詢的判定條件](../diagnostics/APDDD1014.md#適用範圍與觸發條件)

另一種情況是要檢查自訂值物件。下例指定兩個角色，追蹤 `Money` 的辨識結果，並將值物件的可變狀態提高為錯誤。

```xml
<ArchPrecept version="1" profiles="core,web-api,ddd" namingConventions="false">
  <Role name="value-object" metadataName="My.Domain.IValue" assembly="My.Domain" />
  <Role name="entity" metadataName="My.Domain.IEntity`1" assembly="My.Domain" />
  <Expected type="My.Domain.Money" role="value-object" />
  <Rule id="APDDD1018" enabled="true" severity="error" />
</ArchPrecept>
```

`metadataName` 要寫完整的中繼資料名稱，泛型包含型別參數個數，如 ``My.Domain.IEntity`1``。`assembly` 填實際的組件名稱。分析器解析後會比對 Roslyn 型別的原始定義，並沿基底類別、介面和泛型條件約束辨識。`aggregate-repository` 與 `compatibility-repository` 對應的契約都需要兩個型別參數。

辨識官方契約還會核對組件名稱、主版本、文化特性與公開金鑰權杖。目前產品組件沒有強式名稱簽章。這項比對用來辨識型別，不能證明組件來源。

一般角色先看明確對應，再看內建或繼承的契約，最後才看命名條件。`transport` 會優先核對已知平台的組件和命名空間。一個型別也可能同時具有多個角色。

`Convention` 可以指定尾碼 `suffix` 或命名空間前綴 `namespace`。兩者都有時必須同時符合，命名空間以完整區段比對。明確設定的條件會取代該角色的內建命名推測，即使 `namingConventions="false"` 仍然生效。名稱本身不足以啟用要求明確契約的檢查。

### 同一角色對應多個契約

假設 `Shop.Application` 裡的 `Shop.IStock` 與 `Shop.IOrders` 都是現有的儲存庫介面，沒有繼承官方契約。只看這兩個名稱無法判斷用途。可以在專案設定檔把兩個介面都指定為 `repository`。即使關閉命名推測，分析器仍能從明確設定辨識介面和實作，回報 `configured-contract`。

```xml
<ArchPrecept version="1" profiles="core,framework" namingConventions="false" layer="application">
  <Role name="repository" metadataName="Shop.IStock" assembly="Shop.Application" />
  <Role name="repository" metadataName="Shop.IOrders" assembly="Shop.Application" />
  <Expected type="Shop.IStock" role="repository" />
  <Expected type="Shop.IOrders" role="repository" />
</ArchPrecept>
```

上例中的兩個 `Role` 可以同時存在。若複製其中一行再貼一次，角色、完整型別名稱與組件全部相同，會觸發 `APDDD0001`。同一個類別實作這兩個介面時，組件摘要裡的 `repository` 角色仍只為這個類別計一次。

若共用檔還將 `Shop.ICatalog` 指定為 `repository`，上例會取代這一組對應。要繼續檢查 `Shop.ICatalog`，請在專案檔一起列出。其他角色沿用共用檔的設定。

`Expected` 要求逐一回報這兩個型別。介面本身不適用只檢查具體類別的 [APDDD1021](../diagnostics/APDDD1021.md)，對外公開且未宣告 `sealed` 的實作類別仍會觸發它。

若想檢查查詢介面有沒有寫入方法，請改用更明確的 `query-repository` 角色。例如，[查詢練習](../dotnet/getting-started.md#2-明確選規則與角色)可以擴充成兩組互不繼承的自訂介面。若兩組各自宣告 `Delete`，兩個都指定為查詢角色時，就會有兩筆 [APDDD1001](../diagnostics/APDDD1001.md)。若關閉命名慣例且沒有其他角色依據，專案檔只保留一個對應時，就只會檢查那一個。

**0.2.0 的限制不同。** 這個版本會拒絕同檔第二筆同名 `Role`。若兩個介面都繼承 `Shop.IStore`，可以只設定一次 `<Role name="repository" metadataName="Shop.IStore" assembly="Shop.Application" />`，再保留兩筆 `Expected`。只加 `Expected` 無法建立角色。

## 宣告的評估範圍

編譯器收到任一份設定檔時，[APDDD0002](../diagnostics/APDDD0002.md) 會產生 `scopeKind=assembly` 摘要，列出組件名稱、選填的分層、規則組和各角色的型別數。省略 `Expected` 也有這筆摘要。設定有效但沒有辨識出角色時，狀態是 `no-recognized-roles`。設定無效時會標為 `not-evaluated`，請先處理 `APDDD0001`。

`Expected` 指定要追蹤的型別與角色。`applicable` 表示宣告符合適用條件。`disabled` 表示規則停用，`not-applicable` 表示不適用，`not-evaluated` 則是無法評估。即使省略 `Expected`，啟用的值物件規則遇到無法判斷的成員（例如 `object`）仍可能回報 `not-evaluated`。

要確認有沒有實際執行，請比對同一次編譯的摘要、成員紀錄、違規和設定錯誤。0.3.0 起，分析器會為明列的實體和聚合根提供 `APDDD1031` 的方法參數檢查紀錄。[報告對照範例](../dotnet/scope-report.md#用方法參數核對執行證據)

用 `dotnet build -t:Rebuild -p:ErrorLog=diagnostics.sarif` 可取得靜態分析結果。一般違規的自訂屬性包含規則識別碼（`ruleId`）、診斷編號（`diagnosticId`）、角色、辨識依據、可信程度、型別和狀態。請另行處理分析器載入錯誤和 `AD0001`。

產品規則會略過工具產生的程式碼。手寫程式若使用產生的型別或參考組件的型別，[APDDD1027](../diagnostics/APDDD1027.md) 和 [APDDD1028](../diagnostics/APDDD1028.md) 仍能檢查呼叫端的寫入與建立位置。

<a id="程序內領域事件-port"></a>
## 在程序內分派領域事件

在同一個程序內分派領域事件時，使用案例可以接收 `ArchPrecept.Contracts.Application.IDomainEventDispatcher`，或明確指定為 `domain-event-dispatcher` 的自有介面。這項契約不負責交易、儲存、重試或跨系統交付。

應用層也可以定義整合事件發布和寄件匣介面，例如 `ArchPrecept.Contracts.Application.Messaging.IIntegrationEventPublisher`、明確指定的 `integration-event-publisher` 或 `outbox-port`。介面名稱本身無法保證訊息和業務資料會一起提交。

這些介面可以排除只靠名稱推測的匯流排角色。若同時具有明確的訊息匯流排、傳輸框架或其他使用案例的角色，仍會觸發 [APDDD1016](../diagnostics/APDDD1016.md)。服務定位器則可以指定 `service-locator`，或透過 `CommonServiceLocator.IServiceLocator` 辨識。[APDDD1010](../diagnostics/APDDD1010.md) 不會只靠名稱尾碼認定它是服務定位器。

<a id="outbound-adapter-的本版語意"></a>
## 對外轉接器的檢查範圍

這組規則針對實作儲存庫、領域事件分派器、整合事件發布器或寄件匣介面的具體類別。分析器需要內建契約或明確的角色設定。兩條規則對對應的官方契約預設啟用，預設嚴重性都是警告。自有契約可以分別選用以下規則組，或逐條啟用。

- `adapters` 的 [APDDD1020](../diagnostics/APDDD1020.md) 檢查公開欄位、屬性、索引子與介面契約以外的一般方法，找出直接暴露已辨識的持久化型別的位置。建構子仍能接收資料庫內容物件。
- `framework` 的 [APDDD1021](../diagnostics/APDDD1021.md) 檢查對外公開的具體轉接器類別是否宣告 `sealed`。

## 非 HTTP 交付入口

`delivery` 規則組會為具體的 gRPC 與背景服務啟用 `APDDD1022` 到 `APDDD1024`。分析器從專案編譯時參考的組件辨識以下入口。

- `grpc-service` 的基底類別有 `Grpc.Core.Api` 提供的 `Grpc.Core.BindServiceMethodAttribute`。
- `background-service` 繼承 `Microsoft.Extensions.Hosting.Abstractions` 提供的 `Microsoft.Extensions.Hosting.BackgroundService`。

也可以用 `Role` 指定自己的入口契約。下例要追蹤實作 `IJobEntry` 的 `OrderJob`。

```xml
<ArchPrecept version="1" profiles="delivery,framework" namingConventions="false">
  <Role name="background-service" metadataName="Sample.Host.IJobEntry" assembly="Sample.Host" />
  <Expected type="Sample.Host.OrderJob" role="background-service" />
</ArchPrecept>
```

範例關閉了內建命名推測，自訂使用案例、處理程式或持久化型別需要另行設定。`framework` 也會檢查使用案例的相依，辨識來自 `Grpc.Core.Api` 的 `Grpc.Core` 命名空間及其子命名空間的傳輸型別。工具產生的 gRPC 程式碼會略過。[交付入口的設計理由](rule-design-rationale.md#delivery)

<a id="entity-與-aggregate-root-規則"></a>
## 實體與聚合根的規則

官方的實體與聚合根契約預設啟用 `APDDD1025` 到 `APDDD1032`。事件溯源基底類別也繼承聚合根契約。若自訂模型只設定了 `event-sourced-aggregate`，需要另外指定 `entity` 或 `aggregate`，再選用 `ddd` 或個別規則。可以沿用原有介面。

| 情境 | 判定 |
|---|---|
| 讀寫既有訂單 | [APDDD1025](../diagnostics/APDDD1025.md) 檢查對外或組件內可用的一般設定存取子（setter）。[APDDD1026](../diagnostics/APDDD1026.md) 檢查公開的可變集合。[APDDD1027](../diagnostics/APDDD1027.md) 檢查呼叫端對實例成員的直接寫入。 |
| 建立或還原訂單 | [APDDD1028](../diagnostics/APDDD1028.md) 對一般設定存取子與 `init` 使用相同的初始化位置判斷。符合測試專案條件時，只自動略過這一條。寫入既有物件時仍會檢查 APDDD1027。 |
| 依業務時間判斷 | 由呼叫端取得時間再以值傳入。[APDDD1029](../diagnostics/APDDD1029.md) 檢查直接讀取目前時間的位置。[APDDD1030](../diagnostics/APDDD1030.md) 檢查接收或保存時鐘的宣告。[APDDD1031](../diagnostics/APDDD1031.md) 提示方法參數直接接收時鐘的位置。 |
| 儲存或傳送訊息 | [APDDD1032](../diagnostics/APDDD1032.md) 檢查對特定外部服務的直接相依和非同步方法。對 `DbContext` 的參考另由 [APDDD1003](../diagnostics/APDDD1003.md) 檢查。自有契約要一起使用兩者時，可以選 `core,ddd`。 |

在宣告實體的專案安裝分析器，可以檢查它的成員。要找出其他專案對它的寫入和初始化位置，那些專案也要安裝分析器並提供角色設定。這組檢查只靠命名慣例無法觸發。每個方法是否維持業務規則，仍需用狀態轉換和業務案例驗證。

0.1.0 的 `ddd` 只包含值物件規則。0.2.0 加入實體規則後，既有專案可能因新增錯誤或將警告視為錯誤而無法建置。請在升級時核對[各條規則的條件和例外](../diagnostics/README.md)。

<a id="valueobject-規則的本版語意"></a>
## 值物件的檢查範圍

要確認一個價格建立後不會再變動，先看它有哪些欄位和屬性，再看這些成員保存了哪些物件。這兩條規則都需要內建契約或明確的角色設定，名稱裡含有 `ValueObject` 或 `Entity` 仍不足以辨識。請使用 ArchPrecept 自己的診斷編號。

- [APDDD1018](../diagnostics/APDDD1018.md) 檢查實例的一般設定存取子（包含 `private set`）、非 `readonly` 欄位、已知可變集合及陣列。允許 `init`，但僅供讀取的屬性也要檢查型別。靜態成員不屬於實例狀態。
- [APDDD1019](../diagnostics/APDDD1019.md) 沿欄位和屬性的宣告型別尋找實體參考，能追蹤陣列、已知集合、字典、元組、巢狀容器和泛型條件約束。未知的包裝型別即使有實體型別引數，也未必真的保存實體，這時會標為未評估。
- 純量、列舉及可判斷的不可變快照可以通過這些檢查。遇到 `object`、`dynamic`、未加條件約束的泛型、無法判定的外部型別、循環參考或走訪深度上限，請查看 `not-evaluated` 紀錄。反射與執行時共用的物件參考仍需另外確認。
- 繼承的實例成員也會受檢。已經在辨識出的基底類別處理過的成員，不會在衍生類別重複回報。若成員來自外部組件，診斷會指向採用它的型別並列出原成員路徑。

`private set` 只能限制哪些程式能修改屬性，類別自己的方法仍能改值。這也是 APDDD1018 會檢查它的原因。如果確實要保留這種做法，可以停用個別規則，或在[能說明理由的最小範圍抑制診斷](../diagnostics/README.md#調整嚴重性與局部抑制)。
