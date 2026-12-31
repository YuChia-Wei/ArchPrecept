use archprecept_analyzers_core::check;
use serde_json::json;

const ROOT: &str = concat!(env!("CARGO_MANIFEST_DIR"), "/tests/fixtures/shop");

#[test]
fn only_the_configured_transition_can_write_state_and_only_known_receivers_count() {
    let policy = json!({"rules":["APDDD1009","APDDD1013","APDDD1027","APDDD1028"],
        "roles":{"event-sourced-aggregate":["crate::changes::Account"],"event-state":["crate::changes::State"],
            "repository":["crate::changes::Store"],"persistence-mapper":["crate::changes::restore"],
            "db-context":["crate::changes::Session"],"projection":["crate::changes::Projection"]}});
    let report = check(ROOT, &policy.to_string()).unwrap();
    assert!(!report.has_candidates());
    let observed = |id: &str| {
        report
            .checks
            .iter()
            .filter(|c| c.diagnostic == id)
            .flat_map(|c| c.findings.iter().map(|f| f.target.as_str()))
            .collect::<Vec<_>>()
    };
    assert_eq!(
        observed("APDDD1009"),
        [
            "crate::changes::Account::balance",
            "crate::changes::Account::balance"
        ]
    );
    assert_eq!(
        observed("APDDD1013"),
        [
            "crate::changes::Session::save_changes",
            "crate::changes::Session::add"
        ]
    );
    assert_eq!(observed("APDDD1027"), ["crate::changes::Account::balance"]);
    assert_eq!(observed("APDDD1028"), ["crate::changes::Account"]);
}
