# ArchPrecept

ArchPrecept checks architecture rules in C# and Rust. For example, a domain entity can accept an expiration time without depending on a clock. You can check that boundary against your own types, adopt the reference contracts independently, or use both.

| Target | How to start | What runs |
|---|---|---|
| [.NET 0.3.1](https://yuchia-wei.github.io/ArchPrecept/versions/0.3.1/) | Install [ArchPrecept.Analyzers.Core](https://www.nuget.org/packages/ArchPrecept.Analyzers.Core/0.3.1) in each C# project you want to check. Use .NET SDK 8 or 10. | Roslyn evaluates the enabled rules during compilation. A project can also use five optional contract packages and [SDK templates](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/docs/templates.md). |
| [Rust 0.1.0 candidate](https://github.com/YuChia-Wei/ArchPrecept/blob/main/docs/rust/getting-started.md) | Build from `src/rust`, then run the Cargo command or call the core from an architecture test. | The candidate provides [partial checks for 28 of the 32 shared rules](https://github.com/YuChia-Wei/ArchPrecept/blob/main/docs/rust/diagnostics.md). The command, test library and [five optional contract crates](https://github.com/YuChia-Wei/ArchPrecept/blob/main/docs/rust/contracts.md) have not been published to crates.io. |

The two implementations share diagnostic identifiers and design goals. They recognize different language constructs, use separate configuration files and report different evidence. A clean run covers only the checks that actually ran.

.NET **0.3.1** explains when each diagnostic applies, how to fix it, and what the analyzer can miss. It also adds XML documentation for compiler-generated members of `IntegrationMessageDelivery`. The rules and public APIs are unchanged from 0.3.0. [Release notes and package sources](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/docs/releases/0.3.1.md)

Upgrading from ArchPrecept 0.2.0 or earlier? Since 0.3.0, the analyzer checks types that implement or inherit ArchPrecept contracts by default. Clock dependencies can break the build (`APDDD1030`). The packaged PowerShell report uses JSON schema version 2. [Upgrade guide](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/docs/releases/0.3.0.md) · [Scope report](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/docs/scope-report.md)

## Getting started

### .NET packages

In a C# project, add this reference inside an `ItemGroup` and run `dotnet build`. `PrivateAssets="all"` keeps the analyzer from flowing to downstream projects. The [first build example](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/docs/getting-started.md#首次安裝與診斷驗證) shows how to trigger and clear `APDDD1001`.

```xml
<PackageReference Include="ArchPrecept.Analyzers.Core" Version="[0.3.1]" PrivateAssets="all" />
```

- Install the analyzer, map roles in an existing project, or choose optional reference contracts. [Installation](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/docs/getting-started.md) · [Package usage](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/docs/package-usage.md) · [Analyzer configuration](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/docs/product/analyzer-policy.md)
- Generate code with starter and item templates, or use xUnit to check a direct assembly dependency. [Templates](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/docs/templates.md) · [Architecture testing](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/docs/architecture-testing.md)
- Look up an `APDDD` diagnostic (for example, `APDDD1001`) for its trigger conditions, examples, fixes, and suppression guidance. The prefix identifies ArchPrecept diagnostics for teams applying Domain-Driven Design. [Diagnostic index](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/docs/diagnostics/README.md)
- Learn how to replay events and confirm commits, or use message contracts and the application publisher port with your own transport. [Event Sourcing contract](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/docs/product/event-sourcing-contract.md) · [Messaging contract](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/docs/product/messaging-contract.md)
- [Combine ArchPrecept with the AI Collaboration Framework and Stryker.NET](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/docs/aicf-stryker.md) to check a clock dependency and test an expiration boundary. Both tools are optional.

### Rust from source

With a stable Rust toolchain, run these commands from the repository root. The Shop fixture deliberately reads the clock. The scan should exit with code `1`. Replace `roles.json` with `clean.json` to check a different type and get code `0`.

```sh
cd src/rust
cargo run --locked -p cargo-archprecept -- check crates/archprecept-analyzers-core/tests/fixtures/shop --config crates/archprecept-analyzers-core/tests/fixtures/shop/roles.json --json
```

Check the selected roles and skipped checks before interpreting the result. Exit code `2` signals invalid input or an incomplete evaluation. See the [command, configuration and test examples](https://github.com/YuChia-Wei/ArchPrecept/blob/main/docs/rust/getting-started.md).

## Product scope and source layout

See the [current manual](https://yuchia-wei.github.io/ArchPrecept/manual.html), [product decisions](https://github.com/YuChia-Wei/ArchPrecept/blob/main/docs/product/README.md) and [rule design rationale](https://github.com/YuChia-Wei/ArchPrecept/blob/main/docs/product/rule-design-rationale.md). The table describes the current source tree. The .NET links above refer to the published tag, where the guides were directly under `docs/` and the rule catalog still included the .NET implementation details.

| Path | Purpose |
|---|---|
| `src/dotnet/Analyzers/`, `src/dotnet/Contracts/`, `src/dotnet/Templates/` | .NET analyzer, reference contracts, and SDK templates |
| `src/rust/crates/` | Rust analysis core, Cargo command, contract crates and their tests |
| `tests/dotnet/`, `samples/` | .NET tests and consumer examples |
| `tests/conformance/` | Cross-language checks for the shared catalog and language bindings |
| `docs/dotnet/`, `docs/rust/`, `docs/diagnostics/` | Adoption guides and diagnostic help |
| `rules/` | Shared rule catalog (version 2), implementation bindings and configuration schemas for each language |
| `.dev/` | Product requirements and repository development policies |

The seven .NET packages share one version. The Rust workspace is versioned separately. [Platform support and version policy](https://github.com/YuChia-Wei/ArchPrecept/blob/main/docs/releases/version-policy.md)

ArchPrecept's code and documentation are licensed under Apache-2.0. Third-party dependencies retain their respective licenses. [LICENSE](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/LICENSE) · [NOTICE](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/NOTICE)
