# ArchPrecept Analyzers Core

此 NuGet 套件提供編譯期架構規則，不包含 Contracts runtime、AI CLI 或 Framework。一般 `dotnet build` 可執行。

- [安裝與最小驗證入口](../../../../docs/dotnet/getting-started.md)
- [Diagnostic 手冊與 HelpLink](../../../../docs/diagnostics/README.md)
- [Profile、角色映射、優先序與評估界線](../../../../docs/product/analyzer-policy.md)
- [共用 Rule Catalog](../../../../rules/catalog.xml) 與 [.NET 實作映射](../../../../rules/dotnet/bindings.xml)
- [Products Web API 套件 sample](../../../../samples/Products/README.md)

從 0.3.0 起，分析器對實作或繼承官方契約的型別預設啟用全部對應規則，可逐條停用。包括 Value Object 的 APDDD1018／APDDD1019、Outbound Adapter 的 APDDD1020／APDDD1021，以及 Entity 封裝、時鐘與 I/O 的 APDDD1025–APDDD1032。未選 Profile 時仍套用 legacy 的 APDDD1001–APDDD1017。delivery 啟用 APDDD1022–APDDD1024，檢查 gRPC／背景服務入口。APDDD0001 表示無效設定，APDDD0002 提供組件角色摘要和型別評估範圍。每項規則的 Profile、角色及 severity 由 Catalog 提供。

```xml
<PackageReference Include="ArchPrecept.Analyzers.Core" Version="[0.3.1]" PrivateAssets="all" />
```

需要精確自有契約時，用 AdditionalFiles 的 repository／project XML 設定完整 metadata 與 assembly；不需要安裝產品 Contracts。命名慣例仍可選用，但診斷會標示低信心。規則沒有聲稱覆蓋未辨識的全部型別；用 Expected 取得特定範圍的狀態。

原始碼維護可執行 Analyzer 測試，發布驗收使用 `eng/dotnet/Build-Packages.ps1` 與 `eng/dotnet/Test-PackageConsumer.ps1`，對 SDK 8／10 的真實 nupkg 驗證。原始碼內含式 ProjectReference 範例仍保留在 templates，但不代替套件驗收。

```powershell
dotnet test tests/dotnet/Analyzers/ArchPrecept.Analyzers.Core.Tests/ArchPrecept.Analyzers.Core.Tests.csproj
```

此套件直接由編譯器載入，使用開發環境提供的 Roslyn。請將套件來源設為本機封裝目錄或已提供所選版本的 registry。[0.3.1 安裝與升級](../../../../docs/releases/0.3.1.md) · [Preview.2 版本說明](../../../../docs/releases/0.1.0-preview.2.md)
