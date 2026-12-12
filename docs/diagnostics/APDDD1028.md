---
title: "APDDD1028：Entity 初始化器須位於建立或重建邊界"
diagnostic_id: APDDD1028
document_version: 0.1
status: draft
lang: zh-TW
canonical_path: docs/diagnostics/APDDD1028.md
---

# APDDD1028：Entity 初始化器須位於建立或重建邊界

## 目的與預設嚴重性

外部呼叫端若逐項組裝 Entity，可能略過建立時應同時成立的不變條件。官方 Entity 與 Aggregate Root 契約預設啟用此檢查。`APDDD1028` 對每個違規的 `new` 運算式回報一次 `warning`。

## 適用範圍與觸發條件

建立由內建或精確映射契約辨識的 Entity／Aggregate 時，若初始化器直接指定執行個體欄位或屬性，就會檢查建立位置。對 `init` 屬性賦值也依同一條件檢查。明寫型別、目標型別推斷的 `new()`，以及編譯器可由限制辨識角色的 `new T()` 都在範圍內。多個成員共用一筆診斷。

下列位置允許以初始化器指定新實例的成員：

- 被建立的 Entity 自身，或該 Entity 內的巢狀型別。衍生型別建立其基底 Entity 時仍會受檢查。
- 由內建或精確 mapping 辨識的 Repository 型別，包括已辨識的 Repository 子角色。
- 在 `archprecept.project.xml` 宣告 `layer="persistence"` 的專案中，已精確映射為 `mapper` 的型別。

僅以類別或方法名稱表達 `Repository`、`Mapper` 或 `Rehydrate`，均無法取得持久化角色豁免。若 ORM 透過 Entity 內的重建方法建立實例，也符合 Entity 自身的建立邊界。

## 違規範例

假設 `Order` 已由契約辨識為 Entity。Use Case 直接指定狀態，會在 `new` 回報。

```csharp
public Order Open(Guid customerId) =>
    new Order { CustomerId = customerId, Status = OrderStatus.Open };
```

## 合規範例

呼叫端使用 `new Order(customerId)`。建構式驗證客戶識別碼並設定訂單的起始狀態。

```csharp
public Order(Guid customerId)
{
    if (customerId == Guid.Empty) throw new ArgumentException(nameof(customerId));
    CustomerId = customerId;
    Status = OrderStatus.Open;
}
```

## 修正指引

一般建立情境可由建構式檢查必要條件並完成初始化。從持久化快照重建既有 Entity 時，可在 Entity 自身的重建方法或有精確角色證據的持久化位置逐一設定成員，並由該路徑驗證資料完整性。

## 已知限制與例外

單純呼叫建構式、空初始化器、只呼叫集合 `Add` 的初始化器、DTO 初始化器及 `with` 複製皆不觸發此規則。右側若另外建立 Entity，該次建立獨立檢查。若右側改寫既有 Entity，該寫入由 APDDD1027 檢查。辨識重建位置僅說明該位置取得例外，重建結果仍須由契約與行為測試驗證。 [既有 Entity 的寫入](APDDD1027.md)

## 設定與 Suppression

自有契約可以 `profiles="ddd"` 或 `<Rule id="APDDD1028" enabled="true" />` 選用。若設定 `<Rule id="APDDD1028" enabled="false" />`，初始化器對新實例的指派即略過，APDDD1027 仍獨立檢查既有 Entity。可在 `.editorconfig` 調整已啟用規則的嚴重性，或以成對的 `#pragma warning disable APDDD1028` 與 `#pragma warning restore APDDD1028` 記錄局部例外。 [Analyzer 設定](../product/analyzer-policy.md)

### 測試專案

測試可用初始化器直接準備新 Entity 的狀態。當編譯器全域 Analyzer 設定中的 `build_property.IsTestProject` 或 `build_property.IsTestingPlatformApplication` 任一可解析為布林值 `true`，APDDD1028 自動略過該次編譯。兩者皆未提供可解析為 `true` 的值時，依規則的啟用設定檢查。這項例外只適用於 APDDD1028，已啟用的 APDDD1027 仍檢查既有 Entity 的寫入。[VSTest 與 Microsoft.Testing.Platform 的專案屬性](https://learn.microsoft.com/en-us/dotnet/core/project-sdk/msbuild-props#istestingplatformapplication)

直接以 `PackageReference` 引用 `ArchPrecept.Analyzers.Core` 時，套件的 `build` `.props` 會向編譯器公開兩個 MSBuild 屬性。若用 `ProjectReference` 或手動引用 Analyzer，可在測試專案的 MSBuild 設定加入下列項目，傳遞測試工具已設定的屬性值。

```xml
<ItemGroup>
  <CompilerVisibleProperty Include="IsTestProject" />
  <CompilerVisibleProperty Include="IsTestingPlatformApplication" />
</ItemGroup>
```

若測試專案的建置沒有提供這兩個屬性，也可在該專案的 `archprecept.project.xml` 明確停用 APDDD1028，再以 `AdditionalFiles` 將設定傳給編譯器。已有設定檔時，把 `Rule` 合併至既有的 `ArchPrecept` 根元素。

```xml
<ArchPrecept version="1">
  <Rule id="APDDD1028" enabled="false" />
</ArchPrecept>
```

若只需允許部分測試檔案，例如目錄正好是 `tests/Order.Tests/Fixtures/`，可在 repository 根目錄的 `.editorconfig` 用相對路徑限定 suppression。

```ini
[tests/Order.Tests/Fixtures/*.cs]
dotnet_diagnostic.APDDD1028.severity = none
```

## 對應實作與測試

`EntityWriteAnalyzer` 檢查物件建立及其直接成員指派。`EntityWriteAnalyzerTests` 涵蓋 Entity 自身、巢狀型別、衍生型別、Repository、持久化 Mapper、DTO、命名相似的型別及規則停用情境。 [規則目錄](../../rules/catalog.xml)
