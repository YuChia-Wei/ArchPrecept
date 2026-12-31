//! Declaration-based checks. Match active archrules declarations to their
//! Rust signatures so that local variables, return values and stored state
//! are not interchangeable evidence.
use crate::{
    Check, Policy,
    sources::{File, Sources, Usage, belongs_to},
    syntax::Method,
};
use archrules::core::Certainty;

pub fn evaluate(check: &mut Check, sources: &Sources<'_>, policy: &Policy) {
    let subject = check.subject.clone();
    let targets = sources.targets(
        &check.targets,
        if check.diagnostic == "APDDD1020" {
            Usage::Direct
        } else {
            Usage::Type
        },
    );
    let public = sources.declarations.iter().any(|d| {
        d.path.join("::") == subject && d.relations.iter().any(|r| r.relation == "exported")
    });
    let role = |name: &str| {
        policy
            .roles
            .get(name)
            .is_some_and(|paths| paths.contains(&subject))
    };
    let entities = if check.diagnostic == "APDDD1001" && role("query-repository") {
        let names: Vec<_> = ["aggregate", "entity"]
            .iter()
            .flat_map(|name| policy.roles.get(*name).into_iter().flatten().cloned())
            .collect();
        Some(sources.targets(&names, Usage::Type))
    } else {
        None
    };
    let id = check.diagnostic.clone();
    for d in sources
        .declarations
        .iter()
        .filter(|d| belongs_to(&d.path, &subject))
    {
        let file = &sources.files[d.file.as_str()];
        let pos = (d.line, d.column);
        let syntax = &file.syntax;
        let method = syntax.methods.get(&pos);
        let exposed = public && d.visibility == "pub";
        let field = d.kind == "field";
        let mut report = |kind: &str, candidate: bool| {
            check.record(&d.file, pos, kind, d.path.join("::"), candidate)
        };
        match id.as_str() {
            "APDDD1001" if d.kind == "method" && d.visibility == "pub" => {
                if role("aggregate-repository")
                    && !matches!(d.name.as_str(), "find_by_id" | "save")
                    && !method.is_some_and(|m| constructor(m, file, &subject))
                {
                    report("aggregate-operation", false);
                } else if let Some(entities) = &entities {
                    if write_name(&d.name) {
                        report("query-write", false);
                    } else if let Some(m) = method
                        && let Some(candidate) = entities.evidence(file, &m.output)
                    {
                        report("query-entity", candidate);
                    }
                }
            }
            "APDDD1018" => {
                if exposed && (field || method.is_some_and(|m| m.exposes_borrow)) {
                    report("mutable-state", false);
                } else if field
                    && syntax.fields.get(&pos).is_some_and(|points| {
                        points.iter().any(|p| {
                            file.names.get(p).into_iter().flatten().any(|r| {
                                r.certainty == Certainty::Exact
                                    && matches!(
                                        r.target.join("::").as_str(),
                                        "std::cell::Cell"
                                            | "core::cell::Cell"
                                            | "std::cell::RefCell"
                                            | "core::cell::RefCell"
                                            | "std::sync::Mutex"
                                            | "std::sync::RwLock"
                                    )
                            })
                        })
                    })
                {
                    report("interior-mutability", false);
                }
            }
            "APDDD1019" => {
                if field
                    && let Some(points) = syntax.fields.get(&pos)
                    && let Some(candidate) = targets.evidence(file, points)
                {
                    report("entity-field", candidate);
                }
                if d.kind == "enum" {
                    for (point, suffix) in syntax.variants.get(&pos).into_iter().flatten() {
                        if let Some(points) = syntax.fields.get(point)
                            && let Some(candidate) = targets.evidence(file, points)
                        {
                            check.record(
                                &d.file,
                                *point,
                                "entity-field",
                                format!("{subject}::{suffix}"),
                                candidate,
                            );
                        }
                    }
                }
            }
            "APDDD1020" if exposed => {
                let mut points = Vec::new();
                if field {
                    points.push(pos);
                }
                if let Some(m) = method
                    && !constructor(m, file, &subject)
                {
                    points.push(pos);
                    points.extend(m.args.iter().map(|(p, _)| *p));
                }
                let direct: Vec<_> = points
                    .iter()
                    .filter_map(|p| syntax.direct_types.get(p).copied())
                    .collect();
                if let Some(candidate) = targets.evidence(file, &direct) {
                    report("public-persistence-type", candidate);
                }
            }
            "APDDD1025" if exposed && field => report("writable-field", false),
            "APDDD1026"
                if exposed
                    && (field || method.is_some_and(|m| m.exposes_borrow))
                    && syntax.collections.contains(&pos) =>
            {
                report("mutable-collection", false);
            }
            _ => {}
        }
    }
    if id == "APDDD1032" {
        for op in sources.operations(&subject) {
            if op.method.asynchronous {
                check.record(
                    op.file,
                    op.pos,
                    "async",
                    format!("{subject}::{}", op.method.name),
                    false,
                );
            }
        }
        for (fact, r) in &sources.references {
            if !fact
                .item
                .as_ref()
                .is_some_and(|item| belongs_to(item, &subject))
            {
                continue;
            }
            let syntax = &sources.files[fact.file.as_str()].syntax;
            let point = (fact.line, fact.column);
            if (matches!(r.kind.as_str(), "type" | "bound")
                || r.kind == "expr" && syntax.calls.contains(&point))
                && let Some(target) = targets.find(r)
            {
                check.record(
                    &fact.file,
                    point,
                    "io",
                    target.to_owned(),
                    r.certainty == Certainty::Candidate,
                );
            }
        }
    }
}

fn write_name(name: &str) -> bool {
    matches!(
        name.split('_').next(),
        Some(
            "save"
                | "add"
                | "create"
                | "insert"
                | "update"
                | "delete"
                | "remove"
                | "upsert"
                | "persist"
                | "purge"
        )
    )
}

pub fn constructor(method: &Method, file: &File<'_>, subject: &str) -> bool {
    !method.receiver
        && (method.returns_self
            || method.result.is_some_and(|point| {
                file.names.get(&point).into_iter().flatten().any(|r| {
                    r.certainty == Certainty::Exact
                        && crate::sources::paths(r).any(|path| path == subject)
                })
            }))
}
