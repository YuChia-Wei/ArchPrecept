# archprecept-analyzers-core

Run architecture checks from a Rust test without adding a runtime dependency. This local `0.1.0` candidate combines archrules and Rust syntax analysis. It reads the shared rule catalog and the Rust bindings embedded at build time. It does not require the reference contracts.

Add the development dependency relative to your crate's `Cargo.toml`. Keep the source checkout intact so the build can read the rule files.

```toml
[dev-dependencies]
archprecept-analyzers-core = { path = "../ArchPrecept/src/rust/crates/archprecept-analyzers-core" }
```

Suppose `src/lib.rs` declares `struct Order;` at the crate root. In `tests/architecture.rs`, check that this entity does not read the system clock directly. Run `cargo test --test architecture`. Replace the example path when your type lives in a module.

```rust,no_run
use archprecept_analyzers_core::check;

let report = check(
    env!("CARGO_MANIFEST_DIR"),
    r#"{"rules":["APDDD1029"],"roles":{"entity":["crate::Order"]}}"#,
).expect("architecture scan was not evaluated");
assert!(report.checks.iter().any(|check|
    check.diagnostic == "APDDD1029" && check.subject == "crate::Order"
));
assert!(report.is_clean(), "{report:#?}");
```

Pass the configuration text to `check`. Use `{}` to discover supported reference contracts. Detection may run `cargo metadata --no-deps --frozen`. For your own types, map `roles` and choose `rules` or `profiles`. An invalid selection or a scan with no executable checks returns an error.

`is_clean()` covers executed checks only. Inspect `skipped` and the expected subjects separately. `has_candidates()` identifies unresolved references that require review. Keep the compiler and Clippy in your build.

[Configuration and test examples](https://github.com/YuChia-Wei/ArchPrecept/blob/main/docs/rust/getting-started.md) · [Rule coverage and limitations](https://github.com/YuChia-Wei/ArchPrecept/blob/main/docs/rust/diagnostics.md)
