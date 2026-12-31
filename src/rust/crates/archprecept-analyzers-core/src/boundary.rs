//! Application and delivery checks with explicit role mappings.
use crate::{
    Check, Policy,
    model::constructor,
    sources::{Sources, Targets, Usage, belongs_to, paths},
};
use archrules::core::Certainty;
use std::collections::BTreeSet;

fn has_role(policy: &Policy, role: &str, name: &str) -> bool {
    policy
        .roles
        .get(role)
        .is_some_and(|names| names.iter().any(|n| n == name))
}

pub fn evaluate(check: &mut Check, sources: &Sources<'_>, policy: &Policy) {
    let id = check.diagnostic.clone();
    let targets = sources.targets(&check.targets, Usage::Type);
    match id.as_str() {
        "APDDD1006" | "APDDD1012" | "APDDD1023" => construction(check, sources, &targets),
        "APDDD1011" => mixed(check, sources, policy, &targets),
        "APDDD1015" => use_case(check, sources, policy),
        _ => dependencies(check, sources, policy, &targets),
    }
}

fn construction(check: &mut Check, sources: &Sources<'_>, targets: &Targets) {
    for (fact, r) in &sources.references {
        if r.kind != "expr"
            || !fact
                .item
                .as_ref()
                .is_some_and(|item| belongs_to(item, &check.subject))
        {
            continue;
        }
        let pos = (fact.line, fact.column);
        let syntax = &sources.files[fact.file.as_str()].syntax;
        let call = syntax.calls.contains(&pos);
        let target = if let Some(ty) = targets.find(r) {
            // A tuple struct path can be a function value. Only a call,
            // literal or actual unit struct is a construction here.
            let unit = paths(r).any(|path| {
                sources.declarations.iter().any(|d| {
                    d.kind == "struct"
                        && d.path.join("::") == path
                        && sources
                            .files
                            .get(d.file.as_str())
                            .is_some_and(|f| f.syntax.units.contains(&(d.line, d.column)))
                })
            });
            (call || syntax.literals.contains(&pos) || unit).then_some(ty)
        } else if call
            && paths(r).any(|path| {
                let Some((ty, "new")) = path.rsplit_once("::") else {
                    return false;
                };
                sources.declarations.iter().any(|d| {
                    d.kind == "method"
                        && d.path.join("::") == path
                        && sources.files.get(d.file.as_str()).is_some_and(|file| {
                            file.syntax
                                .methods
                                .get(&(d.line, d.column))
                                .is_some_and(|m| constructor(m, file, ty))
                        })
                })
            })
        {
            targets.associated(r)
        } else {
            None
        };
        if let Some(target) = target {
            check.record(
                &fact.file,
                pos,
                "construction",
                target.into(),
                r.certainty == Certainty::Candidate,
            );
        }
    }
}

fn mixed(check: &mut Check, sources: &Sources<'_>, policy: &Policy, targets: &Targets) {
    let mut command = false;
    let mut query = false;
    let mut candidate = false;
    for op in sources.operations(&check.subject) {
        if !matches!(op.method.name.as_str(), "handle" | "handle_async") {
            continue;
        }
        if let Some((_, points)) = op.method.args.first() {
            for (target, uncertain) in targets.at(&sources.files[op.file], points) {
                command |= has_role(policy, "command", target);
                query |= has_role(policy, "query", target);
                candidate |= uncertain;
            }
        }
    }
    if command && query {
        owner_finding(check, sources, "mixed-handler", candidate);
    }
}

fn owner_finding(check: &mut Check, sources: &Sources<'_>, kind: &str, candidate: bool) {
    if let Some(d) = sources
        .declarations
        .iter()
        .find(|d| d.path.join("::") == check.subject)
    {
        check.record(
            &d.file,
            (d.line, d.column),
            kind,
            check.subject.clone(),
            candidate,
        );
    }
}

fn use_case(check: &mut Check, sources: &Sources<'_>, policy: &Policy) {
    let transport = sources.targets(
        policy.roles.get("transport").map_or(&[], Vec::as_slice),
        Usage::Type,
    );
    let is_trait = sources
        .declarations
        .iter()
        .any(|d| d.path.join("::") == check.subject && d.kind == "trait");
    let mut execute = 0;
    for op in sources.operations(&check.subject) {
        let m = op.method;
        if !op.public {
            continue;
        }
        let name = format!("{}::{}", check.subject, m.name);
        if m.name == "execute" {
            execute += 1;
            let mut points = m.output.clone();
            for (_, args) in &m.args {
                points.extend(args);
            }
            if !m.receiver || m.generic || m.args.len() > 1 {
                check.record(op.file, op.pos, "signature", name, false);
            } else if let Some(candidate) = transport.evidence(&sources.files[op.file], &points) {
                check.record(op.file, op.pos, "transport", name, candidate);
            }
        } else if is_trait || matches!(m.name.as_str(), "handle" | "handle_async") {
            check.record(op.file, op.pos, "extra-entry", name, false);
        }
    }
    match execute {
        0 => owner_finding(check, sources, "missing-operation", false),
        1 => {}
        _ => owner_finding(check, sources, "multiple-operations", false),
    }
}

fn dependencies(check: &mut Check, sources: &Sources<'_>, policy: &Policy, targets: &Targets) {
    let id = check.diagnostic.clone();
    let subject = check.subject.clone();
    let dispatch = id == "APDDD1017";
    let entry = matches!(id.as_str(), "APDDD1014" | "APDDD1024");
    let mut cases = BTreeSet::new();
    let mut uncertain = false;
    let mut inspect = |name: &str, point, kind: &str, points: &[_]| {
        for (target, candidate) in targets.at(&sources.files[name], points) {
            if id == "APDDD1016" && target == subject {
                continue;
            }
            if dispatch && has_role(policy, "use-case", target) {
                cases.insert(target);
                uncertain |= candidate;
                if !has_role(policy, "repository", target)
                    && !has_role(policy, "domain-service", target)
                {
                    continue;
                }
            }
            check.record(name, point, kind, target.to_string(), candidate);
        }
    };
    if !entry {
        for d in sources
            .declarations
            .iter()
            .filter(|d| d.kind == "field" && belongs_to(&d.path, &subject))
        {
            let pos = (d.line, d.column);
            if let Some(points) = sources.files[d.file.as_str()].syntax.fields.get(&pos) {
                inspect(&d.file, pos, "field", points);
            }
        }
    }
    for op in sources.operations(&subject) {
        if entry && !constructor(op.method, &sources.files[op.file], &subject) {
            continue;
        }
        for (pos, points) in &op.method.args {
            inspect(
                op.file,
                *pos,
                if entry { "constructor" } else { "parameter" },
                points,
            );
        }
    }
    if dispatch && (uncertain || cases.len() != 1) {
        owner_finding(check, sources, "use-case-count", uncertain);
    }
}
