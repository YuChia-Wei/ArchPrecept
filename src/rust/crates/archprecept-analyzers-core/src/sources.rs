//! Keep path identity and certainty from archrules. Join syntax by position
//! only after cfg and test filtering, including for aliases and generic bounds.
use crate::syntax::{self, Names, Point, Positions};
use archrules::{
    Crate, TAG_TEST,
    core::{Certainty, Declaration, Fact, Reference, What},
};
use std::collections::{BTreeMap, BTreeSet};
use std::path::Path;

#[derive(Default)]
pub struct File<'a> {
    pub names: Names<'a>,
    pub owners: BTreeMap<Point, &'a [String]>,
    pub syntax: Positions,
}

pub struct Sources<'a> {
    pub declarations: Vec<&'a Declaration>,
    pub files: BTreeMap<&'a str, File<'a>>,
    pub references: Vec<(&'a Fact, &'a Reference)>,
}

pub fn belongs_to(owner: &[String], subject: &str) -> bool {
    let mut parts = owner.iter();
    subject
        .split("::")
        .all(|name| parts.next().is_some_and(|part| part == name))
}

pub fn paths(r: &Reference) -> impl Iterator<Item = String> + '_ {
    std::iter::once(&r.target)
        .chain(r.aliases.iter())
        .map(|p| p.join("::"))
}

impl<'a> Sources<'a> {
    pub fn load(
        root: &Path,
        code: &'a Crate,
        subjects: &BTreeSet<&str>,
        external: bool,
    ) -> Result<Self, String> {
        let declarations: Vec<_> = code
            .facts()
            .declarations
            .iter()
            .filter(|d| !d.tags.iter().any(|tag| tag == TAG_TEST))
            .collect();
        let mut files = BTreeMap::new();
        for d in &declarations {
            if external || d.kind == "type" || subjects.iter().any(|s| belongs_to(&d.path, s)) {
                files.entry(d.file.as_str()).or_insert_with(File::default);
            }
        }
        // In a separate impl file a trait method can have reference facts
        // but no standalone method declaration.
        for fact in &code.facts().facts {
            if let Some(item) = &fact.item
                && !fact.tags.iter().any(|tag| tag == TAG_TEST)
                && (external || subjects.iter().any(|s| belongs_to(item, s)))
            {
                files.entry(fact.file.as_str()).or_default();
            }
        }
        let mut references = Vec::new();
        for fact in &code.facts().facts {
            if let What::Reference(r) = &fact.what
                && !fact.tags.iter().any(|tag| tag == TAG_TEST)
                && let Some(file) = files.get_mut(fact.file.as_str())
            {
                file.names
                    .entry((fact.line, fact.column))
                    .or_default()
                    .push(r);
                if let Some(owner) = &fact.item {
                    file.owners.insert((fact.line, fact.column), owner);
                }
                references.push((fact, r));
            }
        }
        for (name, file) in &mut files {
            let input =
                std::fs::read_to_string(root.join(name)).map_err(|e| format!("{name}: {e}"))?;
            file.syntax = syntax::parse(&input, &file.names).map_err(|e| format!("{name}: {e}"))?;
        }
        Ok(Self {
            declarations,
            files,
            references,
        })
    }

    /// Start from the configured paths. Follow local aliases and exact trait
    /// implementations to a fixed point. Cycles and multiple exports terminate.
    pub fn targets(&self, names: &[String], usage: Usage) -> Targets {
        let mut set = Targets(names.iter().map(|p| (p.clone(), p.clone())).collect());
        loop {
            let before = set.0.len();
            for d in &self.declarations {
                if d.kind == "type" {
                    let file = &self.files[d.file.as_str()];
                    let Some(alias) = file.syntax.aliases.get(&(d.line, d.column)) else {
                        continue;
                    };
                    for point in &alias.points {
                        for r in file
                            .names
                            .get(point)
                            .into_iter()
                            .flatten()
                            .filter(|r| r.certainty == Certainty::Exact)
                        {
                            for path in paths(r) {
                                match usage {
                                    Usage::Call if alias.direct => {
                                        for target in names {
                                            if let Some((_, method)) = target.rsplit_once("::")
                                                && let Some(source) =
                                                    set.0.get(&format!("{path}::{method}")).cloned()
                                            {
                                                set.0.insert(
                                                    format!("{}::{method}", d.path.join("::")),
                                                    source,
                                                );
                                            }
                                        }
                                    }
                                    Usage::Call => {}
                                    Usage::Direct if !alias.direct => {}
                                    _ => set.add(&d.path, &path),
                                }
                            }
                        }
                    }
                } else if !matches!(usage, Usage::Call) {
                    for relation in &d.relations {
                        if relation.relation == "implements" {
                            set.add(&d.path, &relation.target.join("::"));
                        }
                    }
                }
            }
            if set.0.len() == before {
                return set;
            }
        }
    }
}

#[derive(Clone, Copy)]
pub enum Usage {
    Type,
    Direct,
    Call,
}

pub struct Targets(BTreeMap<String, String>);

impl Targets {
    fn add(&mut self, path: &[String], depends_on: &str) {
        if let Some(target) = self.0.get(depends_on).cloned() {
            self.0.entry(path.join("::")).or_insert(target);
        }
    }

    pub fn find(&self, r: &Reference) -> Option<&str> {
        paths(r).find_map(|p| self.0.get(&p).map(String::as_str))
    }

    pub fn associated(&self, r: &Reference) -> Option<&str> {
        self.find(r).or_else(|| {
            paths(r).find_map(|path| {
                let (ty, _) = path.rsplit_once("::")?;
                self.0.get(ty).map(String::as_str)
            })
        })
    }

    pub fn qualified(&self, r: &Reference, method: &str) -> Option<&str> {
        paths(r).find_map(|path| self.0.get(&format!("{path}::{method}")).map(String::as_str))
    }

    /// Return whether the best matching path is a candidate.
    pub fn evidence(&self, file: &File<'_>, points: &[Point]) -> Option<bool> {
        points
            .iter()
            .flat_map(|p| file.names.get(p).into_iter().flatten())
            .filter(|r| self.find(r).is_some())
            .map(|r| r.certainty == Certainty::Candidate)
            .min()
    }
}

/// A method is either an active declaration or an explicit implementation
/// of an active trait. archrules exposes the latter through impl references.
pub struct Operation<'a> {
    pub file: &'a str,
    pub pos: Point,
    pub method: &'a syntax::Method,
    pub public: bool,
}

impl Sources<'_> {
    pub fn operations(&self, subject: &str) -> Vec<Operation<'_>> {
        let mut methods = Vec::new();
        for d in &self.declarations {
            if d.kind != "method" || !belongs_to(&d.path, subject) {
                continue;
            }
            let pos = (d.line, d.column);
            if let Some(method) = self.files[d.file.as_str()].syntax.methods.get(&pos) {
                methods.push(Operation {
                    file: &d.file,
                    pos,
                    method,
                    public: d.visibility == "pub",
                });
            }
        }
        for (&name, file) in &self.files {
            for (&pos, method) in &file.syntax.methods {
                if let Some(point) = method.trait_point
                    && let Some(owner) = file.owners.get(&point)
                    && owner.join("::") == subject
                {
                    methods.push(Operation {
                        file: name,
                        pos,
                        method,
                        public: true,
                    });
                }
            }
        }
        methods
    }
}

impl Targets {
    pub fn at<'s>(&'s self, file: &File<'_>, points: &[Point]) -> BTreeMap<&'s str, bool> {
        let mut found = BTreeMap::new();
        for r in points
            .iter()
            .flat_map(|p| file.names.get(p).into_iter().flatten())
        {
            if let Some(target) = self.find(r) {
                let candidate = r.certainty == Certainty::Candidate;
                found
                    .entry(target)
                    .and_modify(|v| *v &= candidate)
                    .or_insert(candidate);
            }
        }
        found
    }
}
