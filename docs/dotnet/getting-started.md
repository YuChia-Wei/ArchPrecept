# 安裝與使用 ArchPrecept

第一次試用時，只要安裝分析器就能跑完[查詢介面的練習](#首次安裝與診斷驗證)。範例會刻意讓第一次建置失敗，讓你確認編譯器真的有載入分析器，也有檢查到指定的程式碼。

本指南使用 **0.3.1**。七個套件共用版號，可以依需要個別安裝。請先從[版本說明](../releases/0.3.1.md#取得套件)確認來源是否已提供這個版本。NuGet.org 支援匿名還原，GitHub Packages 需要套件讀取權限。本機試裝請使用同一次封裝的套件。若從 0.2.0 或更早的版本升級，請先確認 [0.3.0 的官方契約預設檢查、角色設定與報告格式變更](../releases/0.3.0.md)。[0.1.0-preview.2 發布與驗收紀錄](../releases/0.1.0-preview.2.md#取得套件)

## 選擇還原來源

在練習目錄建立 `NuGet.Config`。選用 NuGet.org 時可匿名還原，以下設定清除從其他層繼承的來源。

```xml
<configuration>
  <packageSources>
    <clear />
    <add key="nuget.org" value="https://api.nuget.org/v3/index.json" />
  </packageSources>
</configuration>
```

本機試裝時，將同一次建置的七個 `.nupkg` 放在一個目錄，改用下列設定。把 `./packages` 改為實際成品目錄，或使用其絕對路徑。NuGet.org 仍提供 xUnit、Configuration 等外部相依。

```xml
<configuration>
  <packageSources>
    <clear />
    <add key="ArchPrecept" value="./packages" />
    <add key="nuget.org" value="https://api.nuget.org/v3/index.json" />
  </packageSources>
  <packageSourceMapping>
    <clear />
    <packageSource key="ArchPrecept">
      <package pattern="ArchPrecept.*" />
    </packageSource>
    <packageSource key="nuget.org">
      <package pattern="*" />
    </packageSource>
  </packageSourceMapping>
</configuration>
```

選用 GitHub Packages 時，將上例 `ArchPrecept` 來源改為 `https://nuget.pkg.github.com/YuChia-Wei/index.json`。本機需以有套件讀取權的 GitHub 帳號和具 `read:packages` 的 personal access token (classic) 驗證。GitHub Actions 可使用具 `packages: read` 且已獲套件存取權的 `GITHUB_TOKEN`。依選用工具注入憑證，例如讓 NuGet 從受保護的環境變數 `NuGetPackageSourceCredentials_ArchPrecept` 讀取 `Username=帳號;Password=權杖`。來源名稱須與變數後綴一致，權杖保留在環境或 secret store。[GitHub NuGet registry 認證](https://docs.github.com/en/packages/working-with-a-github-packages-registry/working-with-the-nuget-registry) · [NuGet 來源憑證](https://learn.microsoft.com/en-us/nuget/consume-packages/consuming-packages-authenticated-feeds)

## 首次安裝與診斷驗證

準備 .NET SDK 8 或 10，在上一步的練習目錄建立以下兩個檔案。此例只安裝 Analyzer，用查詢介面上的寫入方法確認編譯器已載入規則。

`QuickStart.csproj` 使用精確版號。使用 SDK 10 時，可將目標框架改為 `net10.0`。

```xml
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFramework>net8.0</TargetFramework>
    <WarningsAsErrors>$(WarningsAsErrors);CS8032;CS9057;AD0001</WarningsAsErrors>
  </PropertyGroup>
  <ItemGroup>
    <PackageReference Include="ArchPrecept.Analyzers.Core" Version="[0.3.1]" PrivateAssets="all" />
  </ItemGroup>
</Project>
```

`Orders.cs` 定義查詢訂單名稱的介面，並故意在同一個介面加入刪除操作。

```csharp
public interface IQueryRepository { }

public interface IOrderQueries : IQueryRepository
{
    string FindName(string id);
    void Delete(string id);
}
```

```sh
dotnet restore QuickStart.csproj --configfile NuGet.Config --packages ./.packages --no-cache
dotnet build QuickStart.csproj --no-restore
```

還原成功後，第一次建置預期在 `Delete` 出現 **error APDDD1001**。預設的 `legacy` Profile 透過 `IQueryRepository` 辨識查詢角色。從查詢介面移除 `Delete`，保留 `FindName`，再次執行同一條 build 應成功。實際專案可將刪除命令交給負責寫入的 port。[APDDD1001 規則與修正](../diagnostics/APDDD1001.md)

## 1. 選擇套件

依下表選擇需要的套件，同一個採用端使用相同的 ArchPrecept 版號。五個 Contracts 套件提供 `net8.0` DLL，套件採用驗證涵蓋 SDK 8／`net8.0` 與 SDK 10／`net10.0`。Analyzer 以 `netstandard2.0` 編譯，由 Roslyn 載入。本版使用 Roslyn 4.8 API，請以相容的 SDK 編譯器執行。範本安裝至 SDK。

| 套件 | 用途與必要相依 |
|---|---|
| ArchPrecept.Templates | 安裝至 .NET SDK 的 [starter、儲存庫設定與 item 範本](templates.md)以及[組件邊界測試](architecture-testing.md) |
| ArchPrecept.Analyzers.Core | 編譯期檢查；無 Contracts runtime 相依 |
| ArchPrecept.Contracts.Domain | 定義領域實體、聚合根、值物件與領域事件的契約。 |
| ArchPrecept.Contracts.Application | 定義儲存庫、操作結果、分頁結果及同一程序內的領域事件分派介面。依賴 ArchPrecept.Contracts.Domain。 |
| ArchPrecept.Contracts.Domain.EventSourcing | 讓聚合根重播歷史事件、記錄待提交事件並確認提交。依賴 ArchPrecept.Contracts.Domain，事件儲存由應用程式自行整合。 |
| ArchPrecept.Contracts.Messaging | 定義跨系統交換的整合事件與請求訊息，可單獨使用。 |
| ArchPrecept.Contracts.Application.Messaging | 提供整合事件發布介面、訊息識別碼與選用的分割鍵。依賴 ArchPrecept.Contracts.Messaging，實際傳輸由轉接器負責。 |

自有模型可以單獨使用 Analyzer。需要參考契約時再加入對應套件；單獨採用 Contracts 的最小用法與相依見[各套件使用範例](package-usage.md)。

### 驗證官方契約的預設檢查

在上面的 `QuickStart.csproj` 同一個 `ItemGroup` 內加入下列參考，將 `Orders.cs` 全文換成下方程式。先保持專案沒有 ArchPrecept XML 設定。

```xml
<PackageReference Include="ArchPrecept.Contracts.Domain" Version="[0.3.1]" />
```

```csharp
using System;
using ArchPrecept.Contracts.Domain;

public sealed class Parcel : IDomainEntity<int>
{
    public int Id => 1;
    public Parcel(TimeProvider clock) { }
}

public sealed class Plain { public Plain(TimeProvider clock) { } }
```

再次執行上面的還原命令。每次改動後執行 `dotnet build QuickStart.csproj --no-restore -t:Rebuild -p:ErrorLog=checks.sarif`，分別核對建置結果及診斷位置。

1. 保留上例。只有 `Parcel` 的建構式參數應出現 **error APDDD1030**，建置失敗。`Plain` 可以接收時鐘。
2. 只把 `Parcel(TimeProvider clock)` 改為 `Parcel(DateTimeOffset at)`。由外部提供時間值，建置應成功。
3. 還原第一步的程式，若要驗證例外，在專案的 `ItemGroup` 加入 `<AdditionalFiles Include="archprecept.project.xml" />`，並在同目錄建立下列檔案。建置應成功。移除該 `Rule` 再重建，應重新出現 APDDD1030。

```xml
<ArchPrecept version="1">
  <Rule id="APDDD1030" enabled="false" />
</ArchPrecept>
```

若第一步沒有命中，請先確認還原版本、Analyzer 載入、契約身分與 suppression。正反例驗證這個專案能辨識指定違規，其他規則與專案須分別判斷。[官方契約對照表](../product/analyzer-policy.md#目前預設與選用) · [評估範圍與執行證據](scope-report.md)

想再驗證業務邊界時，請從空白目錄開始[優惠到期練習](aicf-stryker.md)。你可以先用 AICF 設計時間邊界，再用 Stryker.NET 確認測試能否抓到到期當下算錯的問題。

## 2. 明確選規則與角色

除了官方契約的預設檢查，未指定 Profile 時會採用 `legacy`，啟用 APDDD1001–APDDD1017 與命名慣例。要驗證自有契約，沿用前述 Analyzer-only 練習，把 `Orders.cs` 換成下例，移除命名慣例可識別的 marker。

```csharp
namespace Shop;

public interface IReadPort { }

public interface IOrderQueries : IReadPort
{
    string FindName(string id);
    void Delete(string id);
}
```

建立 `archprecept.project.xml`，以完整 CLR 型別名稱與專案的 assembly name 映射自有介面。

```xml
<ArchPrecept version="1" profiles="core" namingConventions="false">
  <Role name="query-repository" metadataName="Shop.IReadPort" assembly="QuickStart" />
  <Expected type="Shop.IOrderQueries" role="query-repository" />
</ArchPrecept>
```

在 `QuickStart.csproj` 的 `<Project>` 內加入以下項目，將設定檔傳給 Analyzer。

```xml
<ItemGroup>
  <AdditionalFiles Include="archprecept.project.xml" />
</ItemGroup>
```

再次建置會得到 **error APDDD1001**。移除 `Delete` 後，建置應成功。此例的型別與組件名稱對應前述檔案。移入其他專案時請替換實際名稱，泛型 metadata name 須含 arity，例如 ``Shop.IReadPort`1``。找不到明確 mapping 會回報 APDDD0001。Profile 可選 `core`、`web-api`、`messaging`、`event-sourcing`、`framework`、`ddd`、`adapters`、`delivery` 的聯集。[設定契約、Profile、角色、合併與例外](../product/analyzer-policy.md)

`framework` 是規則慣例 Profile。VO 採嚴格不可變政策，private setter 亦受檢查。APDDD1018 與 APDDD1019 對官方 VO 契約預設生效，嚴重性為 Warning。自有 VO 契約可配合 `ddd` 或個別 `enabled="true"` 啟用。

## 多專案方案的集中掛載

每個要檢查的 C# 專案都需要在自己的編譯載入 Analyzer。`ArchPrecept.Analyzers.Core` 採 `PrivateAssets="all"`，Domain 或 Application 專案上的套件參考不會透過 ProjectReference 傳給外層。`ArchPrecept.Contracts.*` 提供選配契約，Analyzer 的掛載由編譯端獨立設定。將 `Directory.Build.props` 放在所有目標專案的共同上層目錄，例如 repository 根目錄或 `src/`，即可讓每個符合條件的專案評估同一套件參考與 AdditionalFiles。

### 建立四層練習方案

先在全新練習目錄配置 [NuGet.Config](#選擇還原來源)，並依目前 SDK [安裝同版範本](templates.md#安裝範本)。下例使用 PowerShell 7。產生器會把 `0.3.1` 精確版號、載入錯誤閘門與兩層 AdditionalFiles 接線放入共用 props。若目錄已有組建或 XML 設定，先按[合併步驟](templates.md#合併現有組建與設定)處理。

```powershell
dotnet new ap-repo-config --profiles core,web-api,adapters,delivery --naming-conventions false --dry-run
dotnet new ap-repo-config --profiles core,web-api,adapters,delivery --naming-conventions false
dotnet new sln -n Adoption
$solution = (Get-ChildItem -File -Filter 'Adoption.sln*').FullName
$tfm = 'net8.0' # 用 SDK 10 驗證時可改為 net10.0
$projects = @('Domain', 'Application', 'Infrastructure', 'Delivery')
foreach ($project in $projects) {
    New-Item -ItemType Directory -Path $project | Out-Null
    $references = switch ($project) {
        Application { '<ProjectReference Include="../Domain/Domain.csproj" />' }
        Infrastructure { '<ProjectReference Include="../Application/Application.csproj" />' }
        Delivery { '<ProjectReference Include="../Application/Application.csproj" /><FrameworkReference Include="Microsoft.AspNetCore.App" />' }
    }
    "<Project Sdk='Microsoft.NET.Sdk'><PropertyGroup><TargetFramework>$tfm</TargetFramework><ImplicitUsings>enable</ImplicitUsings></PropertyGroup><ItemGroup>$references</ItemGroup></Project>" |
        Set-Content "$project/$project.csproj"
    dotnet sln $solution add "$project/$project.csproj"
}
```

根目錄的 `archprecept.repository.xml` 選用上面指定的 Profile 並關閉名稱推測。每個專案的 `archprecept.project.xml` 可只宣告分層，或同時放入該專案能解析的角色 mapping。下例以自有介面及型別觸發外圍規則，四個專案都只安裝 Analyzer。

```powershell
'<ArchPrecept version="1" layer="domain" />' | Set-Content Domain/archprecept.project.xml
'<ArchPrecept version="1" layer="application" />' | Set-Content Application/archprecept.project.xml
'namespace Shop; public interface IOutbox { } public interface IPricing { }' | Set-Content Application/Ports.cs
@'
<ArchPrecept version="1" layer="infrastructure">
  <Role name="outbox-port" metadataName="Shop.IOutbox" assembly="Application" />
  <Role name="db-context" metadataName="Shop.StorageContext" assembly="Infrastructure" />
</ArchPrecept>
'@ | Set-Content Infrastructure/archprecept.project.xml
@'
<ArchPrecept version="1" layer="delivery">
  <Role name="domain-service" metadataName="Shop.IPricing" assembly="Application" />
</ArchPrecept>
'@ | Set-Content Delivery/archprecept.project.xml
```

### 觀察違規與組件範圍

下列命令會在全新練習目錄寫入兩份設定檔，再加入兩個故意的外圍違規。APDDD1020 與 APDDD1024 會提升為 Error，組件範圍 APDDD0002 會提升為 Warning。已有設定檔的方案請先依套件指南合併需要的鍵。[在既有方案調整診斷嚴重性](package-usage.md#在既有方案調整診斷嚴重性) · [在 CI 核對各專案的組件摘要](package-usage.md#在-ci-核對各專案的組件摘要)

```powershell
@('is_global = true', 'dotnet_diagnostic.APDDD0002.severity = warning') | Set-Content .globalconfig
@'
root = true
[*.cs]
dotnet_diagnostic.APDDD1020.severity = error
dotnet_diagnostic.APDDD1024.severity = error
'@ | Set-Content .editorconfig
$adapter = 'namespace Shop; public sealed class StorageContext { } public sealed class Store : IOutbox { public StorageContext Context => new(); }'
$worker = @'
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Hosting;
namespace Shop;
[ApiController] public sealed class PricesController : ControllerBase { }
public sealed class PriceWorker : BackgroundService {
    public PriceWorker(IPricing pricing) { }
    protected override Task ExecuteAsync(CancellationToken ct) => Task.CompletedTask;
}
'@
$adapter | Set-Content Infrastructure/Store.cs
$worker | Set-Content Delivery/Worker.cs
dotnet restore $solution --configfile NuGet.Config
dotnet build $solution --no-restore -p:ErrorLog=scope.sarif
```

第一次建置預期因 Infrastructure 將 storage context 暴露在 Outbox adapter 的公開成員，以及 Delivery worker 依賴 Domain Service 而失敗。讓 context 保持私有並移除 worker 的 Domain Service 相依，再重新建置。實際應用的 worker 可依其行為注入 Application UseCase。[APDDD1020](../diagnostics/APDDD1020.md) · [APDDD1024](../diagnostics/APDDD1024.md)

```powershell
$adapter.Replace('public StorageContext Context', 'private StorageContext Context') | Set-Content Infrastructure/Store.cs
$worker.Replace('    public PriceWorker(IPricing pricing) { }', '') | Set-Content Delivery/Worker.cs
```

### 讓 CI 指出漏掛 Analyzer 的專案

將下面的 PowerShell 7 腳本存成方案根目錄的 `Test-AnalyzerScope.ps1`，在該目錄執行。由採用端在表內逐一列出專案路徑及其組件名稱。刻意排除的專案可填 `$null` 並註明理由。這份清單獨立於 Analyzer 的掛載條件，因此某個專案退出掛載時，CI 仍會尋找它。

```powershell
param([Parameter(Mandatory)][string]$Solution)

$assemblies = [ordered]@{
    'Domain/Domain.csproj'                 = 'Domain'
    'Application/Application.csproj'       = 'Application'
    'Infrastructure/Infrastructure.csproj' = 'Infrastructure'
    'Delivery/Delivery.csproj'             = 'Delivery'
    # 方案若有測試宿主，可明列排除，因為本次只檢查產品組件：
    # 'tests/Shop.Tests/Shop.Tests.csproj' = $null
}

# 此練習每個專案編譯一個 TFM。相同的檔名會分別寫在各專案目錄內。
$reportName = "scope-$([guid]::NewGuid().ToString('N')).sarif"
dotnet build $Solution --no-restore -t:Rebuild "-p:ErrorLog=$reportName"
$buildExit = $LASTEXITCODE
$failures = @()
foreach ($project in $assemblies.Keys) {
    $assembly = $assemblies[$project]
    if ($null -eq $assembly) {
        Write-Output "$project — 刻意排除"
        continue
    }
    $report = Join-Path (Split-Path "./$project" -Parent) $reportName
    if (-not (Test-Path -LiteralPath $report -PathType Leaf)) {
        $failures += "$project — 缺少本次編譯的 SARIF ($report)"
        continue
    }
    try {
        $sarif = Get-Content -LiteralPath $report -Raw -ErrorAction Stop | ConvertFrom-Json -ErrorAction Stop
    } catch {
        $failures += "$project — 無法讀取 SARIF ($report)：$_"
        continue
    }
    $summaries = @(foreach ($run in $sarif.runs) {
        foreach ($result in $run.results) {
            $scope = $result.properties.customProperties
            if ($result.ruleId -eq 'APDDD0002' -and $scope.scopeKind -eq 'assembly' -and $scope.assembly -ceq $assembly) {
                $scope
            }
        }
    })
    if ($summaries.Count -eq 0) {
        $failures += "$project — 缺少 $assembly 的 APDDD0002 組件摘要"
        continue
    }
    foreach ($summary in $summaries) {
        if ($summary.status -in 'configured', 'no-recognized-roles') {
            Write-Output "$project — $assembly $($summary.status)"
        } else {
            $failures += "$project — $assembly 狀態 '$($summary.status)' $($summary.reason)"
        }
    }
}
$failures | ForEach-Object { Write-Output $_ }
Write-Output "建置退出碼 $buildExit；組件納管檢查失敗 $($failures.Count) 項"
if ($buildExit -ne 0 -or $failures.Count -gt 0) { exit 1 }
```

```powershell
pwsh -NoProfile -File ./Test-AnalyzerScope.ps1 -Solution $solution
```

修正違規後預期建置成功、四個組件均通過納管檢查。Domain 與 Application 可以回報 `no-recognized-roles`，Infrastructure 與 Delivery 的角色命中會回報 `configured`。每次完整重建都使用新的 SARIF 檔名，先前成功的輸出可以留在原地。組件狀態為 `not-evaluated` 時，檢查 APDDD0001。缺少摘要時，檢查套件參考、AdditionalFiles、全域 severity 及本次實際編譯的專案。[APDDD0002 狀態與 SARIF 欄位](../diagnostics/APDDD0002.md)

在練習複本的 `Infrastructure/Infrastructure.csproj` 內加入以下項目，模擬產品專案退出掛載。保留上一輪的 SARIF，重新執行 `dotnet restore $solution --configfile NuGet.Config`，再跑同一個腳本。預期建置退出碼為 0，納管檢查指出 `Infrastructure/Infrastructure.csproj` 缺少組件摘要，腳本退出碼為 1。移除此項目、重新 restore 並執行腳本即可恢復。

```xml
<ItemGroup>
  <PackageReference Remove="ArchPrecept.Analyzers.Core" />
</ItemGroup>
```

組件摘要能證明本次編譯載入了設定、辨識了哪些角色。APDDD1020、APDDD1024 等規則違規由各自的診斷及 severity 判讀，設為 Error 時會讓腳本回傳失敗，即使組件納管檢查全數通過。組件引用方向可另用[組件相依測試](architecture-testing.md)驗證。

## 3. 執行、讀懂並修正

```powershell
dotnet restore
dotnet build --no-restore -p:ErrorLog=diagnostics.sarif
dotnet test --no-restore
```

Error 會使 build 非零退出；Warning 預設不阻擋，除非採用端設定 warnings-as-errors。在 `.editorconfig` 可提高個別規則：

```ini
[*.cs]
dotnet_diagnostic.APDDD1018.severity = error
```

標準 severity 最後套用，但不會啟用被 Profile 排除的規則。IDE HelpLink 或 [Diagnostic 索引](../diagnostics/README.md) 說明修正方向。SARIF 可讀到規則 ID、角色證據、信心及狀態。命令列建置可能省略 APDDD0002 的 Info，需要保留組件及型別範圍時，請用全域 severity 將它提升為 Warning。`applicable` 僅表示宣告符合適用條件。[APDDD0002 的 `.globalconfig` 範例與狀態說明](../diagnostics/APDDD0002.md#設定與-suppression)

採用端 CI 應將 CS8032／CS9057／AD0001 當作 Analyzer 載入／執行失敗，例如 csproj 設定 `<WarningsAsErrors>$(WarningsAsErrors);CS8032;CS9057;AD0001</WarningsAsErrors>`。NuGet 安裝本身不會替整個 repository 建立 CI gate，仍需 CI 實際執行受檢查的 project。

## 4. 從小範例開始

Repository 中的 `samples/Products/README.md` 說明如何執行 Products Web API、無外部服務的 adapter、HTTP／UseCase 測試及故意違規。從 `.nupkg` 開始時，可用 `.nuspec` 的 repository commit 取得完整方案。Event Sourcing 與 Messaging 練習的可複製原始碼位於解壓後的 `samples/`。[Event Sourcing 範例](../product/event-sourcing-contract.md#執行-basket-範例) · [Messaging 範例](../product/messaging-contract.md#執行訊息與發布範例)

## 5. 理解規則與版本範圍

[規則設計依據](../product/rule-design-rationale.md) 說明每條規則保護的責任、採用限制及成本；[方法論來源](../product/methodology-references.md) 區分作者原則與產品具體政策。先確認規則適用的角色與 Profile，再依 Diagnostic 的 predicate／限制判讀結果。自有契約 mapping 讓 Analyzer 辨識角色，不會自動免除該角色已選的契約限制。

例如 Aggregate Repository 的 criteria 查詢應由 query port 找候選 ID，再由命令端載入 Aggregate 並驗證目前狀態；純 Mapper 不負責查詢資料；UseCase 的 Input 不直接承載 HTTP 或 broker 型別。這些都是具體採用政策，其方法論支持與適用條件在各規則說明中列出。

升級請核對採用的套件版號、Diagnostic ID 與 CI 設定。[升級影響](../releases/0.3.1.md#升級影響) · [穩定線相容政策](../releases/version-policy.md#穩定版相容與維護)

Contracts 套件在 `lib/net8.0/<Assembly>.xml` 提供 API 文件；Analyzer 的對應 DLL/XML 在 `analyzers/dotnet/cs/`，不作為 runtime reference。每包的 `docs/` 直接封裝同一份原創說明，`rules/catalog.xml` 保持唯一機器來源。編譯器／IDE 從 DLL 旁 XML 讀 tooltip，AI 或人工可直接讀 XML 的 member ID、summary／param／returns／value／remarks。此版的 HelpLink／SARIF 指向組件 informational version 的來源 SHA；無 Git source revision 的開發 build 不符合文件交付驗收。

規則文件中的程式碼與測試相對路徑指向 repository 的同一來源修訂，未把產品原始碼當作 runtime 套件內容。離線閱讀先用隨包 rationale、Diagnostic 手冊與使用指南；追查實作時使用 `.nuspec` repository commit 或 Diagnostic 固定 SHA 連結。

### 安裝後的常見判讀

| 現象 | 檢查方式 |
|---|---|
| NU1101／NU1102 找不到套件或精確版號 | 執行 `dotnet nuget list source --configfile NuGet.Config`，確認來源、版本及 source mapping。切換來源驗證時使用空的 `--packages` 目錄與 `--no-cache`，確保實際查詢指定來源。 |
| 私有來源回傳 401／403 | 核對 GitHub 帳號與持有者權限、token scope、有效期及套件存取權，再以正確的來源名稱注入憑證。 |
| NU1202 或找不到 targeting pack | 將 Contracts consumer 的 TFM 設為受支援的 `net8.0` 或 `net10.0`，以 `dotnet --version` 確認選到相應 SDK。 |
| CS8032／CS9057／AD0001 | 確認載入的 Analyzer 版號與實際 SDK／IDE 編譯器，先處理載入或執行錯誤，再解讀規則結果。 |
| XML 放在專案中卻未生效 | 確認已加入 AdditionalFiles；沒有 APDDD0001 不代表未傳入的檔案已被讀取 |
| 提高 severity 仍沒有規則執行 | 確認受檢型別採用對應官方契約，或已用 Profile／Rule 啟用該規則；severity 不啟用被排除的規則 |
| 自有型別沒有診斷 | 核對完整 metadata name、泛型 arity、assembly 與 Expected；不要將未辨識視為合規 |
| 結果與設計意圖不同 | 先讀 roleEvidence、predicate 與已知限制，確認誤判或不支援範圍；最小 suppression 只暫停檢查，不證明另一政策已被驗證 |
| API tooltip 或套件文件不足 | 以本版 docs 確認責任與限制；完整可讀的 XML summary 及實際隨包文件是正式版發布前要求，不以成功安裝替代文件驗收 |
