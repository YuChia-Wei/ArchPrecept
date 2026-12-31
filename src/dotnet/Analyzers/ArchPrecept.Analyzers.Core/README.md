# ArchPrecept Analyzers Core

如果現有專案已經有實體、儲存庫或使用案例的介面，可以只安裝 `ArchPrecept.Analyzers.Core`。C# 編譯器在 `dotnet build` 時載入這個套件，不需要在應用程式執行時載入參考契約。

## 先確認有檢查到指定的型別

在每個要檢查的專案中，把以下參考放進 `ItemGroup`。`PrivateAssets="all"` 讓其他專案參考這個專案時，不會一併取得分析器。

```xml
<PackageReference Include="ArchPrecept.Analyzers.Core" Version="[0.3.1]" PrivateAssets="all" />
```

依[安裝指南](../../../../docs/dotnet/getting-started.md)設定套件來源，用 .NET SDK 8 或 10 還原及建置。試著在查詢介面加入 `Delete`，確認 [APDDD1001](../../../../docs/diagnostics/APDDD1001.md) 出現，再移除它重建。也可以用 [Products 範例](../../../../samples/Products/README.md)測試值物件的限制。

- 預設採用 `legacy` 規則組，涵蓋 `APDDD1001` 到 `APDDD1017`。只從名稱推測的角色，可信程度較低。不同規則接受的辨識方式見[分析器設定](../../../../docs/product/analyzer-policy.md)。
- 從 0.3.0 起，實作或繼承官方契約的型別會預設啟用對應檢查。可以逐條停用。既有介面則透過 `AdditionalFiles` 傳入設定檔，用完整型別名稱和組件名稱指定角色，再選擇需要的規則。
- [APDDD0001](../../../../docs/diagnostics/APDDD0001.md) 表示設定無效。用 `Expected` 宣告需要追蹤的型別後，可以從 [APDDD0002](../../../../docs/diagnostics/APDDD0002.md) 查閱評估範圍。宣告預期角色本身不會啟用規則。

## 查閱實作和套件

[0.3.1](../../../../docs/releases/0.3.1.md) 的套件說明連結會指向該版原始碼。現在的[共用規則目錄](../../../../rules/catalog.xml)和 [.NET 實作映射](../../../../rules/dotnet/bindings.xml)分開維護。專案設定仍使用[版本 1 的 XML 結構](../../../../rules/dotnet/configuration.xsd)。[診斷索引](../../../../docs/diagnostics/README.md)列出各規則的適用條件、修正與例外。

維護此分析器時，在原始碼庫根目錄執行下列測試。套件的實際安裝、範本和自有契約驗收另見[本機封裝及採用流程](../../../../samples/README.md#verify-a-local-net-build)。

```powershell
dotnet test tests/dotnet/Analyzers/ArchPrecept.Analyzers.Core.Tests/ArchPrecept.Analyzers.Core.Tests.csproj
```

[0.1.0-preview.2 版本說明](../../../../docs/releases/0.1.0-preview.2.md)
