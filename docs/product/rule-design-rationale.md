---
title: "ArchPrecept 規則設計理由"
document_id: DOC-RULE-DESIGN-RATIONALE
document_version: 0.2
status: active
owner: "YuChia Wei"
lang: zh-TW
canonical_path: docs/product/rule-design-rationale.md
---

# 規則設計理由

查詢待出貨的訂單時，依狀態搜尋很合理。那麼，為什麼把 `FindByStatusAsync` 加到負責儲存訂單的介面上，會收到 [APDDD1001](../diagnostics/APDDD1001.md)？

同一筆訂單有兩種使用方式。查詢要的是清單，確認出貨則要取得最新狀態，讓訂單判斷可不可以出貨。把兩種操作拆開後，查詢可以配合畫面調整，負責儲存訂單的實作也不必跟著增加搜尋功能。代價是要多維護一份查詢契約。

以下逐項說明 ArchPrecept 選擇這些限制的理由與成本。想確認原作者或平台文件支持哪些原則，請看[方法論與平台來源](methodology-references.md)。想重現某次診斷，請從[診斷手冊](../diagnostics/README.md)找對應語言的條件、例外與正反例。

## 版本邊界

[共用規則目錄](../../rules/catalog.xml)列出規則編號、診斷編號、角色、規則組（Profile）與預設嚴重性。診斷編號相同，代表保護的責任相同。判斷一段程式碼是否違規時，還要確認語言、版本、角色與啟用設定。

- **.NET 0.3.1** 使用 Roslyn 分析編譯器看到的 C# 程式碼。下文提到的介面簽章、組件和屬性規則以這個版本為準。已發布的套件沿用[該版的目錄](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/rules/catalog.xml)。目前原始碼將實作和測試對應移至 [.NET 映射](../../rules/dotnet/bindings.xml)。設定方式見[角色與評估契約](analyzer-policy.md)和 [XML 結構](../../rules/dotnet/configuration.xsd)。
- **Rust 0.1.0 候選版** 依宣告、參考與語法判斷，28 條規則提供部分檢查。APDDD1002、APDDD1004、APDDD1007、APDDD1021 尚未實作。請先核對 [Rust 的角色與判定範圍](https://github.com/YuChia-Wei/ArchPrecept/blob/main/docs/rust/diagnostics.md)，再看各條規則的 Rust 案例。

兩種語言都能單獨使用分析器，也可以指定自有契約的角色。使用其他版本時，請從[手冊索引](../README.md)選擇相符的版本。[穩定版相容與維護](../releases/version-policy.md#穩定版相容與維護)

<a id="repository"></a>
<a id="aggregate-儲存查詢與一致性責任"></a>
## 聚合根的儲存與查詢怎麼分工

聚合（Aggregate）負責維護必須同時成立的業務條件。外部透過聚合根（Aggregate Root）操作它，透過儲存庫（Repository）取得和保存它。這項分工來自 [Eric Evans 對聚合與儲存庫的說明](methodology-references.md#s1)。[命令與查詢職責分離](methodology-references.md#s6)讓讀寫各自選擇模型，[介面隔離與相依反轉](methodology-references.md#s4)則讓呼叫端只依賴需要的操作。

ArchPrecept 進一步限制 .NET 聚合根儲存庫只提供 `FindByIdAsync` 和 `SaveAsync`。應用程式依識別碼取得聚合根，執行領域操作後再儲存。這次儲存要新增、更新資料或附加事件，取決於儲存端的契約。

查詢儲存庫或查詢服務可依條件搜尋、排序、分頁，回傳識別碼、單一數值或讀取模型。假設查到十筆待出貨訂單，真正出貨時仍要逐筆確認權限和最新狀態。若讓外部透過泛用介面直接修改訂單明細，就可能繞過訂單的限制。軟刪除也應由領域操作決定，再儲存結果。實體刪除需要另外界定權限與責任。

逐筆載入造成效能問題時，可以另外定義有筆數上限的批次操作。請先約定識別碼重複或不存在時怎麼處理，再決定回傳順序、分批方式、並行更新、部分失敗、重試與事件狀態。合併讀寫次數本身無法保證多筆訂單一起成功或一起回復。

[APDDD1001](../diagnostics/APDDD1001.md) 在 .NET 會逐一代入各個儲存庫介面的泛型引數，檢查聚合根、識別碼、繼承來的方法、實作對應與額外公開的操作。單一類別可以同時實作分開的查詢與儲存介面。直接把條件搜尋加進聚合根介面，仍會違反約定。Rust 檢查 `find_by_id`、`save` 與可辨識的建構操作，也會看查詢方法名稱和回傳的實體，尚未核對自訂契約的完整簽章。

[APDDD1013](../diagnostics/APDDD1013.md) 保護只負責查詢的 `projection`。在 .NET，分析器會確認寫入方法由哪個契約宣告，包含真正的覆寫和介面實作。Rust 只檢查能辨識的參數或欄位上的特定寫入呼叫。

另一種工作是收到出貨事件後更新供查詢的[物化檢視](methodology-references.md#s8)。這個更新者可以寫入自己負責的資料。兩者都有人稱為 projection，設定角色時請先看它負責哪一段工作。目前的分析器無法判斷更新者擁有哪些儲存區，也無法保證它只寫入自己的資料。

<a id="outbound-adapter"></a>
<a id="outbound-adapter-的持久化與封裝邊界"></a>
## 轉接器如何封裝資料庫相依

應用程式透過連接埠（Port）要求儲存訂單、分派領域事件、發布整合事件或寫入寄件匣（Outbox）。轉接器（Adapter）負責處理資料庫與訊息系統的細節。若呼叫端還得取得 `DbContext` 或 `DbSet<T>` 才能完成工作，就會跟著依賴儲存技術。[Clean Architecture](methodology-references.md#s2) 和 [Hexagonal Architecture](methodology-references.md#s3) 說明了這項分工。

[APDDD1020](../diagnostics/APDDD1020.md) 在 .NET 檢查有契約依據的具體轉接器，避免公開欄位、屬性及介面操作以外的一般方法直接暴露這些型別。建構子仍可接收相依物件，讓啟動程式負責組裝。Rust 會檢查對外公開的欄位與非建構方法簽章。改用與儲存技術無關的資料型別，通常要多寫一段轉換程式。

[APDDD1021](../diagnostics/APDDD1021.md) 建議把 .NET 轉接器留在組件內，透過公開方法註冊。若其他組件必須直接使用具體類別，可以用 `sealed` 限制繼承。採用前要確認代理物件和測試替身是否依賴繼承。Rust 沒有這條檢查。

.NET 官方契約的預設檢查可以逐條停用。使用自有契約時，請指定角色並選用 `framework` 或個別規則。相依性注入的註冊是否正確、資料與寄件匣是否一起寫入、訊息是否送達，都要另外驗證。

<a id="application"></a>
## 應用流程、入口與組裝

下單可以從網頁、訊息或背景工作開始。確認庫存、建立訂單和儲存結果的順序由使用案例（Use Case）決定。控制器與派送處理常式（Handler）負責轉換輸入和輸出，儲存庫轉接器負責資料存取。應用程式啟動時，再由組裝入口（Composition Root）選定各個實作。[Clean Architecture](methodology-references.md#s2) · [Hexagonal Architecture](methodology-references.md#s3)

**讓呼叫端看得到需要哪些物件。** 若建構子只要求一個服務容器，測試時很難看出下單還需要哪些服務。直接要求庫存和訂單儲存庫，雖然多了介面與組裝工作，卻能逐一替換。下列限制只適用於受檢角色。啟動程式仍可使用容器，使用案例也可以建立輸入物件或領域值。

- [APDDD1002](../diagnostics/APDDD1002.md) 限制 .NET 使用案例與處理常式直接依賴 `IServiceProvider`。
- [APDDD1010](../diagnostics/APDDD1010.md) 限制服務定位器與 .NET 的屬性注入。Rust 檢查欄位或方法參數裡已指定的 `service-locator`。
- [APDDD1012](../diagnostics/APDDD1012.md) 限制使用案例與處理常式自己建立儲存庫。[APDDD1006](../diagnostics/APDDD1006.md) 則限制控制器自己建立使用案例或處理常式。

**同一個使用案例可以從不同入口呼叫。** [APDDD1015](../diagnostics/APDDD1015.md) 要求 .NET 使用案例只提供一個有效的 `ExecuteAsync`。回傳型別用 .NET 的 `Task` 或 `Task<TOutput>`。最後一個參數必須是必填的 `CancellationToken`，讓呼叫端明確傳入取消要求。後續操作是否真的停止，還要看每個協作者怎麼處理。

取消權杖之前可以沒有業務參數，也可以傳入一個標準純量或專用的 `*Input` 型別。若直接傳入自己定義的 `CreateOrderCommand`，即使內容與 HTTP 無關，也會遇到命名限制。分開定義輸入型別要多寫一段轉換，但也讓訊息和應用程式可以各自演進。

分析器會核對繼承、覆寫和明確介面實作。自行宣告的同名型別無法取代 .NET 的 `Task`、`DateTime` 或 `CancellationToken`，`ValueTask` 也不符合這項回傳約定。傳輸型別要能從框架組件、契約或明確設定辨識。檢查會追蹤最多八層陣列及泛型引數，另看一層公開執行個體欄位與屬性。更深層的物件仍可能藏有 HTTP 請求。

Rust 改看公開的 `execute`、接收者、參數數量，以及輸入輸出是否包含已指定的 `transport` 型別。Rust 使用案例無須宣告 `async` 或接收 .NET 的取消權杖。

**由一個使用案例協調流程。** [APDDD1016](../diagnostics/APDDD1016.md) 限制直接依賴其他使用案例、特定供應商的訊息匯流排或傳輸框架。共同行為可依職責放入領域服務或獨立介面。.NET 檢查直接宣告的成員、參數和呼叫，包含抽象類別。Rust 檢查欄位與參數。兩者都無法完整追蹤層層包裝後的呼叫。

應用程式可以定義[事件分派、整合事件發布或寄件匣介面](messaging-contract.md)。名稱裡有 `Publisher` 或 `Dispatcher`，不代表它必然依賴某個供應商。若同一介面也暴露受限的匯流排能力，仍須處理該項相依。

**派送處理常式負責轉交。** [APDDD1017](../diagnostics/APDDD1017.md) 要求它只對接一種使用案例，避免再拿儲存庫或領域服務編排第二套流程。這會多一層轉換，卻能讓訊息和 HTTP 入口共用相同的業務流程。分析器計算可辨識的使用案例型別數，同一型別出現兩次仍算一種。每條執行路徑呼叫了幾次，需要另行確認。

[APDDD1011](../diagnostics/APDDD1011.md) 另外檢查處理方法是否同時接收命令與查詢。下單後回傳訂單編號，仍然可以是一個命令。

<a id="http"></a>
## HTTP API 的責任與查詢例外

一筆訂單找不到時，控制器決定回傳哪個 HTTP 狀態。訂單能否取消，則由應用流程和領域模型判斷。[APDDD1005](../diagnostics/APDDD1005.md) 限制控制器直接存取持久化機制，[APDDD1014](../diagnostics/APDDD1014.md) 檢查建構子有沒有直接接收儲存庫等足以繞過使用案例的相依物件。即使端點很簡單，仍可能需要一個使用案例來隔開兩種責任。

若整個 .NET 控制器只處理查詢，可評估是否用 `PureQuery` 讓它直接使用查詢儲存庫或查詢服務。預設仍建議經過使用案例。請指定完整型別名稱、組件和 `enabled`。這項設定套用到整個控制器，無法只挑一個方法，也不會自動套用到衍生類別。

分析器會檢查建構子實際接收的型別。若注入的類別同時提供查詢和儲存，就算有查詢角色也不能取得例外。通過宣告檢查後，仍要確認查詢實作沒有寫入或其他副作用。Rust 的 `controller` 沒有這項 XML 例外。

[APDDD1004](../diagnostics/APDDD1004.md) 檢查 ASP.NET Core 控制器有沒有用到 [`ApiControllerAttribute`](methodology-references.md#s9)。分析器核對平台型別，接受直接套用、繼承和組件層級的宣告。一般呈現檢視的控制器也可能受到檢查。使用 Minimal API 時，不宜用這一條推論所有端點都已受檢。路由、模型驗證和實際回應要另外測試。

<a id="delivery"></a>
## gRPC 與背景交付入口的責任

gRPC 服務接收呼叫內容和取消訊號，背景服務決定何時啟動或停止工作。兩種入口都可以交給同一個使用案例處理訂單。多一次資料轉換與組裝，就能讓測試或其他宿主重用流程。[Clean Architecture](methodology-references.md#s2) · [Hexagonal Architecture](methodology-references.md#s3)

選用 `delivery` 規則組後，請分開看三件事。HTTP 控制器的 `PureQuery` 例外不適用於這兩種入口。

- [APDDD1022](../diagnostics/APDDD1022.md) 檢查直接存取持久化機制的情況。.NET 涵蓋已辨識的 `DbContext` 與寫入方法。Rust 檢查 `db-context` 的直接參考。
- [APDDD1023](../diagnostics/APDDD1023.md) 檢查入口是否自行建立處理常式或使用案例。
- [APDDD1024](../diagnostics/APDDD1024.md) 檢查建立入口時，參數是否直接依賴儲存庫、領域服務等受限角色。

.NET 透過基底類別上的 [`BindServiceMethodAttribute`](https://github.com/grpc/grpc-dotnet/blob/master/src/Grpc.Core.Api/BindServiceMethodAttribute.cs) 辨識 gRPC 服務，透過 [`BackgroundService`](https://learn.microsoft.com/en-us/dotnet/api/microsoft.extensions.hosting.backgroundservice) 的繼承關係辨識背景服務。也可以自行指定入口角色。請從 `ServerCallContext` 取出所需資料和取消權杖再交給使用案例，避免把傳輸型別帶入內層而觸發 APDDD1015 或 APDDD1016。

Rust 請指定 `grpc-service` 或 `background-service`。兩種語言的檢查都無法保證服務已註冊、排程正確、交易成功，或重試時不會重複執行。

<a id="mapper"></a>
## 純物件 Mapper 與資料完整性

假設要把訂單轉成畫面上的摘要。複製訂單編號與總額屬於物件轉換，查詢會員目前的折扣則需要取得其他資料。ArchPrecept 的 `mapper` 只負責前一種工作。它不保留執行個體狀態、不讀取隱含的時鐘或目前使用者，也不決定業務流程。[單一職責與相依反轉](methodology-references.md#s4)

[APDDD1007](../diagnostics/APDDD1007.md) 要求 .NET 的純物件轉換器使用 `static` 類別。這項限制讓資料來源比較容易辨識，代價是無法透過注入不同執行個體來切換轉換策略。需要取得額外資料或選擇策略時，請由應用服務或轉接器先處理，再傳入轉換所需的值。

[APDDD1008](../diagnostics/APDDD1008.md) 檢查轉換器有沒有依賴儲存庫、使用案例或處理常式。Rust 也會檢查已指定角色的轉換函式，沒有 `static` 類別的要求。

[Martin Fowler 的 Data Mapper](methodology-references.md#s5) 負責在物件模型與資料庫之間轉換。重建訂單時，仍須逐一比對必要欄位、明細集合和巢狀物件。就算符合轉換器的宣告限制，也無法保證資料往返完整、結果固定或沒有副作用。

<a id="domain"></a>
<a id="領域狀態事件重建與-value-object"></a>
## 領域狀態、事件重建與值物件

**訂單可以公開品項清單，誰能修改清單？** 新增品項前，訂單得先確認數量和狀態。只要其他物件能直接寫入欄位或清空清單，就可能繞過這些檢查。

| 要確認的問題 | .NET 的例子 | Rust 的例子 |
| --- | --- | --- |
| [APDDD1025](../diagnostics/APDDD1025.md) 誰可以改寫狀態？ | `internal set` 仍允許組件內其他型別改寫。 | 對外可見的實體公開 `pub` 欄位。 |
| [APDDD1026](../diagnostics/APDDD1026.md) 拿到集合後能直接修改嗎？ | 只有 `get` 的 `List<T>` 仍能呼叫 `Clear()`。 | 公開方法從 `&mut self` 回傳集合的可變借用。 |
| [APDDD1027](../diagnostics/APDDD1027.md) 實際寫入了誰的狀態？ | 訂單直接改寫品項數量，繞過品項的方法。 | 在外部函式直接改寫實體參數的欄位。 |
| [APDDD1028](../diagnostics/APDDD1028.md) 誰能指定初始值？ | 在一般服務中用物件初始化器設定狀態。 | 在實體外直接填入結構欄位。 |

建立新訂單時要檢查業務條件，從資料庫還原舊訂單時則要保留已經發生的事實。兩種語言都為特定重建位置保留例外，但辨識方式不同。請依 APDDD1028 確認儲存庫或持久化轉換器的角色設定。

**優惠在午夜到期，要怎麼重現當時的判斷？** 由呼叫端依時區算出判斷所需的時間點，再把這個值交給領域方法。測試就能固定在截止前、剛好截止和截止後。三條規則分別處理實體[直接讀時間（APDDD1029）](../diagnostics/APDDD1029.md)、[持有時鐘或建立時接收時鐘（APDDD1030）](../diagnostics/APDDD1030.md)，以及[一般方法接收時鐘（APDDD1031）](../diagnostics/APDDD1031.md)。把時鐘從欄位改成方法參數，仍然讓實體自行決定何時讀取時間。

**把讀寫留在領域判斷之外。** [APDDD1003](../diagnostics/APDDD1003.md) 限制實體與聚合根依賴資料庫內容物件（`DbContext`），[APDDD1032](../diagnostics/APDDD1032.md) 另檢查已知的輸入輸出相依與非同步方法。這樣可以單獨測試領域條件，代價是需要在外層載入和轉換資料。[相依方向](methodology-references.md#s2)與[聚合的一致性邊界](methodology-references.md#s1)提供這項分工的依據。檢查只涵蓋能辨識的型別與操作。哪些條件該由哪個物件維護，跨聚合時如何協調，仍要用業務案例判斷。

**重播之後，訂單狀態應該相同。** 若確認訂單時只改欄位，重播就會少一筆確認事件。採用[事件溯源](methodology-references.md#s7)後，新事件和歷史事件共用轉換邏輯。重播期間不應新增待提交事件或重做外部操作。團隊也要維護事件格式、版本演進和重建測試。普通聚合根無須為此改用事件溯源。

[APDDD1009](../diagnostics/APDDD1009.md) 檢查具有 `event-sourced-aggregate` 角色的型別。.NET 的命名慣例可以讓型別受到檢查。要取得狀態轉換的例外，則要由內建或明確指定的根型別宣告可覆寫的 `void When(TEvent)`。一般同名方法、轉換方法內的匿名函式和區域函式都沒有這項例外。

.NET 會檢查方法中直接指派、遞增或遞減目前執行個體成員的操作，包含繼承來的成員。建構子、初始設定和透過集合方法造成的變更不在這項檢查內。輔助方法內的直接寫入仍按該方法判斷。Rust 檢查 `self` 欄位的直接指派與複合指派，允許 `EventState` 或已對應的 `event-state` 特徵（trait）中符合條件的 `when`。事件是否已經寫入、何時確認版本，請分別看 [.NET 事件溯源契約](event-sourcing-contract.md)與 [Rust 的重播與提交](https://github.com/YuChia-Wei/ArchPrecept/blob/main/docs/rust/contracts.md#重播與提交)。

**值物件（Value Object）共用後仍應代表相同的值。** [值語意與不變性](methodology-references.md#s1)是這項限制的理由。[APDDD1018](../diagnostics/APDDD1018.md) 對 .NET 官方值物件契約預設啟用。自有契約可指定角色並選用 `ddd` 或個別規則。一般寫入存取子即使標成 `private` 或 `protected` 也會受到限制，另外還會檢查可寫欄位和已知可變集合。更新時要建立新值，儲存與序列化方式也要配合。

.NET 允許 `init`，仍要檢查成員型別。Rust 檢查公開欄位、特定可變借用和能辨識的內部可變型別。單看 `record`、沒有寫入存取子的屬性或唯讀集合介面，都不足以保證其中的每個物件都無法改變。

[APDDD1019](../diagnostics/APDDD1019.md) 另限制值物件持有實體或聚合根。以收件地址為例，若地址直接指向會員物件，之後修改會員資料可能連舊訂單的地址都一起改變。只需辨識會員時可以保存識別碼。需要當時的地址時，請另外保存不可變的地址快照。代價是要決定複製哪些資料、何時取值。這是產品採用的保守限制。遇到不明的包裝型別，僅憑泛型引數無法判斷實際持有的內容。

<a id="evidence"></a>
<a id="設定覆蓋與結論的證據責任"></a>
## 沒有收到診斷時如何確認檢查範圍

建置成功卻沒看到預期的 .NET 診斷時，先確認編譯器是否載入分析器，並透過 `AdditionalFiles` 收到設定檔。檔案放在專案目錄裡，編譯器未必會讀取。

- [APDDD0001](../diagnostics/APDDD0001.md) 指出無效或有歧義的設定。這次編譯會停止評估產品規則，請先修正設定。
- [APDDD0002](../diagnostics/APDDD0002.md) 在收到設定時回報組件摘要。即使沒有辨識出任何角色，仍然有摘要。透過 `Expected` 指定型別後，還能分辨適用、停用、不適用與未評估。`applicable` 只表示符合檢查條件。

Rust 請核對[退出碼、已執行與略過的檢查](https://github.com/YuChia-Wei/ArchPrecept/blob/main/docs/rust/getting-started.md#判讀報告)。只要有部分規則未評估，就要保留這項限制。兩種語言都要一起看實際輸入、啟用範圍、違規、停用或抑制的項目。若只留下建置成功或零筆診斷，日後很難分辨是修正了問題，還是縮小了檢查範圍。

## 尚未定義的政策

目前仍有兩個問題需要先釐清適用情境，現有診斷都沒有強制這兩項限制。

- **是否全面禁止聚合根提供靜態工廠方法？** 先分清建立新物件時要維護的條件，以及還原已儲存狀態時要保留的資料。[工廠的責任](methodology-references.md#s1)本身不足以支持全面禁用。
- **跨限界上下文（Bounded Context）的互動是否一律要用訊息佇列？** 要先確認交付需求和各方責任。[Hexagonal Architecture](methodology-references.md#s3)允許不同的互動技術，沒有據此限定單一傳遞方式。
