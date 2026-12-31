use archprecept_analyzers_core::{Report, check};
use serde_json::json;

const ROOT: &str = concat!(env!("CARGO_MANIFEST_DIR"), "/tests/fixtures/contracts");

fn targets<'a>(report: &'a Report, id: &str) -> Vec<&'a str> {
    report
        .checks
        .iter()
        .filter(|c| c.diagnostic == id)
        .flat_map(|c| &c.findings)
        .map(|f| f.target.as_str())
        .collect()
}

#[test]
fn detects_renamed_contracts_and_ignores_local_lookalikes() {
    let report = check(ROOT, "{}").unwrap();
    assert_eq!(targets(&report, "APDDD1001"), ["crate::Store::delete_all"]);
    assert!(report.checks.iter().any(|c| c.diagnostic == "APDDD1015"
        && c.subject == "crate::Fetch"
        && c.findings.is_empty()));
    assert_eq!(targets(&report, "APDDD1018"), ["crate::Amount::0"]);
    assert_eq!(targets(&report, "APDDD1019"), ["crate::Snapshot::0"]);
    assert_eq!(targets(&report, "APDDD1025"), ["crate::Order::id"]);
    assert_eq!(targets(&report, "APDDD1026"), ["crate::Order::edit"]);
    assert_eq!(
        targets(&report, "APDDD1029"),
        ["std::time::SystemTime::now"]
    );
    assert_eq!(targets(&report, "APDDD1032"), ["crate::Order::read"]);
    assert!(
        !report
            .checks
            .iter()
            .any(|c| c.subject.contains("::local::"))
    );
    assert!(
        report
            .skipped
            .iter()
            .any(|c| c.diagnostic == "APDDD1030" && c.reason == "no-mapped-target")
    );
}

#[test]
fn custom_mappings_extend_the_scan_and_disabling_one_rule_preserves_the_rest() {
    let policy = json!({"severity":{"APDDD1025":"Info"},"rules":["APDDD1001","APDDD1020","APDDD1025"],"disabledRules":["APDDD1029"],
        "roles":{"db-context":["crate::Session"],"repository":["crate::Adapter"],"query-repository":["crate::Reader"],"entity":["crate::hidden::Secret"]}});
    let report = check(ROOT, &policy.to_string()).unwrap();
    assert_eq!(
        targets(&report, "APDDD1020"),
        ["crate::Adapter::exposed", "crate::Adapter::get"]
    );
    assert_eq!(targets(&report, "APDDD1025"), ["crate::Order::id"]);
    assert_eq!(
        targets(&report, "APDDD1001"),
        [
            "crate::Reader::list",
            "crate::Reader::purge_items",
            "crate::Store::delete_all"
        ]
    );
    assert!(report.checks.iter().any(|c| c.diagnostic == "APDDD1025"
        && c.severity == "Info"
        && c.document.as_deref() == Some("docs/diagnostics/APDDD1025.md")));
    assert!(
        report
            .skipped
            .iter()
            .any(|c| c.diagnostic == "APDDD1029" && c.reason == "disabled")
    );
    assert!(targets(&report, "APDDD1029").is_empty());
    assert!(!targets(&report, "APDDD1032").is_empty());
    assert!(
        check(
            ROOT,
            r#"{"rules":["APDDD1029"],"disabledRules":["APDDD1029"]}"#
        )
        .is_err()
    );
}

#[test]
fn selected_profiles_do_not_silence_official_checks_or_count_unsupported_rules_as_clean() {
    let policy = json!({"profiles":["web-api","core"],"roles":{"controller":["crate::Adapter"],"db-context":["crate::Session"]}});
    let report = check(ROOT, &policy.to_string()).unwrap();
    assert!(!targets(&report, "APDDD1005").is_empty());
    assert!(
        report
            .skipped
            .iter()
            .any(|c| c.diagnostic == "APDDD1004" && c.reason == "not-implemented")
    );
    assert!(!targets(&report, "APDDD1029").is_empty());
    assert!(check(ROOT, r#"{"profiles":["invented"]}"#).is_err());
    assert!(check(ROOT, r#"{"profiles":["core","core"]}"#).is_err());
}
