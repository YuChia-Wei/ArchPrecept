use archprecept_analyzers_core::check;

#[test]
fn the_installed_library_finds_the_time_read() {
    let root = env!("CARGO_MANIFEST_DIR");
    let policy = include_str!("../archprecept.json");
    let report = check(root, policy).unwrap();
    assert!(!report.has_candidates());
    let time = report
        .checks
        .iter()
        .find(|c| c.diagnostic == "APDDD1029")
        .expect("time rule");
    assert_eq!(time.subject, "crate::Account");
    assert!(
        time.findings
            .iter()
            .any(|f| f.target == "std::time::SystemTime::now")
    );
    assert!(
        report
            .checks
            .iter()
            .all(|c| c.diagnostic == "APDDD1029" || c.findings.is_empty()),
        "{report:#?}"
    );
}
