//! Rules which depend on the location and owner of a write.
use crate::{
    Check, Policy,
    effects::Receiver,
    sources::{Sources, Usage, belongs_to, paths},
};
use archrules::core::Certainty;

pub fn evaluate(check: &mut Check, sources: &Sources<'_>, policy: &Policy) {
    match check.diagnostic.as_str() {
        "APDDD1009" => state(check, sources, policy),
        "APDDD1013" => projection(check, sources, policy),
        "APDDD1027" => external(check, sources),
        "APDDD1028" => initializers(check, sources, policy),
        _ => unreachable!(),
    }
}

fn state(check: &mut Check, sources: &Sources<'_>, policy: &Policy) {
    for op in sources.operations(&check.subject) {
        let m = op.method;
        let file = &sources.files[op.file];
        if !m.receiver {
            continue;
        }
        let transition = m.name == "when"
            && m.args.len() == 1
            && m.trait_point.is_some_and(|point| {
                file.names.get(&point).into_iter().flatten().any(|r| {
                    r.certainty == Certainty::Exact
                        && paths(r).any(|path| {
                            path == "archprecept_contracts_domain_event_sourcing::EventState"
                                || policy
                                    .roles
                                    .get("event-state")
                                    .is_some_and(|v| v.contains(&path))
                        })
                })
            });
        if transition {
            continue;
        }
        for (point, field) in &m.effects.state {
            check.record(
                op.file,
                *point,
                "state-write",
                format!("{}::{field}", check.subject),
                false,
            );
        }
    }
}

fn projection(check: &mut Check, sources: &Sources<'_>, policy: &Policy) {
    let targets = sources.targets(&check.targets, Usage::Direct);
    for op in sources.operations(&check.subject) {
        for (pos, object, method) in &op.method.effects.calls {
            let context_only = matches!(method.as_str(), "save_changes" | "save_changes_async");
            if !context_only
                && !matches!(method.as_str(), "add" | "add_async" | "update" | "remove")
            {
                continue;
            }
            let (file, point) = match object {
                Receiver::Parameter(p) => (&sources.files[op.file], *p),
                Receiver::Field(name) => {
                    let member = format!("{}::{name}", check.subject);
                    let Some(d) = sources
                        .declarations
                        .iter()
                        .find(|d| d.kind == "field" && d.path.join("::") == member)
                    else {
                        continue;
                    };
                    (&sources.files[d.file.as_str()], (d.line, d.column))
                }
            };
            let Some(ty) = file.syntax.direct_types.get(&point) else {
                continue;
            };
            for (target, candidate) in targets.at(file, &[*ty]) {
                if context_only
                    && !policy
                        .roles
                        .get("db-context")
                        .is_some_and(|v| v.iter().any(|t| t == target))
                {
                    continue;
                }
                let member = format!("{target}::{method}");
                if sources
                    .declarations
                    .iter()
                    .any(|d| d.kind == "method" && d.path.join("::") == member)
                {
                    check.record(op.file, *pos, "persistence-write", member, candidate);
                }
            }
        }
    }
}

fn external(check: &mut Check, sources: &Sources<'_>) {
    let targets = sources.targets(std::slice::from_ref(&check.subject), Usage::Direct);
    for d in &sources.declarations {
        if !matches!(d.kind.as_str(), "method" | "fn") || belongs_to(&d.path, &check.subject) {
            continue;
        }
        let file = &sources.files[d.file.as_str()];
        let Some(m) = file.syntax.methods.get(&(d.line, d.column)) else {
            continue;
        };
        for (pos, arg, name) in &m.effects.external {
            if let Some(point) = file.syntax.direct_types.get(arg)
                && let Some(candidate) = targets.evidence(file, &[*point])
            {
                check.record(
                    &d.file,
                    *pos,
                    "external-write",
                    format!("{}::{name}", check.subject),
                    candidate,
                );
            }
        }
    }
}

fn initializers(check: &mut Check, sources: &Sources<'_>, policy: &Policy) {
    let targets = sources.targets(std::slice::from_ref(&check.subject), Usage::Direct);
    for (fact, r) in &sources.references {
        let pos = (fact.line, fact.column);
        if r.kind != "expr"
            || !sources.files[fact.file.as_str()]
                .syntax
                .initializers
                .contains(&pos)
            || targets.find(r).is_none()
        {
            continue;
        }
        let Some(owner) = &fact.item else { continue };
        if belongs_to(owner, &check.subject)
            || ["repository", "persistence-mapper"].iter().any(|role| {
                policy
                    .roles
                    .get(*role)
                    .into_iter()
                    .flatten()
                    .any(|p| belongs_to(owner, p))
            })
        {
            continue;
        }
        check.record(
            &fact.file,
            pos,
            "initializer",
            check.subject.clone(),
            r.certainty == Certainty::Candidate,
        );
    }
}
