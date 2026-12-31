# cargo-archprecept

Check a crate or selected workspace members without adding a dependency to the scanned project. This `0.1.0` candidate is available from source only. From the ArchPrecept repository root, run the Shop example with a stable Rust toolchain.

```sh
cd src/rust
cargo build --locked -p cargo-archprecept
cargo run --locked -p cargo-archprecept -- check crates/archprecept-analyzers-core/tests/fixtures/shop --config crates/archprecept-analyzers-core/tests/fixtures/shop/roles.json --json
```

The fixture deliberately violates several rules. Expect exit code `1`. Switch to `clean.json` to check a different type and get `0`. Add the build output's `debug` directory to this terminal's `PATH` to use the subcommand, or call the executable directly as `cargo-archprecept`.

For a type named `Order` at the root of your own crate, save the following as `archprecept.json` next to its `Cargo.toml`. Adjust the path to match the declaration. Run the commands from that crate's directory.

```json
{"rules":["APDDD1029"],"roles":{"entity":["crate::Order"]}}
```

```sh
cargo archprecept --version
cargo archprecept schema > archprecept.schema.json
cargo archprecept check . --json
```

By default the command reads `archprecept.json` in the scanned directory. A missing default file selects contract discovery. An explicit `--config` path is relative to the working directory and must exist. `schema` writes the embedded configuration schema to standard output.

| Exit code | Result |
|---|---|
| `0` | Executed checks have no findings. Review `skipped` and unmapped roles separately. |
| `1` | Confirmed findings, including warnings and informational findings. |
| `2` | Invalid input, no executable checks or incomplete evaluation. Look for `status` and `reason` on errors, or `candidate: true` in a report that needs review. |

Profiles and explicit rules extend contract checks. `disabledRules` disables a default. `severity` changes the reported level without changing the exit code. The command runs separately from Clippy and the compiler.

[Configuration and architecture tests](https://github.com/YuChia-Wei/ArchPrecept/blob/main/docs/rust/getting-started.md) · [Rust diagnostics](https://github.com/YuChia-Wei/ArchPrecept/blob/main/docs/rust/diagnostics.md)
