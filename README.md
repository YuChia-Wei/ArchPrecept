# ArchPrecept

ArchPrecept provides a standalone .NET architecture analyzer and optional reference contracts. The analyzer checks aggregate and query responsibilities, application and delivery boundaries, explicit dependencies, event-sourced state transitions, and value object state at compile time. Explicit role mappings let you use your own interfaces and base types. Consumer projects can use .NET SDK 8 or 10. [Platform support and version policy](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.0/docs/releases/version-policy.md)

Version **0.3.0** automatically checks types that implement or inherit ArchPrecept contracts. You can disable individual rules. Existing builds may fail on clock dependencies (APDDD1030). Custom roles can map to several contracts. The packaged PowerShell report uses JSON schema v2 and separates rule eligibility from observed checks. [Upgrade notes and package sources](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.0/docs/releases/0.3.0.md) · [Scope report](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.0/docs/scope-report.md)

## Getting started

- Install the analyzer, map roles in an existing project, or choose optional reference contracts. [Installation](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.0/docs/getting-started.md) · [Package usage](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.0/docs/package-usage.md) · [Analyzer configuration](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.0/docs/product/analyzer-policy.md)
- Generate code with starter and item templates, or use xUnit to check a direct assembly dependency. [Templates](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.0/docs/templates.md) · [Architecture testing](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.0/docs/architecture-testing.md)
- Look up an `APDDD` diagnostic (for example, `APDDD1001`) for its trigger conditions, examples, fixes, and suppression guidance. The prefix identifies ArchPrecept diagnostics for teams applying Domain-Driven Design. [Diagnostic index](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.0/docs/diagnostics/README.md)
- Learn how to replay events and confirm commits, or use message contracts and the application publisher port with your own transport. [Event Sourcing contract](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.0/docs/product/event-sourcing-contract.md) · [Messaging contract](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.0/docs/product/messaging-contract.md)
- [Combine ArchPrecept with AICF and Stryker.NET](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.0/docs/aicf-stryker.md) to check a clock dependency and test an expiration boundary. Both tools are optional.

The documentation site includes installation guides, usage examples, and diagnostic help. [ArchPrecept documentation](https://yuchia-wei.github.io/ArchPrecept/)

## Product scope and source layout

ArchPrecept uses specific rules informed by DDD, Clean Architecture, Hexagonal Architecture, and SOLID. Diagnostic results cover conditions the enabled rules can evaluate in the current compilation. [Product scope and direction](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.0/docs/product/README.md) · [Rule design rationale](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.0/docs/product/rule-design-rationale.md)

| Path | Purpose |
|---|---|
| `src/Analyzers/`, `src/Contracts/`, `src/Templates/` | Analyzer, reference contracts, and SDK templates |
| `tests/`, `samples/` | Automated tests and consumer examples |
| `docs/`, `rules/` | Product documentation, release notes, machine-readable rule catalog, and configuration schema |
| `.dev/` | Product requirements and repository development policies |

The seven packages share a version and can be adopted individually. ArchPrecept's code and documentation are licensed under Apache-2.0. Third-party dependencies retain their respective licenses. [LICENSE](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.0/LICENSE) · [NOTICE](https://github.com/YuChia-Wei/ArchPrecept/blob/v0.3.0/NOTICE)
