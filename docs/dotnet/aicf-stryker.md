# 用 AICF、ArchPrecept 與 Stryker.NET 驗證同一條需求

優惠到期的那一刻，還能用嗎？假設需求寫明「到期當下就失效」，團隊也約定由呼叫端取得時間，優惠實體只接收時間值。有人把 `>=` 改成 `>`，除了剛好到期的那一刻，其他時間的判斷都一樣。架構規則能找出不該出現的時鐘相依，這個比較式的錯誤則需要另一個測試。

| 想確認的問題 | 採用方式 | 應查看的結果 |
|---|---|---|
| 到期當下應該怎麼判定？ | 依需求設計案例，也可用 AI Collaboration Framework（AICF）協助 | 到期前、當下和之後的預期結果 |
| 實體能否從建構子取得時鐘？ | 用 ArchPrecept 編譯一個刻意違規的例子 | 建構子參數上的 APDDD1030 與修正後的建置結果 |
| 測試能抓到比較運算子寫錯嗎？ | 用 xUnit 執行測試，再用 Stryker.NET 暫時替換運算子 | 補上到期當下的案例後，哪個測試能抓到錯誤 |

三者可以分別採用。以下練習使用 ArchPrecept 的 .NET 0.3.1 套件。ArchPrecept 不會安裝或呼叫 AICF、Stryker.NET，也不會把變異測試的分數計入架構報告。

## 1. 先決定預期結果

如果團隊已安裝 AICF，可以把以下文字交給 `test-designer`，選用 `design`。也可以直接使用下表。先寫下預期，再由開發者或持續整合流程執行建置與測試。

```text
請用 test-designer 的 design，依下列需求設計測試，只回覆案例與判準。
優惠在 UTC 到期瞬間即失效。實體接收時間值，不應透過建構子接收 TimeProvider。
以 2030-01-01T00:00:00Z 為到期時間，列出前一秒、當下、後一秒的預期結果。
指出哪個案例能抓到到期當下仍可使用的錯誤，另外設計一組架構違規與修正對照。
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

建立 `Offers/Offers.csproj`。這裡使用官方實體契約，不需要另外指定規則組（Profile）或映射角色。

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

第一次建置應成功。接著在 `Offer` 的大括號內加入這個建構子。

```csharp
public Offer(TimeProvider clock) : this(1, default) { }
```

```powershell
dotnet build Offers/Offers.csproj --no-restore -t:Rebuild -p:ErrorLog=violation.sarif
```

這次建置應該失敗。請確認出錯的是 `clock` 參數，診斷為 **error APDDD1030**。若只有一般 C# 編譯錯誤或分析器載入失敗，請先排除這些問題。接著移除剛才的建構子，再執行下方命令，確認可以成功建置。

```powershell
dotnet build Offers/Offers.csproj --no-restore -t:Rebuild -p:ErrorLog=repaired.sarif
```

這組結果能確認 [APDDD1030](../diagnostics/APDDD1030.md) 會攔下建構子對時鐘的相依。未提供設定檔時，沒有組件摘要。若還要確認 [APDDD1031](../diagnostics/APDDD1031.md) 檢查過 `IsExpired` 的方法參數，請在 `archprecept.project.xml` 加上 `<Expected type="Offers.Offer" role="entity" />`，透過 `AdditionalFiles` 載入，並依[評估報告練習](scope-report.md#用方法參數核對執行證據)保留 `APDDD0002`。

## 3. 用 Stryker.NET 驗證測試判別力

先只測到期前一秒和後一秒。把練習專案的 `Offers.Tests/UnitTest1.cs` 全文換成下例。若在既有的測試專案試做，請另建檔案保留原有測試。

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

先執行 `dotnet test Offers.Tests --no-restore`，確認兩筆測試都通過。若只想手動檢查比較式，可以跳到下方的[到期當下驗證](#手動核對到期當下)。

要觀察 Stryker.NET 自動替換比較運算子的結果，請在練習目錄建立本機工具清單。已有清單時，先檢查工具與版本，略過重複的步驟。這個範例使用 [Stryker.NET 5.2.0](https://www.nuget.org/packages/dotnet-stryker/5.2.0)。

```powershell
dotnet new tool-manifest
dotnet tool install dotnet-stryker --version 5.2.0
```

建立 `Offers.Tests/stryker-config.json`。這裡只會改動練習專案的 `Offer.cs` 來測試斷言，並在本機輸出 JSON 與 HTML 報告。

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

開啟 `before/reports/mutation-report.html` 和 `after/reports/mutation-report.html`，也可以讀取同目錄的 `mutation-report.json`。請對照 `Offer.cs` 的比較式位置和替換內容，兩份報告的變異編號可能不同。

`Survived` 表示改過的程式仍能通過這批測試。`Killed` 表示至少有一個測試抓到這項改動。增加到期當下的案例後，要特別留意把 `>=` 換成 `>` 的那一筆。

下表保留 .NET SDK 10.0.404 搭配 Stryker.NET 5.2.0 的實測結果。重做時請另記實際使用的工具版本。

| 測試資料 | 原始程式 | 改成 `at > ExpiresAt` | 改成 `at < ExpiresAt` |
|---|---|---|---|
| 前一秒、後一秒 | 2 筆通過 | `Survived` | `Killed` |
| 再加入到期當下 | 3 筆通過 | `Killed` | `Killed` |

### 手動核對到期當下

回到練習根目錄。若略過了 Stryker.NET，先在 `Offers.Tests/UnitTest1.cs` 加入 `[InlineData(0, true)]`。確認三筆測試原本都通過，再把 `Offers/Offer.cs` 的 `>=` 暫時換成 `>`，執行 `dotnet test Offers.Tests --no-restore`。只有零秒案例應失敗，預期值是 `true`，實際值是 `false`。還原 `>=` 後重測，三筆都應通過。

若工具沒有產生這個替換，請將手動驗證和工具結果分開記錄。程式碼未被測試執行、執行逾時與編譯失敗，也各有不同的原因。看到 `Survived` 時，先判斷替換是否改變了需求規定的行為，再決定缺少哪項測試。[Stryker.NET 使用方式](https://stryker-mutator.io/docs/stryker-net/getting-started/) · [設定選項](https://stryker-mutator.io/docs/stryker-net/configuration/)

## 4. 將結果帶回審查與 CI

1. 保留同一次提交的建置退出碼、靜態分析結果檔（SARIF）和測試結果。刻意引入的錯誤只留在練習複本。
2. 需要執行變異測試時，在隔離目錄用 `dotnet tool restore` 還原原始碼庫中的本機工具清單。保留工具版本、測試範圍、報告，以及仍需釐清的 `Survived` 項目。
3. 可將需求、固定的測試設計與實際結果交給 AICF `test-designer` 的 `review`，請它核對邊界與斷言、指出尚無證據的情境。是否阻擋合併由團隊依各自風險決定。

本例確認的是優惠實體如何取得時間，以及測試能否找出到期判斷的錯誤。要評估 ArchPrecept 分析器本身，才會改以分析器原始碼為變異對象，並由 Roslyn 測試核對誤報和漏報。
