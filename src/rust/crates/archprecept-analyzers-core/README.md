# archprecept-analyzers-core

Run ArchPrecept architecture checks as development tests. No runtime
contract is required. The scanner combines archrules with Rust syntax and
the embedded rule catalog. It reports partial coverage and skipped scopes.

```rust,no_run
use archprecept_analyzers_core::check;

let report = check(
    env!("CARGO_MANIFEST_DIR"),
    r#"{"rules":["APDDD1029"],"roles":{"entity":["crate::Order"]}}"#,
).expect("architecture scan was not evaluated");
assert!(report.is_clean(), "{report:#?}");
```

Use `{}` to check supported official contracts with default settings.
An empty selection without an applicable rule returns an error.
For custom types, choose individual rules or select catalog profiles such
as `"profiles": ["ddd"]` and supply the relevant role paths. Inspect
`report.skipped` for unsupported checks and missing targets even when
`report.is_clean()` is true. The library can run
`cargo metadata --no-deps --frozen` for contract identification.
Keep the compiler and Clippy checks for your project.

[ArchPrecept source and documentation](https://github.com/YuChia-Wei/ArchPrecept)
