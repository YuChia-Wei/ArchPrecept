use crate::{
    Check, Finding, Policy, catalog,
    sources::{Sources, Usage, belongs_to},
};
use archrules::{Crate, core::Certainty};
use std::{collections::BTreeSet, path::Path};

pub(super) fn evaluate(root: &Path, code: &Crate, policy: &Policy) -> Result<Vec<Check>, String> {
    let mut checks = catalog::select(policy)?;
    if checks.is_empty() && policy.roles.is_empty() {
        return Ok(checks);
    }
    let subjects = checks.iter().map(|c| c.subject.as_str()).collect();
    let sources = Sources::load(root, code, &subjects)?;
    for (role, paths) in &policy.roles {
        let kinds: &[&str] = match role.as_str() {
            "aggregate" | "entity" => &["struct", "enum"],
            "mapper" => &["struct", "enum", "fn"],
            "db-context" | "repository" | "use-case" | "handler" | "clock" => {
                &["struct", "enum", "trait"]
            }
            _ => return Err(format!("unknown role: {role}")),
        };
        if paths.is_empty() || paths.iter().collect::<BTreeSet<_>>().len() != paths.len() {
            return Err(format!("expected distinct type paths for role: {role}"));
        }
        for path in paths {
            let parts: Vec<_> = path.split("::").collect();
            let count = sources
                .declarations
                .iter()
                .filter(|d| d.path == parts && kinds.contains(&d.kind.as_str()))
                .count();
            if count != 1 {
                return Err(format!(
                    "{role} {path}: expected one declaration, found {count}"
                ));
            }
        }
    }
    for check in &mut checks {
        match check.diagnostic.as_str() {
            "APDDD1003" | "APDDD1008" => references(check, &sources, false),
            "APDDD1029" => references(check, &sources, true),
            "APDDD1030" | "APDDD1031" => clocks(check, &sources),
            id => return Err(format!("no Rust check for {id}")),
        }
    }
    Ok(checks)
}

fn references(check: &mut Check, sources: &Sources<'_>, calls: bool) {
    let targets = sources.targets(
        &check.targets,
        if calls { Usage::Call } else { Usage::Type },
    );
    for (fact, r) in &sources.references {
        if !fact
            .item
            .as_ref()
            .is_some_and(|item| belongs_to(item, &check.subject))
        {
            continue;
        }
        let pos = (fact.line, fact.column);
        let syntax = &sources.files[fact.file.as_str()].syntax;
        let target = match (calls, r.kind.as_str()) {
            (true, "expr") if syntax.calls.contains(&pos) => targets.find(r),
            (true, "type") => syntax
                .qualified_calls
                .get(&pos)
                .and_then(|m| targets.qualified(r, m)),
            (false, "type" | "bound") => targets.find(r),
            (false, "expr") => targets.associated(r),
            _ => None,
        };
        if let Some(target) = target {
            check.findings.push(Finding {
                file: fact.file.replace('\\', "/"),
                line: fact.line,
                column: fact.column,
                kind: r.kind.clone(),
                target: target.to_owned(),
                candidate: r.certainty == Certainty::Candidate,
            });
        }
    }
}

fn clocks(check: &mut Check, sources: &Sources<'_>) {
    let targets = sources.targets(&check.targets, Usage::Type);
    let held = check.diagnostic == "APDDD1030";
    for (name, file) in &sources.files {
        let subject = &check.subject;
        let mut inspect = |(line, column), kind: &str, target: String, points: &[_]| {
            if let Some(candidate) = targets.evidence(file, points) {
                check.findings.push(Finding {
                    file: name.replace('\\', "/"),
                    line,
                    column,
                    kind: kind.into(),
                    target,
                    candidate,
                });
            }
        };
        let mut owners = std::collections::BTreeMap::new();
        for d in sources
            .declarations
            .iter()
            .filter(|d| d.file == *name && belongs_to(&d.path, subject))
        {
            let pos = (d.line, d.column);
            match d.kind.as_str() {
                "field" if held => {
                    if let Some(points) = file.syntax.fields.get(&pos) {
                        inspect(pos, "field", d.path.join("::"), points);
                    }
                }
                "enum" if held => {
                    for (point, suffix) in file.syntax.variants.get(&pos).into_iter().flatten() {
                        if let Some(points) = file.syntax.fields.get(point) {
                            inspect(*point, "field", format!("{subject}::{suffix}"), points);
                        }
                    }
                }
                "method" => {
                    owners.insert(pos, d.path.as_slice());
                }
                _ => {}
            }
        }
        for (pos, method) in &file.syntax.methods {
            let returns_owner = method.returns_self
                || method.result.is_some_and(|p| {
                    file.names.get(&p).into_iter().flatten().any(|r| {
                        r.certainty == Certainty::Exact
                            && crate::sources::paths(r).any(|t| t == *subject)
                    })
                });
            let kind = match (held, method.receiver, returns_owner) {
                (true, false, true) => "constructor",
                (false, true, _) => "method",
                _ => continue,
            };
            for (point, points) in &method.args {
                // Trait implementations are represented by owned references.
                // Require a matching active owner even in that case.
                if let Some(owner) = owners
                    .get(pos)
                    .or_else(|| points.iter().find_map(|p| file.owners.get(p)))
                    && belongs_to(owner, subject)
                    && owner.len() == subject.split("::").count() + 1
                {
                    inspect(*point, kind, owner.join("::"), points);
                }
            }
        }
    }
}
