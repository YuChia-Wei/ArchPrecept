# Products 套件範例

建立一筆產品後，可以從回應的 `Location` 讀回同一筆資料。如果價格是負數，請求會在儲存前被拒絕。可以沿著以下流程，看看每個動作由誰負責。

1. [ProductsController](Api/ProductsController.cs) 把 HTTP 請求轉成 `CreateProductInput`，交給建立產品的使用案例。
2. [CreateProductUseCase](Api/ProductUseCases.cs) 建立 [Product](Api/Product.cs)。產品會去掉名稱前後的空白，拒絕空白名稱。`ProductPrice` 是值物件，接受零，拒絕負數。
3. 資料通過檢查後，使用案例才呼叫 [IProductRepository.SaveAsync](Api/ProductRepository.cs)。查詢時，`GetProductUseCase` 使用同一個儲存庫依識別碼讀取產品。

[啟動程式](Api/Program.cs)讓同一程序內的請求共用 `InMemoryProductRepository`。重新啟動服務後資料就會消失。範例沒有資料庫、跨請求交易、跨程序同步或訊息交付機制。

[API 專案](Api/Products.Api.csproj)直接參考 `ArchPrecept.Contracts.Application` 和 `ArchPrecept.Analyzers.Core`。前者會一併帶入 `ArchPrecept.Contracts.Domain`。[測試專案](Tests/Products.Tests.csproj)則直接參考 API 專案。套件版號和目標框架的預設值見 [Directory.Build.props](Directory.Build.props)。

## 還原與執行

準備 PowerShell 7 及 .NET SDK 8 或 10，將整個 `samples/Products` 複製到原始碼庫外的練習目錄。進入複本的根目錄，依[還原來源與認證](../../docs/dotnet/getting-started.md#選擇還原來源)建立 `NuGet.Config`。可以從 NuGet.org 匿名還原 `0.3.1`，也能使用同一次封裝的本機套件。xUnit 等外部相依仍需能從設定的來源取得。

先用 `dotnet --version` 確認目前的 SDK。下例使用 SDK 8 和 `net8.0`。使用 SDK 10 時，請把 `$tfm` 改成 `net10.0`。還原、測試、啟動和後面的診斷練習都要沿用同一組設定。

```powershell
$version = '0.3.1'
$tfm = 'net8.0'
dotnet restore Tests/Products.Tests.csproj "-p:ArchPreceptVersion=$version" "-p:SampleTargetFramework=$tfm" --configfile NuGet.Config
dotnet test Tests/Products.Tests.csproj "-p:ArchPreceptVersion=$version" "-p:SampleTargetFramework=$tfm" --no-restore
dotnet run --project Api/Products.Api.csproj "--property:ArchPreceptVersion=$version" "--property:SampleTargetFramework=$tfm" --no-restore -- --urls http://127.0.0.1:5080
```

[自動化測試](Tests/ProductFlowTests.cs)會在本機隨機連接埠啟動 Kestrel，也會驗證建立失敗時不呼叫儲存庫。上面的最後一行則會另外啟動服務，留給接下來的手動練習。

等服務開始接聽後，另開 PowerShell 7 終端，依序建立、讀取產品，再送出負價格和不存在的識別碼。

```powershell
$base = 'http://127.0.0.1:5080/products'
$created = Invoke-WebRequest -Method Post $base -ContentType application/json -Body '{"name":"  Notebook  ","price":12.5}'
$created.StatusCode
$created.Headers.Location
$created.Content | ConvertFrom-Json
$read = Invoke-WebRequest -Uri ([string]$created.Headers.Location)
$read.StatusCode
$read.Content | ConvertFrom-Json
(Invoke-WebRequest -Method Post $base -ContentType application/json -Body '{"name":"Notebook","price":-1}' -SkipHttpErrorCheck).StatusCode
(Invoke-WebRequest "$base/$([guid]::Empty)" -SkipHttpErrorCheck).StatusCode
```

建立成功時會收到 `201` 和 `Location`。跟著該網址讀取應得到 `200`，兩份回應的識別碼相同，名稱都是 `Notebook`。負價格會得到 `400`，查詢不存在的識別碼則是 `404`。若改了連接埠，記得一併修改 `$base`。

## 看見診斷並恢復

回到第一個終端，用 Ctrl+C 停止服務。先確認練習複本沒有 `Api/Violation.cs`。把[刻意違規的範例](violations/BadPrice.cs.txt)複製進 API 專案，讓編譯器也檢查這個檔案。

```powershell
Copy-Item -LiteralPath violations/BadPrice.cs.txt -Destination Api/Violation.cs
dotnet build Api/Products.Api.csproj "-p:ArchPreceptVersion=$version" "-p:SampleTargetFramework=$tfm" --no-restore
```

這次建置預期失敗。`BadPrice.Amount` 的 `set` 讓值物件在建立後仍可被改寫，會出現 [APDDD1018](../../docs/diagnostics/APDDD1018.md)。`BadPrice.Product` 即使用了 `init`，仍然保存實體參考，所以還會出現 [APDDD1019](../../docs/diagnostics/APDDD1019.md)。

只移除這次練習新增的 `Api/Violation.cs`，再執行相同的 `dotnet build`，兩項錯誤應該都會消失。若要保留自訂的價格型別，可參考 `ProductPrice`，在建構時檢查金額，只保存價格需要的資料。

[專案設定](Api/archprecept.project.xml)選用 `core`、`web-api`、`framework` 和 `ddd`，並把上述兩條警告提高為錯誤。`Product`、`ProductPrice` 和儲存庫可以由參考契約辨識。僅依命名辨識的使用案例，角色證據的可信程度較低。建置成功不能保證所有型別都已受檢。

若要驗證本機整套套件，請看[範例索引](../README.md)。Products 範例與測試隨原始碼提供，採用 [Apache-2.0 授權](../../LICENSE)。舊版請對照 [0.1.0-preview.2 範例](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.1.0-preview.2/samples/Products/README.md)。
