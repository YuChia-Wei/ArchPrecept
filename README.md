# ArchPrecept

ArchPrecept provides a standalone .NET architecture analyzer and optional reference contracts. The analyzer checks aggregate and query responsibilities, application and delivery boundaries, explicit dependencies, event-sourced state transitions, and value object state at compile time. Explicit role mappings let you use your own interfaces and base types. Consumer projects can use .NET SDK 8 or 10. [Platform support and version policy](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/docs/releases/version-policy.md)

The Rust 0.1.0 candidate in `src/rust` includes a test library, a Cargo command and five optional contract crates. See `docs/rust/getting-started.md`, `docs/rust/diagnostics.md` and `docs/rust/contracts.md` in the source checkout. Rust has partial coverage of the shared rules. The crates are available for local evaluation and have not been published to crates.io.

Version **0.3.1** explains when each diagnostic applies, how to fix it, and what the analyzer can miss. It also adds XML documentation for compiler-generated members of `IntegrationMessageDelivery`. The rules and public APIs are unchanged from 0.3.0. [Release notes and package sources](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/docs/releases/0.3.1.md)

Upgrading from 0.2.0 or earlier? Since 0.3.0, the analyzer checks types that implement or inherit ArchPrecept contracts by default. Clock dependencies can break the build (`APDDD1030`). The packaged PowerShell report uses JSON schema version 2. [Upgrade guide](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/docs/releases/0.3.0.md) · [Scope report](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/docs/scope-report.md)

## Getting started

- Install the analyzer, map roles in an existing project, or choose optional reference contracts. [Installation](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/docs/getting-started.md) · [Package usage](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/docs/package-usage.md) · [Analyzer configuration](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/docs/product/analyzer-policy.md)
- Generate code with starter and item templates, or use xUnit to check a direct assembly dependency. [Templates](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/docs/templates.md) · [Architecture testing](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/docs/architecture-testing.md)
- Look up an `APDDD` diagnostic (for example, `APDDD1001`) for its trigger conditions, examples, fixes, and suppression guidance. The prefix identifies ArchPrecept diagnostics for teams applying Domain-Driven Design. [Diagnostic index](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/docs/diagnostics/README.md)
- Learn how to replay events and confirm commits, or use message contracts and the application publisher port with your own transport. [Event Sourcing contract](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/docs/product/event-sourcing-contract.md) · [Messaging contract](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/docs/product/messaging-contract.md)
- [Combine ArchPrecept with AICF and Stryker.NET](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/docs/aicf-stryker.md) to check a clock dependency and test an expiration boundary. Both tools are optional.

The documentation site includes installation guides, usage examples, and diagnostic help. [ArchPrecept documentation](https://yuchia-wei.github.io/ArchPrecept/)

## Product scope and source layout

ArchPrecept uses specific rules informed by DDD, Clean Architecture, Hexagonal Architecture, and SOLID. Diagnostic results cover conditions the enabled rules can evaluate in the current compilation. [Product scope and direction](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/docs/product/README.md) · [Rule design rationale](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/docs/product/rule-design-rationale.md)

| Path | Purpose |
|---|---|
| `src/dotnet/Analyzers/`, `src/dotnet/Contracts/`, `src/dotnet/Templates/` | .NET analyzer, reference contracts, and SDK templates |
| `tests/dotnet/`, `samples/` | Automated tests and consumer examples |
| `docs/`, `rules/` | Product documentation, release notes, machine-readable rule catalog, and configuration schema |
| `.dev/` | Product requirements and repository development policies |

The seven packages share a version and can be adopted individually. ArchPrecept's code and documentation are licensed under Apache-2.0. Third-party dependencies retain their respective licenses. [LICENSE](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/LICENSE) · [NOTICE](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.1/NOTICE)
