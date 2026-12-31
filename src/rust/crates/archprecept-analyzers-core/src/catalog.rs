use crate::{Check, Policy, Skipped, roles::Roles};
use roxmltree::{Document, Node};
use std::collections::BTreeSet;

const CATALOG: &str = include_str!(concat!(env!("ARCHPRECEPT_RULES"), "/catalog.xml"));
const BINDINGS: &str = include_str!(concat!(env!("ARCHPRECEPT_RULES"), "/rust/bindings.xml"));

fn attribute<'a>(node: Node<'a, '_>, name: &str) -> Result<&'a str, String> {
    node.attribute(name)
        .ok_or_else(|| format!("missing {name} in {}", node.tag_name().name()))
}

/// Explicit rules and profiles apply to mapped subjects. Official contract
/// subjects retain their defaults even when unrelated rules are selected.
pub(super) fn select(
    policy: &Policy,
    official: &Roles,
) -> Result<(Vec<Check>, Vec<Skipped>), String> {
    let catalog = Document::parse(CATALOG).map_err(|e| e.to_string())?;
    let bindings = Document::parse(BINDINGS).map_err(|e| e.to_string())?;
    let known: BTreeSet<_> = catalog
        .root_element()
        .children()
        .filter_map(|rule| rule.attribute("profiles"))
        .flat_map(|list| list.split(','))
        .collect();
    let profiles: BTreeSet<&str> = policy.profiles.iter().map(String::as_str).collect();
    if profiles.len() != policy.profiles.len() || !profiles.is_subset(&known) {
        return Err("profiles must be distinct names from the catalog".into());
    }
    let mut checks = Vec::new();
    let mut skipped = Vec::new();
    for (id, severity) in &policy.severity {
        if !matches!(severity.as_str(), "Error" | "Warning" | "Info")
            || !bindings
                .root_element()
                .children()
                .any(|n| n.attribute("diagnostic") == Some(id.as_str()))
        {
            return Err(format!("unsupported severity override: {id} = {severity}"));
        }
    }
    let mut seen = BTreeSet::new();
    for id in policy.rules.iter().chain(&policy.disabled_rules) {
        if !seen.insert(id) {
            return Err(format!("duplicate or conflicting rule: {id}"));
        }
        if !bindings
            .root_element()
            .children()
            .any(|n| n.attribute("diagnostic") == Some(id.as_str()))
        {
            return Err(format!("{id} has no Rust implementation"));
        }
    }
    for rule in catalog.root_element().children().filter(Node::is_element) {
        let id = attribute(rule, "diagnostic")?;
        let explicit = policy.rules.iter().any(|s| s == id);
        let by_profile = attribute(rule, "profiles")?
            .split(',')
            .any(|p| profiles.contains(p));
        let roles = if explicit || by_profile {
            &policy.roles
        } else {
            official
        };
        let applies = attribute(rule, "roles")?;
        let subjects: BTreeSet<_> = applies
            .split(',')
            .flat_map(|role| roles.get(role).into_iter().flatten())
            .collect();
        if subjects.is_empty() {
            if explicit {
                return Err(format!("{id} needs at least one subject role: {applies}"));
            }
            continue;
        }
        let Some(binding) = bindings
            .root_element()
            .children()
            .find(|n| n.attribute("diagnostic") == Some(id))
        else {
            if by_profile {
                for subject in subjects {
                    skipped.push(Skipped {
                        diagnostic: id.into(),
                        subject: subject.clone(),
                        reason: "not-implemented",
                    });
                }
            }
            continue;
        };
        let incomplete_roles = match id {
            "APDDD1011" => {
                !policy.roles.contains_key("command") || !policy.roles.contains_key("query")
            }
            "APDDD1017" => !policy.roles.contains_key("use-case"),
            _ => false,
        };
        let mut targets = BTreeSet::new();
        let mut needs_target = false;
        for node in binding.children().filter(Node::is_element) {
            let value = node.text().unwrap_or_default().trim();
            if node.has_tag_name("TargetRole") {
                targets.extend(policy.roles.get(value).into_iter().flatten().cloned());
                needs_target = true;
            } else if node.has_tag_name("Target") {
                targets.insert(value.to_owned());
            }
        }
        let omitted = if policy.disabled_rules.iter().any(|s| s == id) {
            Some("disabled")
        } else if incomplete_roles || (needs_target && targets.is_empty()) {
            if explicit {
                return Err(format!("{id} needs the corresponding target roles"));
            }
            Some("no-mapped-target")
        } else {
            None
        };
        for subject in subjects {
            if let Some(reason) = omitted {
                skipped.push(Skipped {
                    diagnostic: id.into(),
                    subject: subject.clone(),
                    reason,
                });
                continue;
            }
            checks.push(Check {
                diagnostic: id.into(),
                activation: if explicit {
                    "configuration"
                } else if by_profile {
                    "profile"
                } else {
                    "contract"
                },
                rule_id: Some(attribute(rule, "id")?.into()),
                severity: policy
                    .severity
                    .get(id)
                    .map_or(attribute(rule, "severity")?, String::as_str)
                    .into(),
                title: attribute(rule, "title")?.into(),
                category: attribute(rule, "kind")?.into(),
                document: Some(attribute(rule, "document")?.into()),
                mechanism: attribute(binding, "mechanism")?.into(),
                coverage: attribute(binding, "coverage")?.into(),
                message: attribute(binding, "message")?.into(),
                subject: subject.clone(),
                targets: targets.iter().cloned().collect(),
                findings: Vec::new(),
            });
        }
    }
    Ok((checks, skipped))
}
