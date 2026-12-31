# Samples

The .NET examples target ArchPrecept **0.3.1**. The Rust examples use the separate **0.1.0** source candidate. Choose the example that matches the question you want to answer.

| Example | What to try | Limit |
|---|---|---|
| [Products Web API](Products/README.md) | Create a product, follow the returned location and reject a negative price. Then introduce two value object violations and restore a clean build. | Data lives in the running process. |
| [Basket event sourcing](../docs/product/event-sourcing-contract.md#執行-basket-範例) | Replay a basket, apply new events, reject a mismatched commit version and confirm the correct one. | The append is simulated in memory. |
| [Messaging](../docs/product/messaging-contract.md#執行訊息與發布範例) | Run separate console examples for JSON round trips, publisher overloads, adapter failures and host configuration. | The examples use synthetic settings and do not contact a broker. |
| [Rust Shop](../docs/rust/getting-started.md#跑一次範例) | Compare the selected subjects in `roles.json` and `clean.json`, then [test the same entity before and after a change](../docs/rust/getting-started.md#從-cargo-test-執行). | Run from `src/rust`. The fixture has deliberate violations. |
| [Rust contracts](../docs/rust/contracts.md) | Check identity, replay, version confirmation and publication with the crate examples and tests. | The local crates have not been published to crates.io. |

## Run the .NET examples

Use an installed .NET SDK 8 or 10. For a standalone example, copy the indicated sources outside this repository so its `global.json` and build settings do not apply. [Choose a package source](../docs/dotnet/getting-started.md#選擇還原來源) and use one set of packages throughout the exercise. NuGet.org supports anonymous restore. GitHub Packages requires read access. For older code, use the corresponding tag, for example [0.1.0-preview.2](https://github.com/YuChia-Wei/ArchPrecept/tree/v0.1.0-preview.2/samples).

## Verify a local .NET build

From the repository root, the build uses the SDK selected by `global.json`. Choose an unused output directory for the seven packages. The following commands build and test this source revision, then use the installed consumer SDKs with matching target frameworks.

```powershell
./eng/dotnet/Build-Packages.ps1 -OutputDirectory artifacts/packages
./eng/dotnet/Test-PackageConsumer.ps1 -SdkMajor 8 -PackageDirectory artifacts/packages
./eng/dotnet/Test-PackageConsumer.ps1 -SdkMajor 10 -PackageDirectory artifacts/packages
```

Pass the same package directory to both consumer checks. Each run creates isolated projects, uses a fresh package cache, and checks the analyzer, reference and custom contracts, templates, rule selection and generated code exclusions. Set `-ScratchRoot` on the scripts to choose where to put temporary outputs.

The current branch uses `eng/dotnet/`. The published .NET `v0.3.1` tag uses `eng/`. To reproduce the release, use the [scripts from that tag](https://github.com/YuChia-Wei/ArchPrecept/tree/v0.3.1/eng) with the matching artifacts.
