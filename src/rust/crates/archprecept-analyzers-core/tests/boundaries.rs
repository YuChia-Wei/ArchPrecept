use archprecept_analyzers_core::check;
use std::path::Path;

const POLICY: &str = include_str!("fixtures/shop/archprecept.json");

fn shop() -> &'static Path {
    Path::new(concat!(env!("CARGO_MANIFEST_DIR"), "/tests/fixtures/shop"))
}

#[test]
fn module_dependencies_are_independent_of_the_shared_ddd_rules() {
    let report = check(shop(), POLICY).unwrap();
    let check = &report.checks[0];
    assert_eq!(check.diagnostic, "archprecept::forbidden_dependency");
    assert!(check.rule_id.is_none());
    assert!(check.findings.iter().any(|f| f.file.ends_with("lib.rs")
        && f.target == "crate::application::Command"
        && f.line > 0
        && f.column > 0
        && !f.candidate));
}

#[test]
fn ignores_test_only_dependencies_and_does_not_infer_a_domain_from_the_name() {
    let report = check(shop(), &POLICY.replace("crate::domain", "crate::clean")).unwrap();
    assert!(report.is_clean());
}

#[test]
fn bad_selections_do_not_pass() {
    for config in [
        "{}".to_string(),
        r#"{"typo": []}"#.to_string(),
        POLICY.replacen('{', r#"{"members":null,"#, 1),
        POLICY.replacen('{', r#"{"members":[],"#, 1),
        POLICY.replacen('{', r#"{"members":["../other"],"#, 1),
        r#"{"forbiddenDependencies":[
            {"from":"crate::domain","to":"crate::application"},
            {"from":"crate::domain","to":"crate::application"}
        ]}"#
        .to_string(),
        POLICY.replace("domain", "missing"),
        POLICY.replace("application", "missing"),
    ] {
        assert!(check(shop(), &config).is_err(), "{config}");
    }
}
