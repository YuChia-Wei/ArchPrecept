use archprecept_analyzers_core::{Report, check};
use serde_json::json;

const ROOT: &str = concat!(env!("CARGO_MANIFEST_DIR"), "/tests/fixtures/shop");

fn scan(ids: &[&str]) -> Report {
    let config = json!({"rules":ids,"roles":{
        "db-context":["crate::boundaries::Session"],
        "repository":["crate::boundaries::Store"],
        "use-case":["crate::boundaries::Read","crate::boundaries::Write","crate::boundaries::BadUse","crate::boundaries::Empty","crate::boundaries::Generic","crate::boundaries::Missing","crate::boundaries::OneOperation"],
        "dispatch-handler":["crate::boundaries::Handler","crate::boundaries::One","crate::boundaries::Two","crate::boundaries::NoneMapped"],
        "controller":["crate::boundaries::Api","crate::boundaries::Legal"],
        "background-service":["crate::boundaries::Worker"],
        "command":["crate::boundaries::Command"],
        "query":["crate::boundaries::Query"],
        "bus":["crate::boundaries::Bus"],
        "transport":["crate::boundaries::Transport"],
        "service-locator":["crate::boundaries::Locator"]
    }});
    let report = check(ROOT, &config.to_string()).unwrap();
    assert!(!report.has_candidates());
    report
}

fn hits<'a>(report: &'a Report, id: &str) -> Vec<(&'a str, &'a str)> {
    report
        .checks
        .iter()
        .filter(|c| c.diagnostic == id)
        .flat_map(|c| {
            c.findings.iter().map(|f| {
                (
                    c.subject.rsplit("::").next().unwrap(),
                    f.target.rsplit("::").next().unwrap(),
                )
            })
        })
        .collect()
}

#[test]
fn http_and_background_entry_points_distinguish_construction_from_parameters() {
    let r = scan(&[
        "APDDD1005",
        "APDDD1006",
        "APDDD1014",
        "APDDD1022",
        "APDDD1023",
        "APDDD1024",
    ]);
    assert_eq!(hits(&r, "APDDD1005"), [("Api", "Session")]);
    assert_eq!(hits(&r, "APDDD1022"), [("Worker", "Session")]);
    // Both the outer handler and the unit-struct use case are newly constructed.
    // The function value, tuple constructor value and composition root are legal.
    assert_eq!(hits(&r, "APDDD1006"), [("Api", "Handler"), ("Api", "Read")]);
    assert_eq!(
        hits(&r, "APDDD1023"),
        [("Worker", "Handler"), ("Worker", "Read")]
    );
    assert_eq!(
        hits(&r, "APDDD1014"),
        [("Api", "Handler"), ("Api", "Store")]
    );
    assert_eq!(hits(&r, "APDDD1024"), [("Worker", "Bus")]);
}

#[test]
fn identifies_forbidden_use_case_dependencies_and_extra_operations() {
    let r = scan(&["APDDD1010", "APDDD1012", "APDDD1015", "APDDD1016"]);
    assert_eq!(hits(&r, "APDDD1010"), [("BadUse", "Locator")]);
    assert_eq!(
        hits(&r, "APDDD1012"),
        [("BadUse", "Store"), ("BadUse", "Store")]
    );
    assert_eq!(
        hits(&r, "APDDD1015"),
        [
            ("BadUse", "execute"),
            ("BadUse", "handle"),
            ("Empty", "Empty"),
            ("Generic", "execute"),
            ("Missing", "Missing")
        ]
    );
    assert_eq!(
        hits(&r, "APDDD1016"),
        [
            ("BadUse", "Bus"),
            ("BadUse", "Read"),
            ("BadUse", "Transport")
        ]
    );
}

#[test]
fn counts_distinct_dependencies_and_only_the_first_business_parameter() {
    let r = scan(&["APDDD1011", "APDDD1017"]);
    assert_eq!(hits(&r, "APDDD1011"), [("Handler", "Handler")]);
    assert_eq!(
        hits(&r, "APDDD1017"),
        [
            ("NoneMapped", "NoneMapped"),
            ("Two", "Two"),
            ("Two", "Store")
        ]
    );
}
