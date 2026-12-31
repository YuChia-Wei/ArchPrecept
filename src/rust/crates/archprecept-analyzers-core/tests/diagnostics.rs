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

#[test]
fn resolves_aliases_bounds_trait_methods_and_calls_without_reporting_markers_or_callbacks() {
    let mut cfg: Value = serde_json::from_str(POLICY).unwrap();
    cfg["roles"]["entity"] = json!(["crate::advanced::Invoice", "crate::advanced::Status"]);
    cfg["roles"]["mapper"] = json!(["crate::advanced::project"]);
    let report = scan(cfg);
    assert!(!report.has_candidates());
    let mut observed = report
        .checks
        .iter()
        .flat_map(|check| {
            check.findings.iter().map(|f| {
                assert_eq!(f.file, "src/advanced.rs");
                (f.line, check.diagnostic.as_str())
            })
        })
        .collect::<Vec<_>>();
    observed.sort();
    let expected = include_str!("fixtures/shop/src/advanced.rs")
        .lines()
        .enumerate()
        .filter_map(|(i, line)| {
            line.split_once("// APDDD")
                .map(|(_, n)| (i as u32 + 1, format!("APDDD{}", n.trim())))
        })
        .collect::<Vec<_>>();
    assert_eq!(
        observed,
        expected
            .iter()
            .map(|(line, id)| (*line, id.as_str()))
            .collect::<Vec<_>>()
    );
}

#[test]
fn honors_target_and_explicit_features() {
    let mut cfg = json!({"roles":{"entity":["crate::advanced::Other"]},
        "rules":["APDDD1029"],"target":"wasm32-unknown-unknown","features":[]});
    assert!(scan(cfg.clone()).is_clean());
    cfg["features"] = json!(["wall"]);
    assert!(!scan(cfg.clone()).is_clean());
    cfg["features"] = json!([]);
    cfg["target"] = json!("x86_64-unknown-linux-gnu");
    assert!(!scan(cfg).is_clean());
}

#[test]
fn resolves_unique_glob_exports_independently_of_module_order() {
    let report = scan(json!({
      "rules": [
        "APDDD1003",
        "APDDD1008",
        "APDDD1030",
        "APDDD1031"
      ],
      "roles": {
        "entity": [
          "crate::product::domain::Model"
        ],
        "mapper": [
          "crate::product::domain::Mapper"
        ],
        "clock": [
          "crate::product::application::TimeService"
        ],
        "db-context": [
          "crate::product::application::Db"
        ],
        "repository": [
          "crate::product::application::Store"
        ]
      },
      "forbiddenDependencies": [
        {
          "from": "crate::product::domain",
          "to": "crate::product::application"
        }
      ]
    }));
    for id in ["APDDD1003", "APDDD1008", "APDDD1030", "APDDD1031"] {
        let entry = report.checks.iter().find(|c| c.diagnostic == id).unwrap();
        assert!(!entry.findings.is_empty(), "{id}");
    }
    let module = report.checks.iter().find(|c| c.rule_id.is_none()).unwrap();
    assert!(
        module
            .findings
            .iter()
            .any(|f| f.target == "crate::product::application::Store" && f.kind == "bound")
    );
}
