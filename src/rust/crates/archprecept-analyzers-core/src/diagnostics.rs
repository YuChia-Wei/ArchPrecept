use crate::{
    Check, Finding, Policy,
    sources::{Sources, Usage, belongs_to},
};
use archrules::{Crate, core::Certainty};
use std::path::Path;

pub(super) fn evaluate(
    root: &Path,
    code: &Crate,
    policy: &Policy,
    checks: &mut [Check],
) -> Result<(), String> {
    let subjects = checks.iter().map(|c| c.subject.as_str()).collect();
    let sources = Sources::load(root, code, &subjects)?;
    for check in checks {
        match check.diagnostic.as_str() {
            "APDDD1003" | "APDDD1008" => references(check, &sources, false),
            "APDDD1029" => references(check, &sources, true),
            "APDDD1030" | "APDDD1031" => clocks(check, &sources),
            "APDDD1001" | "APDDD1018" | "APDDD1019" | "APDDD1020" | "APDDD1025" | "APDDD1026"
            | "APDDD1032" => crate::model::evaluate(check, &sources, policy),
            id => return Err(format!("no Rust check for {id}")),
        }
    }
    Ok(())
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
            let returns_owner = crate::model::constructor(method, file, subject);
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

impl Check {
    pub(crate) fn record(
        &mut self,
        file: &str,
        (line, column): crate::syntax::Point,
        kind: &str,
        target: String,
        candidate: bool,
    ) {
        self.findings.push(Finding {
            file: file.replace('\\', "/"),
            line,
            column,
            kind: kind.into(),
            target,
            candidate,
        });
    }
}
