//! Some glob imports are resolved before the exporting module in source
//! order. Use the declaration's exported paths only when the origin is unique.
use crate::{Finding, sources::belongs_to};
use archrules::{
    Crate, TAG_TEST,
    core::{Certainty, What},
};
use std::collections::{BTreeMap, BTreeSet};

pub type Exports = BTreeMap<Vec<String>, Vec<String>>;

pub fn collect(code: &Crate) -> Exports {
    let mut originals = BTreeMap::new();
    for d in &code.facts().declarations {
        if d.tags.iter().any(|t| t == TAG_TEST)
            || !matches!(d.kind.as_str(), "struct" | "enum" | "trait" | "type" | "fn")
        {
            continue;
        }
        for path in std::iter::once(&d.path).chain(
            d.relations
                .iter()
                .filter(|r| r.relation == "exported")
                .map(|r| &r.target),
        ) {
            originals
                .entry(path)
                .or_insert_with(BTreeSet::new)
                .insert(&d.path);
        }
    }
    originals
        .into_iter()
        .filter_map(|(path, owners)| {
            let original = owners.first()?;
            (owners.len() == 1 && path != *original).then(|| (path.clone(), (*original).clone()))
        })
        .collect()
}

/// Preserve the upstream module result at a site it already diagnosed.
/// Supplement only direct references through an unambiguous export.
pub fn supplement(
    code: &Crate,
    exports: &Exports,
    from: &str,
    to: &str,
    findings: &mut Vec<Finding>,
) {
    if exports.is_empty() {
        return;
    }
    let seen: BTreeSet<_> = findings
        .iter()
        .map(|f| (f.file.clone(), f.line, f.column))
        .collect();
    for f in &code.facts().facts {
        let What::Reference(r) = &f.what else {
            continue;
        };
        if !belongs_to(&f.unit, from) || f.tags.iter().any(|t| t == TAG_TEST) {
            continue;
        }
        let Some(path) = exports.get(&r.target) else {
            continue;
        };
        if !belongs_to(path, to) {
            continue;
        }
        let file = f.file.replace('\\', "/");
        if seen.contains(&(file.clone(), f.line, f.column)) {
            continue;
        }
        findings.push(Finding {
            file,
            line: f.line,
            column: f.column,
            kind: r.kind.clone(),
            target: path.join("::"),
            candidate: r.certainty == Certainty::Candidate,
        });
    }
}
