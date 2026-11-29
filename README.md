# ArchPrecept

ArchPrecept provides a standalone .NET architecture analyzer and optional reference contracts. The analyzer checks aggregate and query responsibilities, application and delivery boundaries, explicit dependencies, event-sourced state transitions, and value object state at compile time. Explicit role mappings let you use your own interfaces and base types. Consumer projects can use .NET SDK 8 or 10. [Platform support and version policy](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.1.0-preview.2/docs/releases/version-policy.md)

This manual covers **0.1.0-preview.2**. Use the seven matching packages from a local build, or select the exact version once it is available on your preferred registry. NuGet.org supports anonymous restore. The published `0.1.0-preview.1` is available on NuGet.org and GitHub Packages. [0.1.0-preview.2 installation and release notes](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.1.0-preview.2/docs/releases/0.1.0-preview.2.md) · [Preview installation](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.1.0-preview.1/docs/releases/0.1.0-preview.1.md) · [Documentation and version index (Traditional Chinese)](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.1.0-preview.2/docs/README.md)

## Getting started

- Install the analyzer, map roles in an existing project, or choose optional reference contracts. [Installation](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.1.0-preview.2/docs/getting-started.md) · [Package usage](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.1.0-preview.2/docs/package-usage.md) · [Analyzer configuration](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.1.0-preview.2/docs/product/analyzer-policy.md)
- Generate code with starter and item templates, or use xUnit to check a direct assembly dependency. [Templates](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.1.0-preview.2/docs/templates.md) · [Architecture testing](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.1.0-preview.2/docs/architecture-testing.md)
- Look up an `APDDD` diagnostic (for example, `APDDD1001`) for its trigger conditions, examples, fixes, and suppression guidance. The prefix identifies ArchPrecept diagnostics for teams applying Domain-Driven Design. [Diagnostic index](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.1.0-preview.2/docs/diagnostics/README.md)
- Learn how to replay events and confirm commits, or use message contracts and the application publisher port with your own transport. [Event Sourcing contract](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.1.0-preview.2/docs/product/event-sourcing-contract.md) · [Messaging contract](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.1.0-preview.2/docs/product/messaging-contract.md)

The documentation site includes installation guides, usage examples, and diagnostic help. [ArchPrecept documentation](https://yuchia-wei.github.io/ArchPrecept/)

## Product scope and source layout

ArchPrecept uses specific rules informed by DDD, Clean Architecture, Hexagonal Architecture, and SOLID. Diagnostic results cover conditions the enabled rules can evaluate in the current compilation. [Product scope and direction](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.1.0-preview.2/docs/product/README.md) · [Rule design rationale](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.1.0-preview.2/docs/product/rule-design-rationale.md)

| Path | Purpose |
|---|---|
| `src/Analyzers/`, `src/Contracts/`, `src/Templates/` | Analyzer, reference contracts, and SDK templates |
| `tests/`, `samples/` | Automated tests and consumer examples |
| `docs/`, `rules/` | Product documentation, release notes, machine-readable rule catalog, and configuration schema |
| `.dev/` | Product requirements and repository development policies |

The seven packages share a version and can be adopted individually. ArchPrecept's code and documentation are licensed under Apache-2.0. Third-party dependencies retain their respective licenses. [LICENSE](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.1.0-preview.2/LICENSE) · [NOTICE](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.1.0-preview.2/NOTICE)
