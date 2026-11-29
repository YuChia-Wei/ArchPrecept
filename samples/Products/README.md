# Products 套件範例

建立及讀取產品的一個小流程。HTTP Controller 將 request 轉為 Input，UseCase 建立 Product 並呼叫 Repository port；Domain 要求名稱不可空白、價格不可為負。`ProductPrice` 是不可變 VO。`InMemoryProductRepository` 只提供程序內儲存，重啟會遺失資料，沒有交易、持久化、跨程序一致性、Outbox 或 broker 保證。

API 透過 NuGet 精確引用 Contracts.Application 與 Analyzers.Core，並取得 Application 的 Domain 傳遞相依。預設版號為 `0.1.0-preview.2`，`ArchPreceptVersion` 可指定另一版。測試專案以 ProjectReference 引用範例 API。

## 還原與執行

將整個 `samples/Products` 複製到 checkout 外的練習目錄。進入複本的根目錄，準備 .NET SDK 8 或 10，並依安裝指南建立 `NuGet.Config`。可使用同版的本機成品，或確認 `0.1.0-preview.2` 已可從選定的公開 feed 還原。NuGet.org 仍提供 xUnit 等外部相依。[選擇還原來源與認證](../../docs/getting-started.md#選擇還原來源) · [0.1.0-preview.2 套件來源](../../docs/releases/0.1.0-preview.2.md#取得套件) · [0.1.0-preview.1 範例與命令](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.1.0-preview.1/samples/Products/README.md)

```powershell
$version = '0.1.0-preview.2'
$tfm = 'net8.0'
dotnet restore Tests/Products.Tests.csproj "-p:ArchPreceptVersion=$version" "-p:SampleTargetFramework=$tfm" --configfile NuGet.Config
dotnet test Tests/Products.Tests.csproj "-p:ArchPreceptVersion=$version" "-p:SampleTargetFramework=$tfm" --no-restore
dotnet run --project Api/Products.Api.csproj "--property:ArchPreceptVersion=$version" "--property:SampleTargetFramework=$tfm" --no-restore -- --urls http://127.0.0.1:5080
```

使用 SDK 10 時可將 `$tfm` 改成 `net10.0`。還原、測試與執行應使用相同版號和 TFM。從 repository 執行整組套件驗證的方式見[範例索引](../README.md)。

另一個終端送出成功與失敗請求：

```powershell
$created = Invoke-RestMethod -Method Post http://127.0.0.1:5080/products -ContentType application/json -Body '{"name":"Notebook","price":12.5}'
Invoke-RestMethod "http://127.0.0.1:5080/products/$($created.id)"
Invoke-WebRequest -Method Post http://127.0.0.1:5080/products -ContentType application/json -Body '{"name":"Notebook","price":-1}' -SkipHttpErrorCheck
```

建立回傳 201 與 Location；讀取存在項目回傳 200，未知 ID 回傳 404，違反 invariant 回傳 400。HTTP 測試在 loopback 隨機 port 啟動 Kestrel，另測試 UseCase 失敗時不呼叫儲存；不需 DB 或其他外部服務。

## 看見診斷並恢復

正常範例可建置。`violations/BadPrice.cs.txt` 是故意違規的來源。停止執行中的 API 後，在已成功還原的練習複本執行以下命令，應出現 APDDD1018（setter）與 APDDD1019（Product Entity 參考）。

```powershell
Copy-Item -LiteralPath violations/BadPrice.cs.txt -Destination Api/Violation.cs
dotnet build Api/Products.Api.csproj "-p:ArchPreceptVersion=$version" "-p:SampleTargetFramework=$tfm" --no-restore
```

移除練習生成的 `Api/Violation.cs` 並重新執行 build，這兩條診斷應消失。IDE HelpLink 連到各規則的適用條件與修正。既有 consumer 腳本也會執行這個失敗與修正流程。

`Api/archprecept.project.xml` 明確選 core、web-api、framework、ddd，VO 規則在本 sample 提升為 error。命名慣例有開啟，因此 UseCase 等角色的證據可能是低信心；真正 Product／VO／Repository 契約由完整身分辨識。無法從零診斷推論整個應用架構已合格。

此範例與測試僅隨原始碼提供，採用 [Apache-2.0 授權](../../LICENSE)。
