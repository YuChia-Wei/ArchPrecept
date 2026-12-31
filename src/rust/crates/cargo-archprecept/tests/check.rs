use std::{path::Path, process::Command};

#[test]
fn cargo_subcommand_reports_the_selected_scope_as_json() {
    let root = Path::new(env!("CARGO_MANIFEST_DIR"))
        .join("../archprecept-analyzers-core/tests/fixtures/shop");
    let output = Command::new(env!("CARGO_BIN_EXE_cargo-archprecept"))
        .args(["archprecept", "check"])
        .arg(&root)
        .arg("--json")
        .output()
        .unwrap();
    assert_eq!(output.status.code(), Some(1), "{output:?}");
    let report: serde_json::Value = serde_json::from_slice(&output.stdout).unwrap();
    assert_eq!(report["checks"][0]["subject"], "crate::domain");
    assert!(
        report["checks"][0]["findings"]
            .as_array()
            .is_some_and(|f| !f.is_empty())
    );
    let error = Command::new(env!("CARGO_BIN_EXE_cargo-archprecept"))
        .arg("check")
        .arg(root)
        .args(["--json", "--config", "no-such-config.json"])
        .output()
        .unwrap();
    assert_eq!(error.status.code(), Some(2));
    let report: serde_json::Value = serde_json::from_slice(&error.stdout).unwrap();
    assert_eq!(report["status"], "not-evaluated");
}
