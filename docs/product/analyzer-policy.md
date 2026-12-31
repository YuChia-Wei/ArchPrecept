# Analyzer 設定、角色與評估契約

此頁說明 Analyzer 設定、角色辨識及診斷範圍。[0.3.1 版本說明](../releases/0.3.1.md) · [規則設計依據](rule-design-rationale.md) · [方法論來源](methodology-references.md)

## 目前預設與選用

從 0.3.0 起，安裝 Analyzer 後，凡實作或繼承官方契約的型別，預設啟用該契約角色在 [Catalog](../../rules/catalog.xml) 對應的全部規則。無須提供 XML、`Role` 或 `Expected`。選擇其他 Profile 或關閉命名慣例仍會檢查這些型別。[用實際建置驗證](../dotnet/getting-started.md#驗證官方契約的預設檢查)

| 官方契約或基底 | 自動啟用的規則 | 受檢對象 |
|---|---|---|
| `IDomainEntity<T>`、`DomainEntity<T>`、`IAggregateRoot<T>`、`AggregateRoot<T>` | APDDD1003、APDDD1025–APDDD1032 | 型別、成員及對該型別的寫入或初始化 |
| `IESAggregateRoot<T>` | APDDD1003、APDDD1025–APDDD1032 | 繼承 Aggregate 契約，儲存端介面未宣告 `When` |
| `EsAggregateRoot<T>` | 上列規則及 APDDD1009 | 另檢查[事件轉換以外的直接狀態修改](../diagnostics/APDDD1009.md) |
| `IValueObject`、`ValueObject` | APDDD1018、APDDD1019 | 值物件的狀態與 Entity 引用 |
| `IAggregateRepository<,>`、`IDomainRepository<,>`、`IQueryRepository` | APDDD1001、APDDD1020、APDDD1021 | Repository 的有效契約及具體 Adapter |
| `IDomainEventDispatcher`、`IIntegrationEventPublisher` | APDDD1020、APDDD1021 | 具體 Adapter |

每條規則仍依其觸發條件執行。例如 APDDD1021 只要求對外公開的具體 Adapter 封裝，APDDD1028 保留測試專案例外。呼叫端檢查需要在編譯該呼叫端的專案載入 Analyzer。只參考套件、持有一個 port 或實作沒有對應規則的事件資料介面，都不會擴大整個專案的檢查範圍。

Profile 另外控制一般適用範圍，包含自有契約。未指定時採 `legacy`，啟用 APDDD1001–APDDD1017，命名慣例預設開啟。名稱證據標為低信心。自有契約若同時繼承官方契約，即使角色證據優先顯示為 `configured-contract`，仍會套用官方契約的預設檢查。

提供設定時可選 `core`、`web-api`、`messaging`、`event-sourcing`、`framework`、`ddd`、`adapters`、`delivery` 的聯集。`framework` 表示本產品明列的 ExecuteAsync／static Mapper／薄 Handler 等慣例，不表示已安裝或驗收協作 Framework。APDDD1018 與 APDDD1019 包含於 `ddd`，預設 Warning；也可由個別 Rule 明確啟用。實際規則清單、預設值、角色與來源統一由 [Catalog](../../rules/catalog.xml) 提供。

自 `0.1.0` 起，`0.1.x` 修補版維持同一穩定線相容，涵蓋 Diagnostic ID、判定語意、預設 Profile 與 severity、設定 schema 及公開報告欄位。會使既有受支援建置失敗的變更使用下一條不相容版本線。各版的 Catalog、實作、設定、文件與套件須一致。[穩定版相容與維護](../releases/version-policy.md#穩定版相容與維護)

## 選定政策與精確度改進

- Aggregate Repository 保留 identity-load／save，Query Repository 負責 criteria／搜尋及 read model。批次載入與 physical purge 是有明確需求、失敗及一致性語意的個別 port，不擴充所有 Aggregate Repository。
- 純物件 Mapper 採 static-only；I/O、資料補齊與流程編排由其各自責任承擔。static 檢查不證明純函式，persistence Data Mapper 也不等同本產品的純 mapper 角色。
- Controller 預設對接 UseCase；dispatch Handler 轉接一個 UseCase 目標。UseCase 採 ExecuteAsync、專屬 Input 及 required CancellationToken，並保留無輸入與標準 scalar 例外。多步驟目標由自己的 UseCase 組織 Domain 與 ports，不串接其他 UseCase。
- 此版使用精確技術符號、繼承後的有效契約及實際 port 視圖。Repository 按每個 Aggregate／ID 契約及 adapter 實作對應分析；UseCase 支援繼承／override／顯式實作。這些局部型別／語法檢查不證明完整依賴、純度或副作用。

上述政策的理由與成本在規則設計文件直接說明；不把每個具體 .NET 形狀宣稱為方法論定理。其他架構模式須先有獨立的需求與判定契約，未定義的模式不能視為目前已支援。

### 尚未實現的判定範圍

schema version 1 支援精確 Controller 層級 `PureQuery` 選擇；不提供 action／endpoint method selector、任意 transition method selector、Repository finder mode 或 Mapper purity engine。APDDD1014 的例外同時要求明選與 query-only 宣告能力。APDDD1017 計算 UseCase 相依型別，不驗證恰好一次呼叫；APDDD1004 即使支援有效 inherited／assembly attribute，仍可能檢查一般 MVC Controller，未縮限 API／MVC 適用性。各規則完整 predicate 與限制見[診斷說明](../diagnostics/README.md)。

## 設定合併

採用者透過 MSBuild `AdditionalFiles` 明確加入 `archprecept.repository.xml` 與／或 `archprecept.project.xml`。檔案必須唯一且符合 [.NET 設定結構](../../rules/dotnet/configuration.xsd)。已傳入但無法讀取的檔案、重複、未知鍵／角色／Profile、無效值、無法解析的明確 mapping 均回報 APDDD0001；此狀態不算合規。未加入 AdditionalFiles 的設定檔不會被 Analyzer 看見，不能依沒有 APDDD0001 就推論設定已載入。

先合併 repository 與 project 設定，再取有效 Profile 與受檢型別官方契約規則的聯集。接著套用個別 Rule 的 `enabled` 和 `severity`，最後由 Roslyn 處理 `dotnet_diagnostic.APDDDxxxx.severity` 與命令列設定。Project 只覆寫明確提供的項目。Profile 集合整組替換，Role mapping 依角色整組替換，Convention 依 role、Expected 依 type、Rule 依 id 覆寫。`<Rule id>` 使用 Catalog 中的 Roslyn 診斷 ID，例如 `APDDD1018`。`enabled="false"` 或 `severity="none"` 可停用對應規則，包括官方契約的預設檢查。`enabled="true"` 可讓同一規則也適用其他符合條件的型別。只提高標準 severity 不會自行啟用規則。

`layer` 是 `archprecept.project.xml` 專用的選填屬性，接受 `domain`、`application`、`infrastructure`、`persistence`、`delivery` 和 `composition-root`。在 repository 設定填寫 `layer`、填入空值或未知值均會觸發 [APDDD0001](../diagnostics/APDDD0001.md)。省略時分層維持未指定，仍可沿用 repository 設定與預設 Profile。分層描述專案所屬的架構層，個別規則依其規則契約判斷適用性。

`PureQuery` 以完整 `type` metadata name 與 `assembly` 為鍵，`enabled` 必填；project 同鍵值覆寫 repository。只對該 Controller 生效，不隱含衍生 Controller 或某個方法也獲選。無法唯一解析或選到非 Controller 時回報 APDDD0001，不放寬整個 query role。

```xml
<ArchPrecept version="1" profiles="web-api,framework" namingConventions="false">
  <Role name="query-service" metadataName="My.Application.IProductReader" assembly="My.Application" />
  <PureQuery type="My.Api.ProductQueryController" assembly="My.Api" enabled="true" />
</ArchPrecept>
```

上述 Controller 仍須由真正 ControllerBase 或明確 controller mapping 辨識。query-only 視圖讀有效公開 methods、properties／indexers、fields／events，拒絕已宣告寫入、ref/out／ref-return、公開可變狀態、Entity／Aggregate 或禁止 port 能力。它只證明這個宣告視圖，不分析方法體是否偷寫資料。

```xml
<ArchPrecept version="1" profiles="core,web-api,ddd" namingConventions="false">
  <Role name="value-object" metadataName="My.Domain.IValue" assembly="My.Domain" />
  <Role name="entity" metadataName="My.Domain.IEntity`1" assembly="My.Domain" />
  <Expected type="My.Domain.Money" role="value-object" />
  <Rule id="APDDD1018" enabled="true" severity="error" />
</ArchPrecept>
```

所有明確契約使用完整 metadata name（泛型 arity 用反引號），assembly 為實際組件名稱；以 Roslyn symbol equality 比對解析後原始定義，沿 interface／base／generic constraint 傳遞。內建來源另檢查組件身分（名稱、culture、public key token；版本採同一 major 的相容範圍），不依簡單型別名取得內建豁免。本產品組件目前未簽章，組件名稱不是防偽或安全邊界。

同一角色優先序：明確 mapping → 內建契約 → 繼承契約 → 明確選用的 Convention。`Convention` 可指定 suffix 與 namespace 前綴，兩者皆指定時必須同時符合；namespace 以完整區段比對。未啟用命名慣例時，同名無關型別不作為角色證據。多角色可同時存在；合法 domain-event-dispatcher 不豁免另一個禁止的 bus／transport／Use Case 角色。

### 同一角色對應多個契約

這是保留自有介面的選用方式。假設 `Shop.Application` 的 `Shop.IStock` 與 `Shop.IOrders` 已是既有的儲存庫介面，兩者都沒有繼承官方契約。單靠這兩個名稱無法判斷它們的責任。團隊可以在 `archprecept.project.xml` 明確指定各自的角色，並選擇要套用的 Profile。即使停用命名慣例，各介面與其實作仍能取得 `configured-contract` 證據。

```xml
<ArchPrecept version="1" profiles="core,framework" namingConventions="false" layer="application">
  <Role name="repository" metadataName="Shop.IStock" assembly="Shop.Application" />
  <Role name="repository" metadataName="Shop.IOrders" assembly="Shop.Application" />
  <Expected type="Shop.IStock" role="repository" />
  <Expected type="Shop.IOrders" role="repository" />
</ArchPrecept>
```

同檔以角色、完整 metadata 名稱和組件辨別契約。完全重複、無法唯一解析或不符合該角色的泛型參數要求，都會使設定無效。若 repository 層另綁定 `Shop.ICatalog` 到 `repository`，上例會取代該角色的全部映射。要保留它，請在 project 層一併列出。其他角色沿用原設定。同一類別實作兩個契約，該角色仍只計一次。

`Expected` 要求逐型別回報。介面本身不適用只檢查具體類別的 [APDDD1021](../diagnostics/APDDD1021.md)，但未密封的公開實作類別仍會觸發它。若要檢查 [APDDD1001](../diagnostics/APDDD1001.md) 的特定 port 契約，請依實際用途映射該規則的子角色。

**已發布的 0.2.0** 仍會拒絕同檔第二筆同名 Role。若兩個介面已繼承共用的 `Shop.IStore`，可改為只映射一次 `<Role name="repository" metadataName="Shop.IStore" assembly="Shop.Application" />`，保留上述兩筆 `Expected`。只加 `Expected` 無法建立角色。

## 宣告的評估範圍

編譯透過 AdditionalFiles 收到 repository 或 project 設定時，APDDD0002 回報 `scopeKind=assembly` 並提供組件名稱、選填分層、有效 Profile 及本次來源組件命中的角色計數。即使省略 `Expected`，有效但沒有已辨識角色的外圍組件仍會回報 `no-recognized-roles`。無效設定回報 `not-evaluated`，詳細錯誤由 APDDD0001 提供。組件摘要聚焦設定與角色辨識，跨組件依賴及執行期驗收仍須另取證據。

`Expected` 指定要逐規則回報覆蓋情形的型別與角色。型別狀態包括 `applicable`、`not-evaluated`、`disabled` 與 `not-applicable`。已啟用的 Value Object 規則遇到無法分析的狀態，例如 `object` 成員，即使省略 `Expected`，仍會針對該成員回報 `not-evaluated`。判讀時應合併同次編譯的範圍摘要、成員回報、實際違規、設定錯誤與載入狀態。`applicable` 僅表示宣告符合適用條件。0.3.0 另為明列的 Entity 與 Aggregate 提供 APDDD1031 的方法檢查紀錄。[APDDD0002 的觸發條件與判讀](../diagnostics/APDDD0002.md#適用範圍與觸發條件) · [報告對照範例](../dotnet/scope-report.md#用方法參數核對執行證據)

一般規則診斷 properties 包含 Catalog 規則 ID（`ruleId`）、Roslyn 診斷 ID（`diagnosticId`）、角色、證據、信心、型別與狀態，可由 `dotnet build -p:ErrorLog=diagnostics.sarif` 擷取。一般規則略過 generated code。APDDD1027／APDDD1028 仍可檢查手寫程式對產生型別或參考組件的使用。明確宣告的評估範圍與原因見 [APDDD0002](../diagnostics/APDDD0002.md)。Analyzer 載入錯誤與 AD0001 必須由 consumer／CI 另外當成失敗。

## 程序內領域事件 port

真正 `ArchPrecept.Contracts.Application.IDomainEventDispatcher`，或明確映射的自有 `domain-event-dispatcher`，可以注入 Use Case。其責任是程序內領域事件分派；不提供 Outbox、交易原子性、持久化或可靠傳遞。衍生 port 若混入禁止的 bus／mediator／transport／另一 Use Case，禁止角色優先，仍產生 APDDD1016。只靠同名或改名不得取得合法 port 豁免。

`ArchPrecept.Contracts.Application.Messaging.IIntegrationEventPublisher` 與明確映射的 `integration-event-publisher`／`outbox-port` 同樣是 Application-owned 能力；不由名稱推定 Outbox 原子性。合法 port 只排除自身的低信心 bus 名稱，混入精確 bus／transport／UseCase 仍禁止。`service-locator` 亦可明確映射；內建辨識 CommonServiceLocator 的實際契約，普通名稱尾碼不再構成該能力證據。

## Outbound Adapter 的本版語意

[APDDD1020](../diagnostics/APDDD1020.md) 與 [APDDD1021](../diagnostics/APDDD1021.md) 對官方 port 實作預設啟用，均為 Warning。自有契約分別由 `adapters`、`framework` 或個別 Rule 啟用。共同以內建或明確映射辨識非抽象的 Repository、Domain Event Dispatcher、Integration Event Publisher 或 Outbox Port 具體實作。APDDD1020 檢查具體類別宣告的公開欄位、屬性、索引子與非 Port 一般方法是否直接暴露已辨識的 ORM 型別，允許建構式注入。APDDD1021 檢查對外公開的具體類別是否具 `sealed` 宣告。手冊列出適用範圍與設定方式。

## 非 HTTP 交付入口

選用 `delivery` 會為具體 `grpc-service` 與 `background-service` 類別啟用 APDDD1022～APDDD1024。內建 gRPC 判定確認基底型別具編譯參考 `Grpc.Core.Api` 中的 `Grpc.Core.BindServiceMethodAttribute`，背景服務判定確認繼承 `Microsoft.Extensions.Hosting.Abstractions` 中的 `Microsoft.Extensions.Hosting.BackgroundService`。Analyzer 可獨立使用，依 consumer 編譯參考辨識平台身分。自有入口可用精確 `Role` 映射，並以 `Expected` 取得適用狀態。

```xml
<ArchPrecept version="1" profiles="delivery,framework" namingConventions="false">
  <Role name="background-service" metadataName="Sample.Host.IJobEntry" assembly="Sample.Host" />
  <Expected type="Sample.Host.OrderJob" role="background-service" />
</ArchPrecept>
```

上述例子要求 `OrderJob` 實作 `IJobEntry`。實作中的自有 Use Case、Handler、持久化等角色可依需要另行精確映射。`framework` 啟用既有 Use Case 規則，涵蓋 `Grpc.Core.Api` 組件中 `Grpc.Core` 命名空間及子命名空間的傳輸型別。生成的 gRPC stub 沿用標準 generated code 排除。 [交付入口理由](rule-design-rationale.md#delivery)

## Entity 與 Aggregate Root 規則

APDDD1025–APDDD1032 自動套用於官方 Entity／Aggregate Root 契約。使用自有契約時，請精確映射角色並選用 `ddd` 或個別規則。內建 ES Aggregate 繼承 Aggregate 契約。自有 ES 模型若只映射 `event-sourced-aggregate`，要採用這些規則時可再映射其 `entity` 或 `aggregate` 契約。自有模型無須引入 ArchPrecept Contracts。

| 情境 | 判定 |
|---|---|
| 讀寫既有訂單 | APDDD1025 檢查可對外或同組件開放的普通 setter。APDDD1026 檢查公開的可變集合。APDDD1027 檢查呼叫端直接寫入實例成員。 |
| 建立或還原訂單 | `init` 可表達建立後固定的資料。APDDD1028 對一般 setter 與 `init` 使用同一套初始化位置判定。編譯設定標記為測試專案時，僅自動略過 APDDD1028。既有物件的寫入仍按 APDDD1027 判斷。[建立與還原](../diagnostics/APDDD1028.md) |
| 依某個業務時間判斷 | 呼叫端取得時間後以值傳入。APDDD1029 檢查已知的 .NET 讀時 API。APDDD1030 檢查持有 `System.TimeProvider` 或其衍生型別，APDDD1031 提示一般方法直接接收這些型別。 |
| 儲存或傳送訊息 | APDDD1032 檢查特定 I/O 型別的直接相依及非同步方法。DbContext 的型別參考另由 APDDD1003 檢查；同時需要兩者時可組合 `core,ddd`。 |

在宣告 Entity 的專案掛載 Analyzer 可檢查成員形狀。APDDD1027／APDDD1028 在編譯呼叫端時檢查寫入及建立位置，所以呼叫端也要掛載 Analyzer 並提供角色設定。僅用名稱慣例得到的角色證據不足以觸發這些規則。方法是否維護業務不變條件，仍須用實際狀態轉換與業務範例驗證。

`0.1.0` 的 `ddd` 只含 VO 規則。已選此 Profile 的專案升級到含 Entity 規則的版本時，可能因新增錯誤或 warnings-as-errors 中斷建置。此變更由 0.2.0 版本線交付。各規則的觸發位置、例外及嚴重性設定見[診斷目錄](../diagnostics/README.md)。

## ValueObject 規則的本版語意

分配 APDDD1018（VO 可變狀態）與 APDDD1019（VO Entity 參考），不沿用其他產品 DDD001／DDD002 的識別碼。只以精確內建／明確映射辨識 VO／Entity，不以名稱含 ValueObject／Entity 推定。

- APDDD1018 檢查 instance 一般 setter（含 private）、非 readonly field，以及已知可變集合／陣列。init 本身允許；readonly／getter-only 不免除成員型別檢查。靜態成員不屬 instance 狀態。
- APDDD1019 檢查 instance property／field 宣告型別，追蹤 Entity、陣列、已知 collection／dictionary、tuple、nested container 與 generic constraint，回報具體路徑。未知 wrapper 的型別引數不等於真的持有 Entity，回報未評估而不製造違規。
- scalar、enum、可解析的 immutable snapshot 可通過這些有界檢查；object／dynamic、無約束 generic、未知 metadata reference type、循環或深度上限標為未評估。此規則不是 deep immutability 證明，也不推論反射或執行期 alias 行為。
- 繼承的 instance 成員納入檢查。已由被辨識基底處理的相同成員不在衍生型別重複報錯；來源外成員的診斷定位到採用者型別並說明原成員路徑。

上述嚴格 private setter 政策保護 VO 的狀態不變意圖；只允許外部不可寫不是本版另一模式。採用者可停用個別規則，或在有理由的最小範圍套用 suppression。
