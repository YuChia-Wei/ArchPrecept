# 安裝與使用 ArchPrecept

要確認分析器有沒有執行規則，可以先試著在查詢訂單的介面加一個 `Delete` 方法。這個介面符合 C# 語法，卻同時提供讀取和刪除操作。[第一次建置](#首次安裝與診斷驗證)會刻意留下這個錯誤，讓你比對修正前後的結果。

本指南使用 .NET 套件 **0.3.1**，採用端支援 .NET SDK 8 和 10。第一次試用只需 `ArchPrecept.Analyzers.Core`。需要共用實體、儲存庫或訊息介面時，再[選擇對應的套件](#1-選擇套件)。

[0.3.1 的七個套件](../releases/0.3.1.md#取得套件)都已發布到 NuGet.org 和 GitHub Packages。從 0.2.0 或更早的版本升級時，請先確認 [0.3.0 的官方契約預設檢查、角色設定與報告格式變更](../releases/0.3.0.md)。舊的預覽版另見 [0.1.0-preview.2 發布紀錄](../releases/0.1.0-preview.2.md#取得套件)。

## 選擇還原來源

請在 ArchPrecept 原始碼庫外開一個空目錄，以免沿用開發專案的 `global.json` 或共用建置設定。執行 `dotnet --version` 核對目前使用的 SDK。選一個來源，在練習目錄建立 `NuGet.Config`。

**從 NuGet.org 安裝**可以匿名還原。下面的 `clear` 會清除繼承的套件來源和來源對應。

```xml
<configuration>
  <packageSources>
    <clear />
    <add key="nuget.org" value="https://api.nuget.org/v3/index.json" />
  </packageSources>
  <packageSourceMapping>
    <clear />
    <packageSource key="nuget.org">
      <package pattern="*" />
    </packageSource>
  </packageSourceMapping>
</configuration>
```

**使用本機成品**時，請將同一次建置的七個 `.nupkg` 放進同一個目錄，改用下列設定。把 `./packages` 換成實際位置。`ArchPrecept.*` 會從指定目錄還原，xUnit 和 `Microsoft.Extensions.Configuration` 等外部相依則由 NuGet.org 提供。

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

**從 GitHub Packages 安裝**時，將上例 `ArchPrecept` 的來源改為 `https://nuget.pkg.github.com/YuChia-Wei/index.json`。本機需使用有套件讀取權的 GitHub 帳號和具 `read:packages` 權限的傳統個人存取權杖（personal access token，classic）。GitHub Actions 可使用具有 `packages: read` 且已取得套件存取權的 `GITHUB_TOKEN`。

例如，讓 NuGet 從受保護的環境變數 `NuGetPackageSourceCredentials_ArchPrecept` 讀取 `Username=帳號;Password=權杖`。變數後綴要和來源名稱一致。請將權杖保存在環境或機密管理服務中。[GitHub 套件認證](https://docs.github.com/en/packages/working-with-a-github-packages-registry/working-with-the-nuget-registry) · [NuGet 來源憑證](https://learn.microsoft.com/en-us/nuget/consume-packages/consuming-packages-authenticated-feeds)

## 首次安裝與診斷驗證

在剛才的練習目錄建立以下兩個檔案。先只安裝分析器，不用另外安裝參考契約或範本。

`QuickStart.csproj` 用方括號指定精確版號。`PrivateAssets="all"` 讓參考這個專案的其他專案不會一併取得分析器。使用 SDK 10 時，可以把目標框架改成 `net10.0`。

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

預設規則組 `legacy` 會啟用 [APDDD1001](../diagnostics/APDDD1001.md)。分析器依 `IQueryRepository` 的名稱辨識出查詢角色，第一次建置會在 `Delete` 上回報 **error APDDD1001**。移除 `Delete`，保留 `FindName`，再執行 `dotnet build QuickStart.csproj --no-restore`，建置應該會成功。實際專案仍需要刪除功能時，可把操作交給負責寫入的介面。

## 1. 選擇套件

七個套件可個別安裝，同一個專案請使用相同版號。五個參考契約套件提供 `net8.0` 組件，安裝驗收涵蓋 .NET SDK 8 搭配 `net8.0` 和 .NET SDK 10 搭配 `net10.0`。分析器以 `netstandard2.0` 為目標，使用 Roslyn 4.8 的 API，由 SDK 或開發環境內的編譯器載入。[支援範圍](../releases/version-policy.md#平台與支援範圍)

| 套件 | 用途與必要相依 |
|---|---|
| ArchPrecept.Templates | 安裝至 .NET SDK，提供[起始專案、共用設定和項目範本](templates.md)，也能建立[組件邊界測試](architecture-testing.md)。 |
| ArchPrecept.Analyzers.Core | 在編譯時檢查架構規則，不會將參考契約加入應用程式的執行階段相依。 |
| ArchPrecept.Contracts.Domain | 定義領域實體、聚合根、值物件與領域事件的契約。 |
| ArchPrecept.Contracts.Application | 定義儲存庫、操作結果、分頁結果及同一程序內的領域事件分派介面。依賴 ArchPrecept.Contracts.Domain。 |
| ArchPrecept.Contracts.Domain.EventSourcing | 讓聚合根重播歷史事件、記錄待提交事件並確認提交。依賴 ArchPrecept.Contracts.Domain，事件儲存由應用程式自行整合。 |
| ArchPrecept.Contracts.Messaging | 定義跨系統交換的整合事件與請求訊息，可單獨使用。 |
| ArchPrecept.Contracts.Application.Messaging | 提供整合事件發布介面、訊息識別碼與選用的分割鍵。依賴 ArchPrecept.Contracts.Messaging，實際傳輸由轉接器負責。 |

只想使用契約時也可以略過分析器。安裝契約本身不會執行架構檢查。[各套件使用範例](package-usage.md)列出最小用法和相依關係。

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

1. 保留上例。只有 `Parcel` 的建構子參數應出現 **error APDDD1030**，建置失敗。`Plain` 可以接收時鐘。
2. 只把 `Parcel(TimeProvider clock)` 改為 `Parcel(DateTimeOffset at)`。由外部提供時間值，建置應成功。
3. 還原第一步的程式，若要驗證例外，在專案的 `ItemGroup` 加入 `<AdditionalFiles Include="archprecept.project.xml" />`，並在同目錄建立下列檔案。建置應成功。移除該 `Rule` 再重建，應重新出現 APDDD1030。

```xml
<ArchPrecept version="1">
  <Rule id="APDDD1030" enabled="false" />
</ArchPrecept>
```

如果第一步沒有失敗，先確認套件版號和分析器是否成功載入，再查 `Parcel` 實作的介面來自哪個組件，以及這條規則有沒有遭到停用或抑制。這個練習只能確認 `Parcel` 的建構子有受檢。[官方契約對照表](../product/analyzer-policy.md#目前預設與選用) · [評估範圍與執行證據](scope-report.md)

時間改由外部傳入之後，到期當下還能不能使用優惠，要靠業務測試確認。可以另開一個目錄進行[優惠到期練習](aicf-stryker.md)，用 AI Collaboration Framework 協助設計案例，再用 Stryker.NET 檢查測試能否抓出邊界錯誤。

## 2. 明確選規則與角色

已有自己的查詢介面，名稱也和 `IQueryRepository` 不同時，可以讓分析器依完整型別名稱與組件辨識角色。請回到[第一次練習](#首次安裝與診斷驗證)只參考分析器的 `QuickStart.csproj`。若沿用了上一節的目錄，先移除額外的 Domain 套件參考和舊的 `AdditionalFiles`，再把 `Orders.cs` 換成下例。

```csharp
namespace Shop;

public interface IReadPort { }

public interface IOrderQueries : IReadPort
{
    string FindName(string id);
    void Delete(string id);
}
```

將以下內容存成 `archprecept.project.xml`。`Role` 將 `QuickStart` 組件中的 `Shop.IReadPort` 指定為查詢儲存庫。`Expected` 讓你能追蹤 `Shop.IOrderQueries` 是否被辨識，單獨使用它不會指定角色。

```xml
<ArchPrecept version="1" profiles="core" namingConventions="false">
  <Role name="query-repository" metadataName="Shop.IReadPort" assembly="QuickStart" />
  <Expected type="Shop.IOrderQueries" role="query-repository" />
</ArchPrecept>
```

在 `QuickStart.csproj` 的 `<Project>` 內加入下列項目，讓編譯器把設定檔傳給分析器。

```xml
<ItemGroup>
  <AdditionalFiles Include="archprecept.project.xml" />
</ItemGroup>
```

重新執行還原與建置命令，`Delete` 應該再次出現 **error APDDD1001**。移除後建置應成功。即使關閉命名慣例，這次也能靠明確的角色設定辨識查詢介面。

移到其他專案時，請換成實際的組件名稱。泛型的中繼資料名稱還要包含型別參數個數。例如，`IReadPort<T>` 在設定中要寫成 ``Shop.IReadPort`1``。無法解析契約時，先處理 [APDDD0001](../diagnostics/APDDD0001.md)。

未指定規則組（Profile）時，分析器採用 `legacy`，啟用 `APDDD1001` 到 `APDDD1017`。命名慣例由 `namingConventions` 另外控制。也可以用逗號合併多個[規則組](../product/analyzer-policy.md)，或逐條啟用。官方契約的預設檢查仍會保留。

例如，自訂值物件需要指定 `value-object` 角色，並選用 `ddd` 或逐條啟用。官方契約則預設檢查 [APDDD1018](../diagnostics/APDDD1018.md) 和 [APDDD1019](../diagnostics/APDDD1019.md)。兩條預設都是警告，即使是 `private set` 也可能觸發第一條。

## 多專案方案的集中掛載

假設 `Application` 已經安裝分析器，參考它的 `Delivery` 也會受檢嗎？前例使用 `PrivateAssets="all"`，分析器不會透過 `ProjectReference` 傳遞。每個要檢查的 C# 專案都需要自己載入分析器。

可以把 `Directory.Build.props` 放在這些專案的共同上層，例如原始碼庫根目錄或 `src/`。符合條件的專案就能共用同一組套件參考和 `AdditionalFiles`。是否使用參考契約由各專案自行決定。

### 建立四層練習方案

下例使用 PowerShell 7。先在全新的目錄設定 [NuGet.Config](#選擇還原來源)，並[安裝 0.3.1 範本](templates.md#安裝範本)。`ap-repo-config` 會指定精確版號，把載入失敗視為建置錯誤，並傳入共用與各專案的設定。目錄已有同名檔案時，請先看[合併步驟](templates.md#合併現有組建與設定)。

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

根目錄的 `archprecept.repository.xml` 會選用指定的規則組，並關閉命名推測。各專案則用 `archprecept.project.xml` 指定分層與該專案能解析的角色。下例的四個專案都只安裝分析器。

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

接著在同一個練習目錄寫入兩份設定，將 `APDDD1020`、`APDDD1024` 提高為錯誤，將 `APDDD0002` 提高為警告，再加入兩處刻意留下的違規。若是既有方案，請先[合併嚴重性設定](package-usage.md#在既有方案調整診斷嚴重性)，再[核對各專案的組件摘要](package-usage.md#在-ci-核對各專案的組件摘要)。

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

這次建置預期會失敗。`Infrastructure` 的 `Store.Context` 讓外部取得儲存用的 `StorageContext`，觸發 [APDDD1020](../diagnostics/APDDD1020.md)。`Delivery` 的 `PriceWorker` 又透過建構子直接依賴領域服務 `IPricing`，觸發 [APDDD1024](../diagnostics/APDDD1024.md)。

把 `Context` 改成私有，移除尚未使用的 `IPricing` 相依。若背景工作確實需要計價，讓它呼叫負責該流程的使用案例。

```powershell
$adapter.Replace('public StorageContext Context', 'private StorageContext Context') | Set-Content Infrastructure/Store.cs
$worker.Replace('    public PriceWorker(IPricing pricing) { }', '') | Set-Content Delivery/Worker.cs
dotnet build $solution --no-restore -t:Rebuild -p:ErrorLog=scope.sarif
```

### 讓 CI 指出漏掛 Analyzer 的專案

在持續整合（CI）環境中，少裝分析器的專案仍可能建置成功。把下面的 PowerShell 7 腳本存成方案根目錄的 `Test-AnalyzerScope.ps1`，逐一列出預期受檢專案及組件名稱。有意排除的專案可以填 `$null` 並註明原因。這份清單獨立於安裝條件，就算其中一個專案漏裝，腳本仍會檢查它。

```powershell
param([Parameter(Mandatory)][string]$Solution)

$assemblies = [ordered]@{
    'Domain/Domain.csproj'                 = 'Domain'
    'Application/Application.csproj'       = 'Application'
    'Infrastructure/Infrastructure.csproj' = 'Infrastructure'
    'Delivery/Delivery.csproj'             = 'Delivery'
    # 如果有測試專案，可明列排除，這個例子只檢查產品組件。
    # 'tests/Shop.Tests/Shop.Tests.csproj' = $null
}

# 每個專案只有一個目標框架。各自的靜態分析結果檔會寫入專案目錄。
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
Write-Output "建置退出碼 $buildExit，組件檢查失敗 $($failures.Count) 項"
if ($buildExit -ne 0 -or $failures.Count -gt 0) { exit 1 }
```

```powershell
pwsh -NoProfile -File ./Test-AnalyzerScope.ps1 -Solution $solution
```

修正違規後預期建置成功、四個組件都有本次編譯的摘要。Domain 與 Application 可以回報 `no-recognized-roles`，Infrastructure 與 Delivery 的角色命中會回報 `configured`。每次完整重建都使用新的 SARIF 檔名，避免誤用之前的報告。此例假設每個專案僅有一個目標框架。多目標專案需要分別保存並檢查每次編譯的報告。組件狀態為 `not-evaluated` 時，先查 `APDDD0001`。缺少摘要時，請核對套件參考、`AdditionalFiles`、全域診斷嚴重性設定和本次實際編譯的專案。[APDDD0002 狀態與 SARIF 欄位](../diagnostics/APDDD0002.md)

在練習複本的 `Infrastructure/Infrastructure.csproj` 內加入以下項目，模擬這個專案漏裝分析器。保留上一輪的 SARIF，重新執行 `dotnet restore $solution --configfile NuGet.Config`，再跑同一個腳本。預期建置退出碼為 0，組件檢查指出 `Infrastructure/Infrastructure.csproj` 缺少組件摘要，腳本退出碼為 1。移除此項目、重新還原並執行腳本即可恢復。

```xml
<ItemGroup>
  <PackageReference Remove="ArchPrecept.Analyzers.Core" />
</ItemGroup>
```

組件摘要可以用來確認是否載入設定及辨識角色。即使四個組件都有摘要，只要 `APDDD1020` 或 `APDDD1024` 仍是錯誤，建置和腳本都會失敗。組件之間的參考方向可以另用[組件相依測試](architecture-testing.md)驗證。

## 3. 執行、讀懂並修正

在有測試的專案或方案目錄，依序執行還原、建置與測試。靜態分析結果檔（SARIF）會保留診斷、角色辨識依據與評估狀態。使用多個專案時，請到各自的專案目錄查看同名檔案。

```powershell
dotnet restore
dotnet build --no-restore -p:ErrorLog=diagnostics.sarif
dotnet test --no-restore
```

錯誤會讓建置以非零退出碼結束。警告預設不會阻擋建置，但可以將警告視為錯誤。例如在 `.editorconfig` 中只提高值物件可變狀態這一條規則的嚴重性。

```ini
[*.cs]
dotnet_diagnostic.APDDD1018.severity = error
```

調整嚴重性不會啟用已排除的規則。需要修正範例時，請從開發環境的說明連結或[診斷索引](../diagnostics/README.md)進入。命令列可能不顯示資訊等級的 `APDDD0002`，可以用[全域設定提高嚴重性](../diagnostics/APDDD0002.md#設定與-suppression)。報告中的 `applicable` 只代表符合適用條件，還要核對執行紀錄。

自動化建置需要實際編譯受檢專案，並在分析器無法載入或執行時停止。例如，將前例的 `<WarningsAsErrors>$(WarningsAsErrors);CS8032;CS9057;AD0001</WarningsAsErrors>` 加入專案屬性。只安裝套件不會替整個原始碼庫設定這些檢查。

## 4. 從小範例開始

想從 HTTP 請求一路追到領域物件，可以照著 [Products 範例](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/samples/Products/README.md)建立和讀取產品，執行測試，再加入刻意違規的值物件。完整方案隨原始碼提供。解開 `.nupkg` 後，`samples/` 另有可直接複製的[事件溯源](../product/event-sourcing-contract.md#執行-basket-範例)與[訊息發布](../product/messaging-contract.md#執行訊息與發布範例)範例。

## 5. 理解規則與版本範圍

把自訂介面對應到某個角色，代表分析器會依已選的規則檢查它。先確認[規則想保護的責任與採用成本](../product/rule-design-rationale.md)，再對照[方法論來源](../product/methodology-references.md)與各規則能判定的範圍。

例如，要修改所有待付款訂單時，先讓查詢介面找出候選識別碼，再由命令端載入每筆訂單，確認目前仍可修改。轉換資料的程式只接收查好的資料，使用案例的輸入也不需要攜帶 HTTP 或訊息代理的型別。

升級時請核對套件版本、診斷編號與自動化建置設定。[升級影響](../releases/0.3.1.md#升級影響) · [穩定線相容政策](../releases/version-policy.md#穩定版相容與維護)

參考契約的 API 說明放在 `lib/net8.0/<組件名稱>.xml`。分析器的組件和 XML 文件在 `analyzers/dotnet/cs/`，由編譯器載入。可以在開發工具查看提示，或直接從 XML 查型別和成員的用途、參數、回傳值及限制。

**已發布套件和目前原始碼的路徑有差異。** 查 `0.3.1` 時，可以從[固定版手冊](https://yuchia-wei.github.io/ArchPrecept/versions/0.3.1/)或解壓後的 `docs/README.md` 開始。要追查當時的實作，請使用 `.nuspec` 的 `repository` 提交識別碼，或從編譯器和 SARIF 的說明連結開啟對應版本。

| 要查的資料 | .NET 0.3.1 已發布套件 | 目前原始碼 |
|---|---|---|
| 安裝指南 | `docs/getting-started.md` | `docs/dotnet/getting-started.md` |
| 規則與診斷訊息 | `rules/catalog.xml` 第 1 版 | [共用目錄](../../rules/catalog.xml)第 2 版與 [.NET 映射](../../rules/dotnet/bindings.xml) |
| 專案 XML 設定結構 | `rules/configuration.xsd` | [rules/dotnet/configuration.xsd](../../rules/dotnet/configuration.xsd)，設定版本仍為 `1` |

目前原始碼封裝的 NuGet 套件會同時提供 `rules/configuration.xsd` 和 `rules/dotnet/configuration.xsd`。這兩個位置對應同一份設定結構。

### 安裝後的常見判讀

| 現象 | 檢查方式 |
|---|---|
| `NU1101` 或 `NU1102` 找不到套件或指定版號 | 執行 `dotnet nuget list source --configfile NuGet.Config`，確認來源、版本及套件來源對應。切換來源驗證時，使用空的 `--packages` 目錄與 `--no-cache`。 |
| 私有來源回傳 `401` 或 `403` | 核對帳號和套件讀取權、權杖權限與有效期限，以及環境變數使用的來源名稱。 |
| `NU1202` 或找不到目標框架套件 | 確認專案的目標框架與套件相容。使用 `dotnet --version` 核對 SDK，練習請用 `net8.0` 或 `net10.0` 搭配相應的 SDK。 |
| `CS8032`、`CS9057` 或 `AD0001` | 分別核對分析器是否能載入、編譯器是否支援該版本，以及執行時是否發生例外。 |
| 放入 XML 後沒有生效 | 確認檔名和 `AdditionalFiles`。未傳給編譯器的檔案不會觸發 `APDDD0001`。 |
| 提高嚴重性卻沒有診斷 | 先確認契約、規則組與個別規則設定。嚴重性只套用到已啟用的規則。 |
| 自訂型別沒有診斷 | 核對完整型別名稱、泛型參數個數、組件名稱及 `Expected` 的評估紀錄。 |
| 結果與設計意圖不同 | 對照 `roleEvidence`、`predicate` 和已知限制，先釐清是否誤判。抑制診斷會隱藏訊息，程式的行為仍然相同。 |
| 查不到 API 提示 | 核對還原版本、組件旁的同名 XML 和對應的 `member`。開發環境使用不同版本時，請以專案實際還原的內容為準。 |
