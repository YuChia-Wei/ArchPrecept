use crate::{Check, Finding, Policy, catalog, reference, syntax::Syntax};
use archrules::{Crate, Detail, ItemKind, Kind, TAG_TEST, Violation, any_of, rule};
use std::collections::BTreeSet;
use std::path::Path;

pub(super) fn evaluate(root: &Path, code: &Crate, policy: &Policy) -> Result<Vec<Check>, String> {
    let mut checks = catalog::select(policy)?;
    // These roles refer to declarations in the selected source, not names inferred
    // from file paths. A test-only or ambiguous definition cannot prove a mapping.
    for (role, paths) in &policy.roles {
        let subject = match role.as_str() {
            "aggregate" | "entity" | "mapper" => true,
            "db-context" | "repository" | "use-case" | "handler" | "clock" => false,
            _ => return Err(format!("unknown role: {role}")),
        };
        if paths.is_empty() || paths.iter().collect::<BTreeSet<_>>().len() != paths.len() {
            return Err(format!("expected distinct type paths for role: {role}"));
        }
        for path in paths {
            let parts: Vec<_> = path.split("::").collect();
            let count = code
                .facts()
                .declarations
                .iter()
                .filter(|d| {
                    d.path == parts
                        && !d.tags.iter().any(|tag| tag == TAG_TEST)
                        && (d.kind == "struct"
                            || !subject && matches!(d.kind.as_str(), "trait" | "enum"))
                })
                .count();
            if count != 1 {
                return Err(format!(
                    "{role} {path}: expected one declaration, found {count}"
                ));
            }
        }
    }
    let mut syntax = Syntax::default();
    for check in &mut checks {
        let id = check.diagnostic.as_str();
        let (module, name) = check
            .subject
            .rsplit_once("::")
            .ok_or_else(|| format!("expected qualified path: {}", check.subject))?;
        let items = rule(id).items(any_of([module]));
        let targets = any_of(&check.targets);
        let query = match id {
            "APDDD1003" | "APDDD1008" => items
                .of_kind([ItemKind::Struct])
                .named([name])
                .must_not_use(targets)
                .only_kinds([Kind::Type, Kind::Bound]),
            "APDDD1029" => items
                .of_kind([ItemKind::Struct])
                .named([name])
                .must_not_use(targets)
                .only_kinds([Kind::Expr]),
            "APDDD1030" => items
                .of_kind([ItemKind::Field])
                .of_type(targets)
                .must_not_exist(),
            "APDDD1031" => items
                .of_kind([ItemKind::Method])
                .taking(targets)
                .must_not_exist(),
            _ => return Err(format!("no Rust check for {id}")),
        };
        let hits = query
            .except_in_test_code()
            .evaluate(code)
            .map_err(|e| format!("{id} {}: {e:?}", check.subject))?;
        for hit in hits {
            let Some(finding) = for_subject(&check.subject, hit)? else {
                continue;
            };
            let position = (finding.line, finding.column);
            let include = match id {
                "APDDD1029" => syntax.positions(root, &finding)?.calls.contains(&position),
                "APDDD1031" => syntax
                    .positions(root, &finding)?
                    .methods
                    .contains(&position),
                _ => true,
            };
            if include {
                check.findings.push(finding);
            }
        }
    }
    Ok(checks)
}

// Field and method queries select the whole module. Filter by the complete
// owner path so a clock on an unrelated scheduler does not implicate an entity.
fn for_subject(subject: &str, hit: Violation) -> Result<Option<Finding>, String> {
    let owner: Vec<_> = subject.split("::").collect();
    match &hit.detail {
        Detail::Item { item, kind } => {
            if item.len() != owner.len() + 1 || item[..owner.len()] != owner {
                return Ok(None);
            }
            Ok(Some(Finding {
                file: hit.file.replace('\\', "/"),
                line: hit.line,
                column: hit.column,
                kind: kind.clone(),
                target: item.join("::"),
                candidate: false,
            }))
        }
        Detail::Uses {
            item: Some(item), ..
        } => {
            if item.len() < owner.len() || item[..owner.len()] != owner {
                return Ok(None);
            }
            reference(hit).map(Some)
        }
        _ => Err(format!("missing owner in {}", hit.rule)),
    }
}
