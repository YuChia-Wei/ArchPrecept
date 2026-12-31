//! Opt-in, syntax-based Rust architecture checks. No runtime contracts are required.
#![doc=include_str!("../README.md")]
#![forbid(unsafe_code)]
mod boundary;
mod catalog;
mod diagnostics;
mod effects;
mod exports;
mod model;
mod mutation;
mod roles;
mod sources;
mod syntax;

/// JSON Schema for the configuration text accepted by [check].
/// A schema match does not establish that a path resolves or a check can run.
pub const CONFIGURATION_SCHEMA: &str = include_str!(concat!(
    env!("ARCHPRECEPT_RULES"),
    "/rust/configuration.schema.json"
));

use archrules::{Crate, Detail, Violation, Workspace, any_of, rule};
use serde::{Deserialize, Serialize};
use std::collections::{BTreeMap, BTreeSet};
use std::path::Path;

#[derive(Deserialize)]
#[serde(rename_all = "camelCase", deny_unknown_fields)]
struct Policy {
    #[serde(default, deserialize_with = "members")]
    members: Option<Vec<String>>,
    #[serde(default, deserialize_with = "present")]
    target: Option<String>,
    #[serde(default, deserialize_with = "present")]
    features: Option<Vec<String>>,
    #[serde(default)]
    rules: Vec<String>,
    #[serde(default)]
    profiles: Vec<String>,
    #[serde(default)]
    disabled_rules: Vec<String>,
    #[serde(default)]
    severity: BTreeMap<String, String>,
    #[serde(default)]
    roles: BTreeMap<String, Vec<String>>,
    #[serde(default)]
    forbidden_dependencies: Vec<Boundary>,
}

fn present<'de, D: serde::Deserializer<'de>, T: Deserialize<'de>>(
    input: D,
) -> Result<Option<T>, D::Error> {
    T::deserialize(input).map(Some)
}

// Missing members selects a single crate. An explicit empty or null list
// must not silently switch a workspace to single-crate mode.
fn members<'de, D: serde::Deserializer<'de>>(input: D) -> Result<Option<Vec<String>>, D::Error> {
    let members = Vec::<String>::deserialize(input)?;
    if members.is_empty()
        || members.iter().collect::<BTreeSet<_>>().len() != members.len()
        || members.iter().any(|m| {
            m.contains([':', '\\']) || m.split('/').any(|part| matches!(part, "" | "." | ".."))
        })
    {
        return Err(serde::de::Error::custom(
            "expected distinct relative member directories separated by /",
        ));
    }
    Ok(Some(members))
}

#[derive(Deserialize)]
#[serde(deny_unknown_fields)]
struct Boundary {
    from: String,
    to: String,
}

/// One rule in one evaluated scope, including checks with no findings.
#[derive(Debug, Serialize)]
#[serde(rename_all = "camelCase")]
pub struct Check {
    /// Shared APDDD identifier or the independent module dependency check.
    pub diagnostic: String,
    /// Short description of the policy.
    pub title: String,
    /// Rule category from the shared catalog, or `boundary` for a module pair.
    pub category: String,
    /// Repository-relative guide for the shared identifier, when available.
    /// The linked guide distinguishes Rust checks from .NET examples.
    /// Independent module checks omit this field.
    #[serde(skip_serializing_if = "Option::is_none")]
    pub document: Option<String>,
    /// How the check was selected (`configuration`, `profile` or `contract`).
    pub activation: &'static str,
    /// Shared rule identity. A module boundary serializes `ruleId` as `null`.
    pub rule_id: Option<String>,
    /// Effective severity after overrides. All findings affect the exit status.
    pub severity: String,
    /// Analysis mechanism used by this implementation.
    pub mechanism: String,
    /// Implementation coverage. A partial check can miss other forms of the violation.
    pub coverage: String,
    /// Guidance for a finding under the Rust policy.
    pub message: String,
    /// Selected type, function or source module path.
    pub subject: String,
    /// Configured dependency paths or built-in symbols used by this rule.
    pub targets: Vec<String>,
    /// Source sites, sorted and deduplicated within the scope.
    pub findings: Vec<Finding>,
}

/// A one-based position. A candidate is not a confirmed violation.
#[derive(Debug, Serialize, PartialEq, Eq, PartialOrd, Ord)]
#[serde(rename_all = "camelCase")]
pub struct Finding {
    /// Source path relative to the scanned root, with forward slashes.
    pub file: String,
    /// One-based source line.
    pub line: u32,
    /// One-based character position within the line.
    pub column: u32,
    /// Evidence at this site, such as `field`, `bound` or `expr`.
    pub kind: String,
    /// Referenced symbol or the member that triggered the check.
    pub target: String,
    /// Whether path resolution was uncertain. Review these references before acting.
    pub candidate: bool,
}

/// A mapped scope excluded by policy or lacking a binding or target.
#[derive(Debug, Serialize)]
pub struct Skipped {
    /// Shared diagnostic identifier.
    pub diagnostic: String,
    /// Mapped subject which could not be evaluated or was disabled.
    pub subject: String,
    /// Reason for skipping (`disabled`, `no-mapped-target` or `not-implemented`).
    pub reason: &'static str,
}

/// Checks from a source scan, independent of compiler lint settings.
#[derive(Debug, Serialize)]
pub struct Report {
    /// Implementation language (`rust`).
    pub language: &'static str,
    /// Selected workspace directories, absent when scanning a single crate.
    #[serde(skip_serializing_if = "Option::is_none")]
    pub members: Option<Vec<String>>,
    /// Requested target selector, absent if no target was specified.
    #[serde(skip_serializing_if = "Option::is_none")]
    pub target: Option<String>,
    /// Explicit feature selection, including the empty set when supplied.
    #[serde(skip_serializing_if = "Option::is_none")]
    pub features: Option<Vec<String>>,
    /// Explicit catalog profiles, independent of automatic contract checks.
    #[serde(skip_serializing_if = "Vec::is_empty")]
    pub profiles: Vec<String>,
    /// Scopes that were evaluated, including those with no findings.
    pub checks: Vec<Check>,
    /// Mapped scopes that did not run. Roles with no known subject are not listed.
    #[serde(skip_serializing_if = "Vec::is_empty")]
    pub skipped: Vec<Skipped>,
}

impl Report {
    /// True when the evaluated checks have no findings or unresolved candidates.
    /// Inspect [`Self::skipped`] separately to assess coverage.
    pub fn is_clean(&self) -> bool {
        self.checks.iter().all(|check| check.findings.is_empty())
    }

    /// Whether any finding requires confirmation of reference identity.
    /// The command returns exit code `2` in this case, even if the report
    /// also contains confirmed findings.
    pub fn has_candidates(&self) -> bool {
        self.checks
            .iter()
            .any(|check| check.findings.iter().any(|f| f.candidate))
    }
}

/// Check a crate or selected workspace members for architecture violations.
///
/// `root` must contain `Cargo.toml`. Supply JSON text in `config` rather than a
/// filename. Without `members` the scan uses a single crate. For a workspace,
/// list member directories relative to `root`. Pass `"{}"` to discover supported
/// reference contracts. Detection can run `cargo metadata --no-deps --frozen`.
///
/// An evaluated scan returns a [Report] even when it has findings. Inspect
/// [Report::checks] for the required subjects, [Report::skipped] for omitted
/// scopes and [Report::has_candidates] for references that need review.
///
/// # Errors
///
/// Returns an error for invalid mappings, failed source or metadata loading,
/// or a selection that leaves no checks to evaluate.
pub fn check(root: impl AsRef<Path>, config: &str) -> Result<Report, String> {
    let policy: Policy = serde_json::from_str(config.trim_start_matches('\u{feff}'))
        .map_err(|e| format!("configuration: {e}"))?;

    if policy.target.as_ref().is_some_and(|t| t.trim().is_empty())
        || policy.features.as_ref().is_some_and(|fs| {
            fs.iter().collect::<BTreeSet<_>>().len() != fs.len()
                || fs.iter().any(|f| f.trim().is_empty())
        })
    {
        return Err("expected nonempty target and distinct feature names".into());
    }
    let root = root.as_ref();
    if !root.join("Cargo.toml").is_file() {
        return Err(format!("missing Cargo.toml in {}", root.display()));
    }
    if let Some(members) = &policy.members {
        let mut options = Workspace::options(root).members(members);
        if let Some(target) = &policy.target {
            options = options.target(target);
        }
        if let Some(features) = &policy.features {
            options = options.features(features);
        }
        let ws = options.load().map_err(|e| format!("workspace: {e:?}"))?;
        evaluate(root, &ws, policy)
    } else {
        let mut options = Crate::options(root);
        if let Some(target) = &policy.target {
            options = options.target(target);
        }
        if let Some(features) = &policy.features {
            options = options.features(features);
        }
        let code = options.load().map_err(|e| format!("crate: {e:?}"))?;
        evaluate(root, &code, policy)
    }
}

fn evaluate(root: &Path, code: &Crate, mut policy: Policy) -> Result<Report, String> {
    let official = roles::resolve(root, code, &mut policy)?;
    let (mut checks, skipped) = catalog::select(&policy, &official)?;
    if checks.is_empty() && policy.forbidden_dependencies.is_empty() {
        return Err(
            "select at least one check or implement a supported contract with an applicable rule"
                .into(),
        );
    }
    if !checks.is_empty() {
        diagnostics::evaluate(root, code, &policy, &mut checks)?;
    }
    let mut pairs = BTreeSet::new();
    let exports = std::cell::LazyCell::new(|| exports::collect(code));
    for Boundary { from, to } in &policy.forbidden_dependencies {
        if !pairs.insert((from, to)) {
            return Err(format!("duplicate boundary: {from} -> {to}"));
        }
        for module in [from, to] {
            if !code.modules().any(|name| name == *module) {
                return Err(format!("unmapped module: {module}"));
            }
        }
        if from == to {
            return Err(format!("a module cannot forbid itself: {from}"));
        }
        let name = "archprecept::forbidden_dependency";
        let hits = rule(name)
            .modules(any_of([format!("{from}::**")]))
            .must_not_use(any_of([to]))
            .except_in_test_code()
            .evaluate(code)
            .map_err(|e| format!("{name} {from} -> {to}: {e:?}"))?;
        let mut findings = hits
            .into_iter()
            .map(reference)
            .collect::<Result<Vec<_>, _>>()?;
        exports::supplement(code, &exports, from, to, &mut findings);
        checks.push(Check {
            diagnostic: name.into(),
            activation: "configuration",
            title: "Forbidden module dependency".into(),
            category: "boundary".into(),
            document: None,
            rule_id: None,
            severity: "Warning".into(),
            mechanism: "archrules".into(),
            coverage: "partial".into(),
            message: "Forbidden dependency between selected modules".into(),
            subject: from.clone(),
            targets: vec![to.clone()],
            findings,
        });
    }
    for check in &mut checks {
        check.findings.sort();
        check.findings.dedup();
    }
    Ok(Report {
        language: "rust",
        members: policy.members.clone(),
        target: policy.target.clone(),
        features: policy.features.clone(),
        profiles: policy.profiles,
        checks,
        skipped,
    })
}

fn reference(hit: Violation) -> Result<Finding, String> {
    let Detail::Uses {
        target,
        kind,
        certainty,
        ..
    } = hit.detail
    else {
        return Err(format!("unexpected result for {}", hit.rule));
    };
    Ok(Finding {
        file: hit.file.replace('\\', "/"),
        line: hit.line,
        column: hit.column,
        target: target.join("::"),
        kind,
        candidate: certainty == archrules::core::Certainty::Candidate,
    })
}
