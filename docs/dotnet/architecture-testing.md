# 用一般測試限制組件的直接依賴

假設團隊希望領域層不依賴網站專案。有人在領域物件的建構子加上一個網站專案的型別，程式仍可能編譯成功。要在測試時攔下這種變更，可以用 [ArchPrecept.Templates 0.3.1](templates.md#安裝範本) 的 `ap-boundary-test` 建立一個 xUnit 測試。

測試專案要能參考兩個組件，來源可以是專案或 NuGet 套件。各選一個**定義在該組件內的公開型別**，用 `--sourceType` 指定要檢查的組件，`--forbiddenType` 指定它不能直接參考的組件。執行時只需要 .NET SDK、xUnit 和這兩個組件，不必載入分析器。

## 用同一對組件試兩個方向

安裝範本後，依 [Products 範例](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/samples/Products/README.md)準備一份可還原的複本，進入複本根目錄。測試專案直接參考 `Products.Api`，也透過應用層契約取得 `ArchPrecept.Contracts.Domain`。預設目標是 `net8.0`。若使用 SDK 10 測試 `net10.0`，兩次 `dotnet test` 都要加上 `-p:SampleTargetFramework=net10.0`。

先確認領域契約沒有直接參考 `Products.Api`。

```sh
dotnet new ap-boundary-test -n DomainCannotReferenceProductsApi --namespace Products.Tests.Architecture --sourceType ArchPrecept.Contracts.Domain.IDomainEvent --forbiddenType Products.Sample.Product -o Tests
dotnet test Tests/Products.Tests.csproj --filter FullyQualifiedName~DomainCannotReferenceProductsApi
```

預期有一項測試通過。接著交換方向。`Products.Api` 實際用到領域契約，所以這次要看到測試失敗。

```sh
dotnet new ap-boundary-test -n ProductsCannotReferenceDomain --namespace Products.Tests.Architecture --sourceType Products.Sample.Product --forbiddenType ArchPrecept.Contracts.Domain.IDomainEvent -o Tests
dotnet test Tests/Products.Tests.csproj --no-restore --filter FullyQualifiedName~ProductsCannotReferenceDomain
```

失敗訊息會列出測試名稱 `ProductsCannotReferenceDomain`、來源組件 `Products.Api` 和禁止的相依 `ArchPrecept.Contracts.Domain`。這個方向是為了練習判讀而刻意禁止的。請從練習複本移除 `Tests/ProductsCannotReferenceDomain.cs`，再執行 `dotnet test Tests/Products.Tests.csproj --no-restore`。

## 套用到自己的專案

`-n` 同時指定測試類別和失敗訊息中的名稱。每多檢查一個方向，請換一個名稱。`--namespace` 決定產生的類別放在哪個命名空間，省略時使用全域命名空間。若有不同的目標框架或建置組態，請分別對相應的輸出執行測試。

例如測試指出 `Shop.Domain → Shop.Sql`，可以在開發工具找出 `Shop.Sql` 型別的所有參考，再查看 `Shop.Domain` 中的使用位置。若建構子宣告了 `Shop.Sql.OrderStore` 參數，即使沒有呼叫它，也可能留下直接參考。請把這項相依移到負責儲存的實作，再建置並執行測試。

## 測試能判斷的範圍

測試對一般未裁剪的組件呼叫 [Assembly.GetReferencedAssemblies](https://learn.microsoft.com/en-us/dotnet/api/system.reflection.assembly.getreferencedassemblies)，依組件名稱、文化特性（culture）及公開金鑰權杖（public key token）比對，涵蓋同一身分的各個版本。即使型別名稱相同，也會依實際定義它的組件判斷。產生的程式碼或第三方套件只要留下這條直接參考，就會被檢出。

兩個型別屬於同一組件時，測試會要求重新選擇。必要的型別或組件不存在時，編譯或載入會失敗。

未使用的 `ProjectReference`、間接相依、同一組件內的命名空間關係、反射載入和服務呼叫都不在檢查範圍內。要決定哪個方向應該禁止，可參考[相依規則的來源](../product/methodology-references.md#s2)。若要檢查聚合根或實體是否依賴 `DbContext`，請看 [APDDD1003](../diagnostics/APDDD1003.md)。
