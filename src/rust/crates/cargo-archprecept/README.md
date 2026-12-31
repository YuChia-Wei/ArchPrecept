# cargo-archprecept

Check a Rust crate or selected workspace members without adding a runtime
dependency. Run the binary directly as `cargo-archprecept` or use the
Cargo subcommand when the binary is on PATH.

```sh
cargo archprecept --version
cargo archprecept schema > archprecept.schema.json
cargo archprecept check . --json
cargo archprecept check ../shop --config shop.json
```

For a custom model, save this configuration as `archprecept.json` after
replacing the example path with the actual type.

```json
{"rules":["APDDD1029"],"roles":{"entity":["crate::Order"]}}
```

Without a file, the scanner looks for supported ArchPrecept contracts.
Exit code 0 indicates clean selected checks, 1 indicates findings and 2
indicates an incomplete evaluation, unresolved candidates or invalid input.
Review skipped scopes and keep the compiler and Clippy in your workflow.

[ArchPrecept source and documentation](https://github.com/YuChia-Wei/ArchPrecept)
