//! An official role requires an active, resolved impl and the corresponding
//! normal Cargo dependency of the package containing that impl.
use crate::{Policy, sources::paths};
use archrules::{
    Crate, TAG_TEST,
    core::{Certainty, Reference, What},
};
use serde::Deserialize;
use std::{
    collections::{BTreeMap, BTreeSet},
    path::{Path, PathBuf},
    process::Command,
};

pub type Roles = BTreeMap<String, Vec<String>>;

fn contract(path: &str) -> Option<&'static str> {
    Some(match path {
        "archprecept_contracts_domain::DomainEntity" => "entity",
        "archprecept_contracts_domain::AggregateRoot" => "aggregate",
        "archprecept_contracts_domain::ValueObject" => "value-object",
        "archprecept_contracts_domain_event_sourcing::EventState" => "event-sourced-aggregate",
        "archprecept_contracts_domain_event_sourcing::EventSourcedAggregate" => "aggregate",
        "archprecept_contracts_application::AggregateRepository" => "aggregate-repository",
        "archprecept_contracts_application::QueryRepository" => "query-repository",
        "archprecept_contracts_application::UseCase" => "use-case",
        "archprecept_contracts_application::DomainEventDispatcher" => "domain-event-dispatcher",
        "archprecept_contracts_application_messaging::IntegrationEventPublisher" => {
            "integration-event-publisher"
        }
        _ => return None,
    })
}

#[derive(Deserialize)]
struct Metadata {
    packages: Vec<Package>,
}
#[derive(Deserialize)]
struct Package {
    manifest_path: PathBuf,
    dependencies: Vec<Dependency>,
}
#[derive(Deserialize)]
struct Dependency {
    name: String,
    rename: Option<String>,
    kind: Option<String>,
}

impl Metadata {
    fn read(root: &Path) -> Result<Self, String> {
        // No dependency resolution, writes to Cargo.lock, fetching or builds.
        let result = Command::new("cargo")
            .current_dir(root)
            .args(["metadata", "--format-version=1", "--no-deps", "--frozen"])
            .output()
            .map_err(|e| format!("contract metadata: {e}"))?;
        if !result.status.success() {
            return Err(format!(
                "contract metadata: {}",
                String::from_utf8_lossy(&result.stderr)
            ));
        }
        let mut data: Self = serde_json::from_slice(&result.stdout)
            .map_err(|e| format!("contract metadata: {e}"))?;
        for p in &mut data.packages {
            p.manifest_path = p
                .manifest_path
                .canonicalize()
                .map_err(|e| format!("manifest: {e}"))?;
            p.manifest_path.pop();
        }
        Ok(data)
    }

    fn confirms(&self, file: &Path, reference: &Reference, krate: &str) -> bool {
        let Some(package) = self
            .packages
            .iter()
            .filter(|p| file.starts_with(&p.manifest_path))
            .max_by_key(|p| p.manifest_path.components().count())
        else {
            return false;
        };
        package.dependencies.iter().any(|dep| {
            dep.kind.is_none()
                && dep.name.replace('-', "_") == krate
                && reference.target.first().is_some_and(|name| {
                    *name == dep.rename.as_ref().unwrap_or(&dep.name).replace('-', "_")
                })
        })
    }
}

fn add(roles: &mut Roles, role: &str, subject: &str) {
    let values = roles.entry(role.into()).or_default();
    if !values.iter().any(|v| v == subject) {
        values.push(subject.into());
    }
}

pub fn resolve(root: &Path, code: &Crate, policy: &mut Policy) -> Result<Roles, String> {
    let declarations = &code.facts().declarations;
    for (role, paths) in &policy.roles {
        if paths.is_empty() || paths.iter().collect::<BTreeSet<_>>().len() != paths.len() {
            return Err(format!("expected distinct type paths for role: {role}"));
        }
        let kinds: &[&str] = match role.as_str() {
            "aggregate" | "entity" | "value-object" | "event-sourced-aggregate" => {
                &["struct", "enum"]
            }
            "event-state" => &["trait"],
            "mapper" | "persistence-mapper" => &["struct", "enum", "fn"],
            "controller" | "background-service" | "grpc-service" | "projection"
            | "dispatch-handler" => &["struct", "enum"],
            "command"
            | "query"
            | "transport"
            | "service-locator"
            | "domain-service"
            | "query-service"
            | "db-context"
            | "db-set"
            | "repository"
            | "aggregate-repository"
            | "query-repository"
            | "domain-event-dispatcher"
            | "integration-event-publisher"
            | "outbox-port"
            | "use-case"
            | "handler"
            | "clock"
            | "bus" => &["struct", "enum", "trait"],
            _ => return Err(format!("unknown role: {role}")),
        };
        for path in paths {
            let parts: Vec<_> = path.split("::").collect();
            let count = declarations
                .iter()
                .filter(|d| {
                    d.path == parts
                        && kinds.contains(&d.kind.as_str())
                        && !d.tags.iter().any(|t| t == TAG_TEST)
                })
                .count();
            if count != 1 {
                return Err(format!(
                    "{role} {path}: expected one declaration, found {count}"
                ));
            }
        }
    }

    let mut detected = Roles::new();
    let mut metadata = None;
    for fact in &code.facts().facts {
        let What::Reference(r) = &fact.what else {
            continue;
        };
        if r.kind != "impl"
            || r.certainty != Certainty::Exact
            || fact.tags.iter().any(|t| t == TAG_TEST)
        {
            continue;
        }
        let Some(item) = &fact.item else { continue };
        for path in paths(r) {
            let Some(role) = contract(&path) else {
                continue;
            };
            let Some((krate, _)) = path.split_once("::") else {
                continue;
            };
            if metadata.is_none() {
                metadata = Some(Metadata::read(root)?);
            }
            let file = root
                .join(&fact.file)
                .canonicalize()
                .map_err(|e| e.to_string())?;
            if metadata
                .as_ref()
                .is_some_and(|m| m.confirms(&file, r, krate))
                && declarations
                    .iter()
                    .any(|d| d.path == *item && matches!(d.kind.as_str(), "enum" | "struct"))
            {
                add(&mut detected, role, &item.join("::"));
            }
        }
    }
    for (role, subjects) in &detected {
        for s in subjects {
            add(&mut policy.roles, role, s);
        }
    }
    for roles in [&mut detected, &mut policy.roles] {
        for (child, parent) in [
            ("dispatch-handler", "handler"),
            ("event-sourced-aggregate", "aggregate"),
            ("aggregate-repository", "repository"),
            ("query-repository", "repository"),
        ] {
            if let Some(subjects) = roles.get(child).cloned() {
                for s in subjects {
                    add(roles, parent, &s);
                }
            }
        }
    }
    Ok(detected)
}
