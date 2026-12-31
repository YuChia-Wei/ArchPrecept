# 用 AICF、ArchPrecept 與 Stryker.NET 驗證同一條需求

優惠在到期瞬間就失效。團隊也要求 Entity 只接收時間值，由呼叫端取得目前時間。如果有人把 `>=` 改成 `>`，架構仍然符合，優惠卻會晚一刻失效。以下用同一個 `Offer` 看哪項檢查能抓到哪個錯誤。

| 想確認的問題 | 採用方式 | 應查看的結果 |
|---|---|---|
| 到期當下應該怎麼判定？ | 以需求為準，可用 AI Collaboration Framework（AICF）協助設計案例 | 邊界資料、獨立預期值、可觀察的斷言 |
| Entity 能否透過建構式取得時鐘？ | ArchPrecept 配合一個刻意違規的例子 | 指定位置的 APDDD1030 與修正後的建置結果 |
| 測試能否抓到比較運算子寫錯？ | xUnit 與 Stryker.NET | 同一個變異在補測前後的狀態及失敗測試 |

三者可以分別採用。這裡用程式碼、測試及報告交接。ArchPrecept 不會安裝或呼叫 AICF、Stryker.NET，也不會把變異分數併入架構報告。

## 1. 先決定預期結果

採用 AICF 的團隊可把下列文字交給已安裝的 `test-designer`，選擇 `design`。沒有安裝時可以直接使用下表。這一步只設計案例，後續建置與測試由開發者或 CI 執行。

```text
請用 test-designer 的 design，依下列需求設計測試，只回覆案例與判準。
優惠在 UTC 到期瞬間即失效。Entity 接收時間值，不應透過建構式接收 TimeProvider。
以 2030-01-01T00:00:00Z 為到期時間，列出前一秒、當下、後一秒的預期結果。
指出哪個案例能抓到晚一刻失效的錯誤，另外設計一組架構違規與修正對照。
請將需求預期、尚待執行的驗證與已取得的證據分開。
```

| 相對到期時間 | `IsExpired` 預期 | 把 `>=` 改成 `>` 會改變結果嗎？ |
|---|---|---|
| 前一秒 | `false` | 否 |
| 當下 | `true` | 會，錯誤實作會回傳 `false` |
| 後一秒 | `true` | 否 |

這裡採用 [AICF v0.25.0 的測試設計操作](https://github.com/YuChia-Wei/ai-collaboration-framework/blob/v0.25.0/docs/skills/test-designer.md)。依專案實際安裝的技能名稱與版本操作。[安裝與選配](https://github.com/YuChia-Wei/ai-collaboration-framework/blob/v0.25.0/docs/installation.md) · [選用的 .NET 變異測試指引](https://github.com/YuChia-Wei/ai-collaboration-framework/blob/v0.25.0/src/knowledge/dotnet/testing/mutation-testing.md)

## 2. 讓編譯器檢查官方契約

在空白練習目錄使用 PowerShell 7、.NET SDK 10、xUnit 和 VSTest。先確認 `dotnet --version` 為 `10.0.x`，並依[安裝指南](getting-started.md#選擇還原來源)設定套件來源。下列命令都從這個目錄執行。

```powershell
New-Item -ItemType Directory Offers
dotnet new xunit -n Offers.Tests -f net10.0 --no-restore
```

建立 `Offers/Offers.csproj`。這次不選任何 Profile。

```xml
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFramework>net10.0</TargetFramework>
    <WarningsAsErrors>$(WarningsAsErrors);CS8032;CS9057;AD0001</WarningsAsErrors>
  </PropertyGroup>
  <ItemGroup>
    <PackageReference Include="ArchPrecept.Analyzers.Core" Version="[0.3.1]" PrivateAssets="all" />
    <PackageReference Include="ArchPrecept.Contracts.Domain" Version="[0.3.1]" />
  </ItemGroup>
</Project>
```

建立 `Offers/Offer.cs`。

```csharp
using System;
using ArchPrecept.Contracts.Domain;

namespace Offers;

public sealed record Offer(int Id, DateTimeOffset ExpiresAt) : IDomainEntity<int>
{
    public bool IsExpired(DateTimeOffset at) => at >= ExpiresAt;
}
```

```powershell
dotnet add Offers.Tests/Offers.Tests.csproj reference Offers/Offers.csproj
dotnet restore Offers.Tests/Offers.Tests.csproj
dotnet build Offers/Offers.csproj --no-restore -t:Rebuild -p:ErrorLog=clean.sarif
```

第一次建置應成功。現在只在 `Offer` 的大括號內加上這個建構式。

```csharp
public Offer(TimeProvider clock) : this(1, default) { }
```

```powershell
dotnet build Offers/Offers.csproj --no-restore -t:Rebuild -p:ErrorLog=violation.sarif
```

預期建置失敗，且 `clock` 參數出現 **error APDDD1030**。一般 C# 編譯錯誤或 Analyzer 載入失敗不能代替這筆診斷。移除剛才的建構式，再執行下面的命令，確認建置恢復成功。

```powershell
dotnet build Offers/Offers.csproj --no-restore -t:Rebuild -p:ErrorLog=repaired.sarif
```

這組對照可確認本專案的 [APDDD1030](../diagnostics/APDDD1030.md) 能攔下建構式時鐘相依。若還想確認 `IsExpired` 的方法參數受 [APDDD1031](../diagnostics/APDDD1031.md) 檢查，可透過 `AdditionalFiles` 在專案 XML 明列 `<Expected type="Offers.Offer" role="entity" />`，並依[評估範圍報告](scope-report.md#用方法參數核對執行證據)保留 APDDD0002。未提供設定時沒有組件摘要，單看零違規無法確認每條規則都已執行。

## 3. 用 Stryker.NET 驗證測試判別力

只在練習專案中，先用前後兩個時點建立對照。將新生成的 `Offers.Tests/UnitTest1.cs` 全文換成下例。現有專案請保留原有測試。

```csharp
using System;
using Offers;
using Xunit;

public sealed class ExpiryTests
{
    [Theory]
    [InlineData(-1, false)]
    [InlineData(1, true)]
    public void Expiry_includes_the_deadline(int seconds, bool expected)
    {
        var end = new DateTimeOffset(2030, 1, 1, 0, 0, 0, TimeSpan.Zero);
        var offer = new Offer(1, end);
        Assert.Equal(expected, offer.IsExpired(end.AddSeconds(seconds)));
    }
}
```

在練習目錄建立本機工具清單。已有清單的團隊可沿用已核准的版本。此例使用 [Stryker.NET 5.2.0](https://www.nuget.org/packages/dotnet-stryker/5.2.0)。

```powershell
dotnet new tool-manifest
dotnet tool install dotnet-stryker --version 5.2.0
```

建立 `Offers.Tests/stryker-config.json`。只變異消費端的 `Offer.cs`，保留本機 JSON 與 HTML 報告。

```json
{
  "stryker-config": {
    "project": "Offers.csproj",
    "mutate": ["**/Offer.cs"],
    "test-runner": "vstest",
    "concurrency": 2,
    "break-on-initial-test-failure": true,
    "reporters": ["json", "html"]
  }
}
```

進入測試專案。先確認原始測試全數通過，再跑第一次變異測試。每次使用新的輸出目錄，避免混用報告。請勿與使用相同建置輸出的其他測試同時執行。

```powershell
Set-Location Offers.Tests
dotnet test --no-restore
dotnet stryker --skip-version-check --output ../before
```

在 `UnitTest1.cs` 的兩筆 `InlineData` 之間加入 **`[InlineData(0, true)]`**。留在 `Offers.Tests` 執行第二次。

```powershell
dotnet test --no-restore
dotnet stryker --skip-version-check --output ../after
Set-Location ..
```

打開 `before/reports/mutation-report.html` 和 `after/reports/mutation-report.html`。也可以讀取各目錄中的 `mutation-report.json`。依 `Offer.cs`、比較式位置和替換內容對照兩次結果，變異編號可能改變。

以下是 .NET SDK 10.0.404 與 Stryker.NET 5.2.0 執行這個範例的結果。

| 測試資料 | 原始程式 | 改成 `at > ExpiresAt` | 改成 `at < ExpiresAt` |
|---|---|---|---|
| 前一秒、後一秒 | 2 筆通過 | `Survived` | `Killed` |
| 再加入到期當下 | 3 筆通過 | `Killed` | `Killed` |

要確認是哪一筆資料攔下它，可以在練習副本手動把 `>=` 換成 `>`，執行 `dotnet test Offers.Tests --no-restore`。只有零秒案例應失敗，預期值為 `true`，實際值為 `false`。還原 `>=` 並重測，三筆都應通過。

若沒有產生這個替換，手動反例仍能驗證斷言，但需另外註明工具未產生該變異。未覆蓋、逾時及編譯失敗要分開記錄。存活時先判斷替換是否改變需求允許的行為，再決定是否補測。[Stryker.NET 使用方式](https://stryker-mutator.io/docs/stryker-net/getting-started/) · [設定選項](https://stryker-mutator.io/docs/stryker-net/configuration/)

## 4. 將結果帶回審查與 CI

1. 保留同一次提交的建置退出碼、SARIF 和測試結果。刻意違規的反例只在練習副本驗證，勿留在正式程式。
2. 需要變異驗證時，在隔離的工作目錄還原已提交的工具清單（`dotnet tool restore`），再執行選定範圍。保留工具版本、範圍、報告與未解釋的存活變異。
3. 可將需求、固定的測試設計與實際結果交給 AICF `test-designer` 的 `review`，請它核對邊界與斷言、指出尚無證據的情境。是否阻擋合併由團隊依各自風險決定。

若維護的是 Analyzer 本身，變異對象才會換成 Analyzer 原始碼，並由 Roslyn 測試判斷診斷有無漏報或誤報。上述練習只驗證使用者專案的時鐘相依與到期判定。
