use archprecept_analyzers_core::{Report, check};
use serde_json::{Value, json};
use std::path::Path;

const POLICY: &str = include_str!("fixtures/shop/roles.json");
const ROOT: &str = concat!(env!("CARGO_MANIFEST_DIR"), "/tests/fixtures/shop");

fn scan(policy: Value) -> Report {
    check(ROOT, &policy.to_string()).unwrap()
}

#[test]
fn joins_shared_rule_ids_and_default_severities_to_the_selected_rust_checks() {
    let report = check(ROOT, POLICY).unwrap();
    for (id, rule, severity, target) in [
        (
            "APDDD1003",
            "AP-DOMAIN-001",
            "Warning",
            "crate::data::Session",
        ),
        (
            "APDDD1008",
            "AP-MAPPER-002",
            "Warning",
            "crate::data::Repository",
        ),
        (
            "APDDD1030",
            "AP-ENTITY-006",
            "Error",
            "crate::domain::Order::clock",
        ),
        (
            "APDDD1031",
            "AP-ENTITY-007",
            "Info",
            "crate::domain::Order::run",
        ),
    ] {
        let check = report.checks.iter().find(|c| c.diagnostic == id).unwrap();
        assert_eq!(check.rule_id.as_deref(), Some(rule));
        assert_eq!(check.severity, severity);
        assert_eq!(check.coverage, "partial");
        let targets: Vec<_> = check.findings.iter().map(|f| f.target.as_str()).collect();
        assert_eq!(targets, [target], "{id}");
    }
}

#[test]
fn time_requires_a_call_in_the_selected_owner() {
    let report =
        scan(json!({"rules":["APDDD1029"],"roles":{"aggregate":["crate::domain::Order"]}}));
    let time = &report.checks[0];
    assert_eq!(time.rule_id.as_deref(), Some("AP-ENTITY-005"));
    let source = std::fs::read_to_string(Path::new(ROOT).join("src/lib.rs")).unwrap();
    // Alias, parenthesized path and a call after non-ASCII text.
    assert_eq!(time.findings.len(), 3);
    for f in &time.findings {
        assert_eq!(f.target, "std::time::SystemTime::now");
        let line = source.lines().nth(f.line as usize - 1).unwrap();
        assert!(
            line.chars()
                .nth(f.column as usize - 1)
                .is_some_and(char::is_alphabetic)
        );
    }
}

#[test]
fn accepts_values_function_references_same_names_and_other_owners() {
    let mut config: Value = serde_json::from_str(POLICY).unwrap();
    config["roles"]["entity"] = json!(["crate::domain::Clean", "crate::domain::Shadow"]);
    config["roles"]["mapper"] = json!(["crate::other::SimpleView"]);
    assert!(scan(config).is_clean());
}

#[test]
fn explicit_reexport_still_points_to_the_mapped_context() {
    let report = scan(json!({"rules":["APDDD1003"],"roles":{
        "entity":["crate::domain::Imported"], "db-context":["crate::data::Session"]
    }}));
    assert!(
        report.checks[0]
            .findings
            .iter()
            .any(|f| f.target == "crate::data::Session")
    );
}

#[test]
fn unimplemented_rules_incomplete_configuration_and_missing_types_are_not_evaluated() {
    for invalid in [
        POLICY.replace("APDDD1008", "APDDD1001"),
        POLICY.replace("APDDD1008", "APDDD9999"),
        POLICY.replace("APDDD1008", "APDDD1003"),
        POLICY.replace("domain::Order", "domain::Missing"),
        POLICY.replace("data::Session", "data::Unknown"),
        POLICY.replace("domain::Order", "data::Clock"),
        POLICY.replace("entity", "entities"),
        json!({"rules":["APDDD1003"], "roles":{"entity":["crate::domain::Order"]}}).to_string(),
        json!({"rules":["APDDD1029"]}).to_string(),
    ] {
        assert!(check(ROOT, &invalid).is_err(), "{invalid}");
    }
}
