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
    let mut subjects: std::collections::BTreeSet<_> =
        checks.iter().map(|c| c.subject.as_str()).collect();
    if checks.iter().any(|c| {
        matches!(
            c.diagnostic.as_str(),
            "APDDD1006" | "APDDD1012" | "APDDD1023"
        )
    }) {
        for names in policy.roles.values() {
            subjects.extend(names.iter().map(String::as_str));
        }
    }
    let external = checks
        .iter()
        .any(|c| matches!(c.diagnostic.as_str(), "APDDD1027" | "APDDD1028"));
    let sources = Sources::load(root, code, &subjects, external)?;
    for check in checks {
        match check.diagnostic.as_str() {
            "APDDD1009" | "APDDD1013" | "APDDD1027" | "APDDD1028" => {
                crate::mutation::evaluate(check, &sources, policy)
            }
            "APDDD1006" | "APDDD1010" | "APDDD1011" | "APDDD1012" | "APDDD1014" | "APDDD1015"
            | "APDDD1016" | "APDDD1017" | "APDDD1023" | "APDDD1024" => {
                crate::boundary::evaluate(check, &sources, policy)
            }
            "APDDD1003" | "APDDD1008" | "APDDD1005" | "APDDD1022" => {
                references(check, &sources, false)
            }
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
                _ => {}
            }
        }
    }
    let subject = check.subject.clone();
    for op in sources.operations(&subject) {
        let file = &sources.files[op.file];
        let kind = match (
            held,
            op.method.receiver,
            crate::model::constructor(op.method, file, &subject),
        ) {
            (true, false, true) => "constructor",
            (false, true, _) => "method",
            _ => continue,
        };
        for (point, points) in &op.method.args {
            if let Some(candidate) = targets.evidence(file, points) {
                check.record(
                    op.file,
                    *point,
                    kind,
                    format!("{subject}::{}", op.method.name),
                    candidate,
                );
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
