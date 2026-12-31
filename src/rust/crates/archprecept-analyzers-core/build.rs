use std::{env, path::PathBuf};

fn main() {
    // A packaged crate carries its own immutable rule data. During development
    // use the shared repository files without generating a second catalog.
    let root = PathBuf::from(env::var_os("CARGO_MANIFEST_DIR").expect("Cargo manifest directory"));
    let mut rules = root.join("rules");
    if !rules.join("catalog.xml").is_file() {
        rules = root.join("../../../../rules");
    }
    for asset in [
        "catalog.xml",
        "rust/bindings.xml",
        "rust/configuration.schema.json",
    ] {
        let path = rules.join(asset);
        assert!(
            path.is_file(),
            "Missing {}. Prepare packages with eng/rust/Build-Packages.ps1",
            path.display()
        );
        println!("cargo::rerun-if-changed={}", path.display());
    }
    println!("cargo::rustc-env=ARCHPRECEPT_RULES={}", rules.display());
}
