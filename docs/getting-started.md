# 安裝與使用 ArchPrecept

本指南使用七個套件共用的精確版號 **0.1.0**。使用公開 feed 前，先確認選定來源有該版套件。取得本機候選成品後，可直接由檔案來源試裝。已發布的 `0.1.0-preview.1` 可從 NuGet.org 匿名還原，請依對應版本的說明操作。[0.1.0 套件來源](releases/0.1.0.md#取得套件) · [0.1.0-preview.1 發布紀錄](releases/0.1.0-preview.1.md#取得套件) · [0.1.0-preview.1 固定手冊](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.1.0-preview.1/docs/getting-started.md)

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
    <PackageReference Include="ArchPrecept.Analyzers.Core" Version="[0.1.0]" PrivateAssets="all" />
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

還原成功後，第一次建置預期在 `Delete` 出現 **error APDDD1001**。預設的 `legacy` Profile 透過 `IQueryRepository` 辨識查詢角色。從查詢介面移除 `Delete`，保留 `FindName`，再次執行同一條 build 應成功。實際專案可將刪除命令交給負責寫入的 port。[APDDD1001 規則與修正](diagnostics/APDDD1001.md)

## 1. 選擇套件

依下表選擇需要的套件，同一個採用端使用相同的 ArchPrecept 版號。五個 Contracts 套件提供 `net8.0` DLL，套件採用驗證涵蓋 SDK 8／`net8.0` 與 SDK 10／`net10.0`。Analyzer 以 `netstandard2.0` 編譯，由 Roslyn 載入。本版使用 Roslyn 4.8 API，請以相容的 SDK 編譯器執行。範本安裝至 SDK。

| 套件 | 用途與必要相依 |
|---|---|
| ArchPrecept.Templates | 安裝至 .NET SDK 的 [starter／item 範本](templates.md)與[組件邊界測試](architecture-testing.md) |
| ArchPrecept.Analyzers.Core | 編譯期檢查；無 Contracts runtime 相依 |
| ArchPrecept.Contracts.Domain | 選配的 Entity／Aggregate／VO／Domain Event 契約 |
| ArchPrecept.Contracts.Application | Repository、Result、程序內領域事件 port；依賴 Domain |
| ArchPrecept.Contracts.Domain.EventSourcing | 選配 ES 聚合生命週期；依賴 Domain，不包含 Event Store |
| ArchPrecept.Contracts.Messaging | 獨立訊息契約 |
| ArchPrecept.Contracts.Application.Messaging | Publisher port；依賴 Messaging，不包含 transport adapter |

自有模型可以單獨使用 Analyzer。需要參考契約時再加入對應套件；單獨採用 Contracts 的最小用法與相依見[各套件使用範例](package-usage.md)。

## 2. 明確選規則與角色

不加設定時會採用 `legacy`，啟用 APDDD1001–APDDD1017 與命名慣例。要驗證自有契約，沿用前述 Analyzer-only 練習，把 `Orders.cs` 換成下例，移除命名慣例可識別的 marker。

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

再次建置會得到 **error APDDD1001**。移除 `Delete` 後，建置應成功。此例的型別與組件名稱對應前述檔案。移入其他專案時請替換實際名稱，泛型 metadata name 須含 arity，例如 ``Shop.IReadPort`1``。找不到明確 mapping 會回報 APDDD0001。跨專案可在 Directory.Build.props 明確加入一份 `archprecept.repository.xml`，各 Project 可再加入自己的 override。可選 `core`、`web-api`、`messaging`、`event-sourcing`、`framework`、`ddd` 聯集。[設定契約、Profile、角色、合併與例外](product/analyzer-policy.md)

`framework` 是規則慣例 Profile。VO 採嚴格不可變政策，private setter 亦受檢查。APDDD1018 與 APDDD1019 預設 Warning，選用 `ddd` 或個別設定 `enabled="true"` 才會啟用。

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

標準 severity 最後套用，但不會啟用被 Profile 排除的規則。IDE HelpLink 或 [Diagnostic 索引](diagnostics/README.md) 說明修正方向；SARIF 可讀到 Rule ID、roleEvidence、confidence、status。命令列建置可能省略 APDDD0002 的 Info（包含 SARIF）；需要範圍報告時設定 `dotnet_diagnostic.APDDD0002.severity = warning`。applicable 僅代表適用，不是執行證明；not-evaluated、disabled 與不適用也不可視為通過。

採用端 CI 應將 CS8032／CS9057／AD0001 當作 Analyzer 載入／執行失敗，例如 csproj 設定 `<WarningsAsErrors>$(WarningsAsErrors);CS8032;CS9057;AD0001</WarningsAsErrors>`。NuGet 安裝本身不會替整個 repository 建立 CI gate，仍需 CI 實際執行受檢查的 project。

## 4. 從小範例開始

[Products Web API](../samples/Products/README.md) 使用實際套件、無外部服務的 adapter 與 HTTP／UseCase 測試，包含隔離的故意違規與修正。Event Sourcing 手冊示範重播與確認提交。Messaging 手冊示範 JSON 往返、發布 port 與傳遞參數。[Event Sourcing 範例](product/event-sourcing-contract.md#執行-basket-範例) · [Messaging 範例](product/messaging-contract.md#執行訊息與發布範例)

## 5. 理解規則與版本範圍

[規則設計依據](product/rule-design-rationale.md) 說明每條規則保護的責任、採用限制及成本；[方法論來源](product/methodology-references.md) 區分作者原則與產品具體政策。先確認規則適用的角色與 Profile，再依 Diagnostic 的 predicate／限制判讀結果。自有契約 mapping 讓 Analyzer 辨識角色，不會自動免除該角色已選的契約限制。

例如 Aggregate Repository 的 criteria 查詢應由 query port 找候選 ID，再由命令端載入 Aggregate 並驗證目前狀態；純 Mapper 不負責查詢資料；UseCase 的 Input 不直接承載 HTTP 或 broker 型別。這些都是具體採用政策，其方法論支持與適用條件在各規則說明中列出。

`0.1.0` 是首個穩定版號。升級預覽版時，請依當版手冊逐項核對採用的 API、設定及規則。相容更新與破壞性變更的版號安排見[版本政策](releases/version-policy.md)。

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
| 提高 severity 仍沒有規則執行 | 確認 Profile 包含該規則或 Rule enabled=true；severity 不啟用被排除的規則 |
| 自有型別沒有診斷 | 核對完整 metadata name、泛型 arity、assembly 與 Expected；不要將未辨識視為合規 |
| 結果與設計意圖不同 | 先讀 roleEvidence、predicate 與已知限制，確認誤判或不支援範圍；最小 suppression 只暫停檢查，不證明另一政策已被驗證 |
| API tooltip 或套件文件不足 | 以本版 docs 確認責任與限制；完整可讀的 XML summary 及實際隨包文件是正式版發布前要求，不以成功安裝替代文件驗收 |
