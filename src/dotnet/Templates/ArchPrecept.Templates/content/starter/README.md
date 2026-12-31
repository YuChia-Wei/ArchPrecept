# SampleShop

This console project uses the `STARTER_CONTRACT_MODE` contract mode. It creates an identifier and validates a product name for one invocation. `Program.cs` accepts the command-line input, `CreateProductUseCase` coordinates the operation, and `ProductName` rejects blank names and trims surrounding whitespace. Add a storage interface and implementation if the product must survive the process.

## Run the example

From the generated project directory, restore the exact versions in the project file using your configured NuGet sources. Build once and try both inputs.

```sh
dotnet restore
dotnet build --no-restore
dotnet run --no-build -- Paper
dotnet run --no-build
```

The first run prints `Created: Paper` and exits with code `0`. The second writes `Product name is required.` to standard error and exits with code `1`. This is the expected validation failure.

## Verify the analyzer

Run these commands with the same ArchPrecept templates installed. The first command previews the file changes. The second creates `Domain/Price.cs`.

```sh
dotnet new ap-vo -n Price --namespace SampleShop.Domain --contracts STARTER_CONTRACT_MODE -o Domain --dry-run
dotnet new ap-vo -n Price --namespace SampleShop.Domain --contracts STARTER_CONTRACT_MODE -o Domain
dotnet build --no-restore
```

`Price.Value` is a read-only decimal. Choose the currency and valid range for your domain. To exercise the analyzer, change `{ get; }` to `{ get; set; }` on that property and rebuild. Expect `APDDD1018` to fail the build. Remove the setter and build again.

The project includes `archprecept.project.xml` through `AdditionalFiles`. Name inference is disabled. Reference mode uses `ArchPrecept.Contracts.Domain.IValueObject`. Custom mode maps `SampleShop.Domain.IDomainValue` by type and assembly name. Both configurations promote `APDDD1018` to an error. A passing build only covers roles and checks the analyzer recognized.

## Add a use case

```sh
dotnet new ap-usecase -n PlaceOrder --namespace SampleShop.Application --base IUseCase -o Application
dotnet build --no-restore
```

The new interface inherits the mapped contract in `Application/IUseCase.cs`. The generated implementation throws `NotImplementedException` until you supply the behavior.

When replacing the example, update `Program.cs`, remove the unused `ProductName` and `CreateProductUseCase` types and adjust the matching `Expected` entries. Keep the shared `IUseCase` contract and mapping while another use case depends on them.
