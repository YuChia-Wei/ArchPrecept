---
title: "ArchPrecept 方法論與平台參考來源"
document_id: DOC-METHODOLOGY-REFERENCES
document_version: 0.2
status: active
owner: "YuChia Wei"
lang: zh-TW
canonical_path: docs/product/methodology-references.md
---

# 方法論與平台參考來源

為什麼聚合根儲存庫只能依識別碼載入聚合根？領域驅動設計（Domain-Driven Design）說明了儲存庫的責任。只保留依識別碼載入和儲存這兩個操作，則是 ArchPrecept 為了隔開查詢與寫入所做的選擇。要了解這個取捨，請看[規則設計理由](rule-design-rationale.md#repository)。要判斷手上的程式碼會不會觸發檢查，請看 [APDDD1001](../diagnostics/APDDD1001.md) 中對應語言的說明。

以下整理各項設計採用的作者原文或官方文件。初次查閱日期為 2026-10-29，這次核對連結與引用章節的日期為 2026-12-31。平台文件可能隨版本更新。請依專案實際使用的版本驗證執行結果。

每項來源都列出作者或發布組織、作品、可查的日期或版本，以及引用位置。無法核實授權的鏡像、轉載和手稿不作為規則依據。下文是 ArchPrecept 對各項原則的解讀，不代表原作者為產品背書。

S1 的改寫依該版明列的授權保留署名、作品、來源、授權連結及改寫說明。S2 到 S9 只提供來源連結和自行撰寫的摘要。公開可讀的文章、書籍和教材各有授權條件。若要另行重製、翻譯或散布程式碼、圖表等素材，請先核對該項素材的授權與署名要求。

<a id="s1"></a>
## S1：Domain-Driven Design Reference

Eric Evans，*Domain-Driven Design Reference*，2015-03。使用 [Domain Language 官方入口](https://www.domainlanguage.com/ddd/reference/)及[官方 PDF](https://www.domainlanguage.com/wp-content/uploads/2016/05/DDD_Reference_2015-03.pdf)。相關位置為印刷頁 12（Value Objects）、16（Aggregates）、17（Repositories）、18（Factories）及 22（Assertions）。

值物件（Value Object）用內容表達一個值。聚合（Aggregate）負責維護必須同時成立的業務條件。儲存庫（Repository）讓應用程式取得模型物件，工廠（Factory）則封裝建立物件的過程。這些原則可以解釋各自的責任，仍容許不同的實作。ArchPrecept 另行限制聚合儲存庫的載入方式、值物件的私有寫入存取子（`private set`），以及值物件能否持有實體。產品沒有全面禁止工廠。

本頁與規則設計理由對上述內容進行摘要、重組和改寫。原作 © 2015 Eric Evans，作品及來源如上。該版封面明列 [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/) 授權。這項說明只適用於引用的版本。原書、*Pattern Summaries* 和其他版本請分別核對授權。

<a id="s2"></a>
## S2：The Clean Architecture

Robert C. Martin，[*The Clean Architecture*](https://blog.cleancoder.com/uncle-bob/2012/08/13/the-clean-architecture.html)，2012-08-13。使用 Dependency Rule、Use Cases、Interface Adapters 及 Crossing Boundaries 各節。

使用案例負責協調應用流程，外層轉接器處理輸入和輸出。相依方向由外往內，讓內層政策可以獨立於交付機制。ArchPrecept 另行約定一個派送處理器只對接一種使用案例。`ExecuteAsync`、以 `Input` 結尾的型別、`Task` 和必要的取消權杖則是 .NET 的具體約定。

<a id="s3"></a>
## S3：Hexagonal Architecture

Alistair Cockburn，[*Hexagonal Architecture*](https://alistair.cockburn.us/hexagonal-architecture)，HaT Technical Report 2005.02，2005-09-04 v0.9。使用 Intent、Motivation 及 Ports and Adapters 的說明。

應用程式可以由使用者、其他程式、測試或批次作業驅動，也可以隔離外部裝置及資料庫。連接埠（Port）描述應用程式需要的互動，轉接器（Adapter）負責接上具體技術。入口可以採用 HTTP、訊息佇列或其他方式。介面數量與資料夾結構由採用端決定。

<a id="s4"></a>
## S4：SOLID

Robert C. Martin，[*Solid Relevance*](https://blog.cleancoder.com/uncle-bob/2020/10/18/Solid-Relevance.html)，2020-10-18。採用其中的單一職責、里氏替換、介面隔離與相依反轉原則。

按照變更原因劃分責任，讓呼叫端只依賴需要的操作。高層政策依賴抽象，替代實作也要遵守呼叫端所依賴的行為。ArchPrecept 據此限制特定角色可以公開的操作和可以使用的協作者。光看類別數量、參數數量或 `static` 修飾詞，無法判斷替代後的行為是否符合約定。

<a id="s5"></a>
## S5：Data Mapper

Martin Fowler，[*Data Mapper*](https://martinfowler.com/eaaCatalog/dataMapper.html)，2003-03-05。

Data Mapper 負責在物件模型與資料庫之間轉換資料。ArchPrecept 的 `mapper` 只在記憶體中的物件之間做轉換。若轉換途中還要查詢資料庫，請分開處理資料取得和物件轉換。要求後者使用 `static` 類別是 .NET 的產品選擇。

<a id="s6"></a>
## S6：CQRS

Martin Fowler，[*CQRS*](https://martinfowler.com/bliki/CQRS.html)，2011-07-14。

命令與查詢職責分離（Command Query Responsibility Segregation）允許更新與讀取各自使用適合的模型，維護兩套模型也會增加複雜度。ArchPrecept 在選用這項分工的範圍內，分別檢查儲存庫、查詢服務與處理器。系統仍可共用資料庫，無須為此引入訊息中介軟體。判斷命令和查詢時要看操作目的。命令也可以回傳結果。

<a id="s7"></a>
## S7：Event Sourcing

Martin Fowler，[*Event Sourcing*](https://martinfowler.com/eaaDev/EventSourcing.html)，2005-12-12，作者標示為 draft。使用狀態重建及 External Updates 的討論，保留其草稿性質。

重播歷史事件可以還原狀態。若重播訂單時又寄出一次確認信，就把重建狀態和對外操作混在一起了。ArchPrecept 據此分開處理狀態轉換、待提交事件和提交確認。各語言的轉換方法、儲存是否成功、交易能否一起完成，以及訊息會不會重複送達，須分別檢查。

<a id="s8"></a>
## S8：Event Sourcing 平台模式

Microsoft Azure Architecture Center，[*Event Sourcing pattern*](https://learn.microsoft.com/en-us/azure/architecture/patterns/event-sourcing)。參考 Solution、Workflow、Pattern advantages 與 Issues and considerations。

事件可以用來重建狀態，也可以更新事先整理好的查詢資料（物化檢視）。更新者要處理同一筆事件重複送達的情況，查詢服務則只讀取結果。ArchPrecept 區分這兩項責任，儲存方式與平台仍由採用端決定。

<a id="s9"></a>
## S9：ApiControllerAttribute

Microsoft，ASP.NET Core 10.0。參考 [ApiControllerAttribute](https://learn.microsoft.com/en-us/dotnet/api/microsoft.aspnetcore.mvc.apicontrollerattribute?view=aspnetcore-10.0) 的 Definition，以及 [Create web APIs with ASP.NET Core](https://learn.microsoft.com/en-us/aspnet/core/web-api/?view=aspnetcore-10.0#apicontroller-attribute) 的 ApiController attribute、Attribute on multiple controllers 和 Attribute on an assembly。

`ApiControllerAttribute` 可以直接套在控制器上，透過基底類別繼承，或套用到整個組件。ArchPrecept 的 .NET 分析器檢查這三種宣告方式。一般用來呈現檢視的控制器也可能取得 `controller` 角色，採用前請先確認檢查範圍。靜態檢查無法驗證各版本的路由、模型繫結或實際 HTTP 回應。

## 來源與規則的使用原則

[診斷手冊](../diagnostics/README.md)的「設計理由與取捨」會說明每個限制保護什麼、適用於誰，以及採用後要付出的成本。規則可以比引用的原則嚴格。遇到兩種語言的判定差異，請回到各自的實作與案例核對。APDDD0001 與 APDDD0002 則來自 .NET 分析器自己的[設定與評估契約](rule-design-rationale.md#evidence)。
