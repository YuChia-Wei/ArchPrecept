# 用一般測試限制組件的直接依賴

[0.3.1 範本套件](templates.md#安裝範本)提供 `ap-boundary-test`。在已有 xUnit 的測試專案中參考受檢與禁止依賴的兩個組件，各選一個**定義在該組件內**的公開型別。參考可來自專案或 NuGet。此測試只需 SDK、xUnit 與選定的組件參考。

安裝範本後，可在 Products 的練習副本中執行。先依範例的還原說明配置 `NuGet.Config`，再於副本的根目錄執行。以下使用預設的 `net8.0`。驗證 `net10.0` 時，請在兩條測試命令都加上 `-p:SampleTargetFramework=net10.0`。測試專案已參考 Products.Api，並經 Application 契約套件取得 Domain。[Products 範例](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/samples/Products/README.md)

```sh
dotnet new ap-boundary-test -n DomainCannotReferenceProductsApi --namespace Products.Tests.Architecture --sourceType ArchPrecept.Contracts.Domain.IDomainEvent --forbiddenType Products.Sample.Product -o Tests
dotnet test Tests/Products.Tests.csproj --filter FullyQualifiedName~DomainCannotReferenceProductsApi
```

預期一項測試通過。用相反方向驗證失敗訊息。Products.Api 編譯結果直接使用 Domain。

```sh
dotnet new ap-boundary-test -n ProductsCannotReferenceDomain --namespace Products.Tests.Architecture --sourceType Products.Sample.Product --forbiddenType ArchPrecept.Contracts.Domain.IDomainEvent -o Tests
dotnet test Tests/Products.Tests.csproj --no-restore --filter FullyQualifiedName~ProductsCannotReferenceDomain
```

預期失敗訊息列出 `ProductsCannotReferenceDomain`、`Products.Api` 與 `ArchPrecept.Contracts.Domain`。此練習故意禁止 Products 的實際依賴。請移除練習生成的 `Tests/ProductsCannotReferenceDomain.cs`，再執行測試。用於自己的專案時，先確定要維持的依賴方向，若測試發現禁止的參考，將該引用移到正確的層級後重建。

`--namespace` 指定測試類別的命名空間，省略時使用全域命名空間。產生的公開類別與測試方法均含 XML 摘要。`-n` 同時指定規則識別碼與產生的測試型別。要增加一條禁止邊，以另一個名稱選擇另兩個型別。要測不同 TFM 或建置組態，請對各自輸出執行測試。

例如失敗訊息顯示 `Shop.Domain → Shop.Sql` 時，可在 IDE 對 `Shop.Sql` 提供的型別執行「尋找所有參考」，檢查位於 `Shop.Domain` 的結果。若建構子新增了 `Shop.Sql.OrderStore` 參數，光是宣告這個型別就可能留下直接組件參考。測試會指出這條組件依賴，實際使用位置則由原始碼查得。

測試從一般未裁剪組件的 AssemblyRef metadata 讀取直接參考，按名稱、culture、public key token 比對，涵蓋該組件身分的各版本。產生碼與第三方套件只要實際留下這條參考，就納入判讀。必要型別或組件缺少時，編譯或載入會失敗；選到同一組件也會失敗。不同 namespace 的同名型別不影響組件辨識。相同名稱、culture 及簽章身分的二進位在此規則視為同一目標。[.NET 組件參考 API](https://learn.microsoft.com/en-us/dotnet/api/system.reflection.assembly.getreferencedassemblies)

這個範圍不涵蓋未用到的 ProjectReference、傳遞依賴、namespace 之間的使用、反射載入或部署時服務呼叫。採用端選擇邊界及方向，測試只判讀選定的直接參考。[Dependency Rule 的來源](../product/methodology-references.md#s2)；對單一 Aggregate／Entity 使用 DbContext 的語意檢查另見 [APDDD1003](../diagnostics/APDDD1003.md)。
