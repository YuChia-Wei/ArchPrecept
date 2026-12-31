---
title: "APDDD1028：Entity 初始化器須位於建立或重建邊界"
diagnostic_id: APDDD1028
document_version: 0.2
status: draft
lang: zh-TW
canonical_path: docs/diagnostics/APDDD1028.md
---

# APDDD1028：Entity 初始化器須位於建立或重建邊界

[.NET 的觸發條件與範例](#適用範圍與觸發條件) · [Rust 0.1.0 候選版（部分支援）](#rust-的判定與限制)

## 目的與預設嚴重性

屬性已經改成 `init`，為什麼建立訂單時還會在 `new` 看到警告？

`init` 限制了何時可以指派屬性，呼叫端仍然能自己決定新訂單的起始狀態。這條規則檢查的是誰在組裝新實體。

預設為警告（`warning`）。採用 ArchPrecept 的實體或聚合根契約時預設啟用。使用自訂契約時，需明確設定 `entity` 或 `aggregate` 角色，再啟用這條規則。

## 設計理由與取捨

假設每筆新訂單都要有有效的客戶識別碼，並從尚未出貨的狀態開始。若各個使用案例都自行填寫這兩個欄位，就得各自記得並遵守條件。把建立流程集中在建構子或工廠方法，能讓新訂單有一致的起點。讀回已出貨的舊訂單時，則須另外保留重建途徑。[領域模型的建立與重建](../product/rule-design-rationale.md#domain)

## 適用範圍與觸發條件

建立實體或聚合根時，若初始化器直接指派執行個體欄位或屬性，就會檢查建立的位置。一般的 `new Order`、由目標型別推斷的 `new()`、可從泛型條件約束辨識角色的 `new T()` 都包含在內。即使一次設定多個成員，也只在該次建立的 `new` 上回報一次。

以下位置可以用初始化器設定新實例。

- 被建立的實體本身及其巢狀型別。衍生類別建立基底實體時仍會檢查。
- 有內建契約或明確角色設定的儲存庫，包含已辨識的儲存庫子角色。
- 在 `archprecept.project.xml` 宣告 `layer="persistence"`，且明確對應到 `mapper` 角色的資料對應器。

只有類別名稱含 `Repository` 或 `Mapper`，或方法叫作 `Rehydrate`，都不足以取得例外。測試專案的判定方式見[測試專案設定](#測試專案)。

## 違規範例

呼叫端能直接決定新訂單是否已出貨。三個指派只會收到一筆初始化器診斷。

```csharp
using ArchPrecept.Contracts.Domain;

public sealed class Order : IDomainEntity<int>
{
    public int Id { get; init; }
    public int CustomerId { get; init; }
    public bool IsShipped { get; init; }
}

public static class Checkout
{
    public static Order Open(int id, int customerId) =>
        new Order { Id = id, CustomerId = customerId, IsShipped = false };
}
```

## 合規範例

建構子驗證客戶識別碼，並負責設定尚未出貨的起始狀態。

```csharp
using System;
using ArchPrecept.Contracts.Domain;

public sealed class Order : IDomainEntity<int>
{
    public int Id { get; }
    public int CustomerId { get; }
    public bool IsShipped { get; private set; }

    public Order(int id, int customerId)
    {
        if (customerId <= 0)
            throw new ArgumentOutOfRangeException(nameof(customerId));

        Id = id;
        CustomerId = customerId;
        IsShipped = false;
    }
}

public static class Checkout
{
    public static Order Open(int id, int customerId) => new Order(id, customerId);
}
```

## 修正指引

新建訂單時，只讓呼叫端提供必要資料。從資料庫還原既有訂單時，可以由實體內部的重建方法、已辨識的儲存庫或持久化層的資料對應器處理。重建路徑仍須驗證識別碼、狀態與其他資料是否一致。

## 已知限制與例外

單純呼叫建構子、空初始化器、只呼叫集合 `Add` 的初始化器、未被辨識為實體的資料傳輸物件與 `with` 複製都不觸發這條規則。工具產生的程式碼也會略過。

指派右側若又建立另一個實體，會分開檢查。若右側改寫既有實體，則由 [APDDD1027](APDDD1027.md) 檢查。取得重建例外只代表允許在該處逐項指派，仍須另外確認重建結果是否正確。

## 設定與 Suppression

使用自訂契約時，可在[設定檔](../product/analyzer-policy.md)選用 `ddd` 規則組，或加入 `<Rule id="APDDD1028" enabled="true" />`。規則啟用後，可在 `.editorconfig` 設定 `dotnet_diagnostic.APDDD1028.severity`，也可參考[局部抑制範例](README.md#調整嚴重性與局部抑制)。

### 測試專案

測試常需要直接準備一筆已出貨的訂單。只要編譯器收到的全域設定 `build_property.IsTestProject` 或 `build_property.IsTestingPlatformApplication` 有任一項可解析為 `true`，分析器就會在這次編譯略過 `APDDD1028`。若兩者都沒有提供有效的 `true` 值，就依原本的規則設定檢查。這項例外不影響 `APDDD1027`。[VSTest 與 Microsoft.Testing.Platform 的專案屬性](https://learn.microsoft.com/en-us/dotnet/core/project-sdk/msbuild-props#istestingplatformapplication)

以 `PackageReference` 直接參考 `ArchPrecept.Analyzers.Core` 時，套件內的 `.props` 會將上述兩個 MSBuild 屬性提供給編譯器。若用 `ProjectReference` 或手動載入分析器，可在測試專案加入以下設定，將測試工具設定的屬性傳給編譯器。

```xml
<ItemGroup>
  <CompilerVisibleProperty Include="IsTestProject" />
  <CompilerVisibleProperty Include="IsTestingPlatformApplication" />
</ItemGroup>
```

若建置時沒有設定這兩個屬性，可在測試專案的 `archprecept.project.xml` 停用這條規則，並用 `AdditionalFiles` 傳入設定。已有設定檔時，把 `Rule` 加入現有的 `ArchPrecept` 元素即可。

```xml
<ArchPrecept version="1">
  <Rule id="APDDD1028" enabled="false" />
</ArchPrecept>
```

若只有準備測試資料的程式碼需要例外，可以在儲存庫根目錄的 `.editorconfig` 限定檔案路徑。下例只略過 `Fixtures` 目錄下的 C# 檔案。

```ini
[tests/Order.Tests/Fixtures/*.cs]
dotnet_diagnostic.APDDD1028.severity = none
```

## Rust 的判定與限制

一般函式建立 `Account { balance: 10 }` 會直接決定初始餘額。請改呼叫 `Account::open()` 等領域建構操作。`repository` 和 `persistence-mapper` 可重建實體，單獨標為 `mapper` 沒有這項例外。

[受檢角色與限制](https://github.com/YuChia-Wei/ArchPrecept/blob/main/docs/rust/diagnostics.md#實體與值物件) · [設定與停用規則](https://github.com/YuChia-Wei/ArchPrecept/blob/main/docs/rust/getting-started.md#選取規則與設定嚴重性)

## 對應實作與測試

**.NET 分析器**

- 檢查邏輯見 [EntityWriteAnalyzer.cs](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/src/Analyzers/ArchPrecept.Analyzers.Core/EntityWriteAnalyzer.cs)、[EntityRuleFacts.cs](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/src/Analyzers/ArchPrecept.Analyzers.Core/EntityRuleFacts.cs)、[AnalyzerConfiguration.cs](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/src/Analyzers/ArchPrecept.Analyzers.Core/AnalyzerConfiguration.cs)。
- 測試案例見 [EntityWriteAnalyzerTests.cs](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/tests/Analyzers/ArchPrecept.Analyzers.Core.Tests/EntityWriteAnalyzerTests.cs)。
- [規則目錄](../../rules/catalog.xml) 中的 `AP-ENTITY-004` 對應 `APDDD1028`。
- [套件安裝驗證](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/eng/Test-PackageConsumer.ps1)

**Rust 候選版**

[判定邏輯](https://github.com/YuChia-Wei/ArchPrecept/blob/main/src/rust/crates/archprecept-analyzers-core/src/mutation.rs) · [測試案例](https://github.com/YuChia-Wei/ArchPrecept/blob/main/src/rust/crates/archprecept-analyzers-core/tests/mutation.rs)
