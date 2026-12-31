# Samples

These samples use ArchPrecept **0.1.0**. For a local candidate, use the matching
packed assets. For a feed, confirm the exact version is available and configure
its source and credentials. Preview.2 has its own versioned examples.
[Configure package sources](../docs/dotnet/getting-started.md#選擇還原來源) ·
[Preview.2 samples](https://github.com/YuChia-Wei/ArchPrecept/tree/v0.1.0-preview.2/samples)

- The Products Web API has a create/read flow with a process-local repository,
  HTTP and use-case tests, and isolated Value Object diagnostic examples.
  [Run Products](Products/README.md)
- Basket shows replay after derived initialization, pending events, and both
  rejected and successful commit confirmation. Its append is simulated in memory.
  [Run Basket](../docs/product/event-sourcing-contract.md#執行-basket-範例)
- Messaging examples use independent console projects for JSON round trips,
  publisher overloads and adapter failures, and host-owned configuration. The
  configuration example validates synthetic settings without contacting a broker.
  [Run the Messaging examples](../docs/product/messaging-contract.md#執行訊息與發布範例)

From the repository root, use the host SDK selected by `global.json` to build the
packages. The consumer commands select installed SDKs 8 and 10 and test the
matching target frameworks. Choose a fresh output directory for the seven packages.

```powershell
./eng/dotnet/Build-Packages.ps1 -OutputDirectory artifacts/packages
./eng/dotnet/Test-PackageConsumer.ps1 -SdkMajor 8 -PackageDirectory artifacts/packages
./eng/dotnet/Test-PackageConsumer.ps1 -SdkMajor 10 -PackageDirectory artifacts/packages
```

The consumer script copies the example sources into isolated projects and
restores from the selected source with a fresh cache. It also exercises
analyzer-only and contract adoption, the rule/profile matrix, invalid settings,
declared coverage and generated-code exclusions. Pass the build's
`-OutputDirectory` as `-PackageDirectory`. Use `-ScratchRoot` to select a directory
for the isolated consumer projects and cache.
