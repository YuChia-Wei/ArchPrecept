use crate::{Check, Policy, Skipped, roles::Roles};
use roxmltree::{Document, Node};
use std::collections::BTreeSet;

const CATALOG: &str = include_str!(concat!(env!("ARCHPRECEPT_RULES"), "/catalog.xml"));
const BINDINGS: &str = include_str!(concat!(env!("ARCHPRECEPT_RULES"), "/rust/bindings.xml"));

fn attribute<'a>(node: Node<'a, '_>, name: &str) -> Result<&'a str, String> {
    node.attribute(name)
        .ok_or_else(|| format!("missing {name} in {}", node.tag_name().name()))
}

/// Explicit rules apply to selected roles. Defaults apply only to the types
/// implementing an official contract, independently of other explicit rules.
pub(super) fn select(
    policy: &Policy,
    official: &Roles,
) -> Result<(Vec<Check>, Vec<Skipped>), String> {
    let catalog = Document::parse(CATALOG).map_err(|e| e.to_string())?;
    let bindings = Document::parse(BINDINGS).map_err(|e| e.to_string())?;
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
    for binding in bindings.root_element().children().filter(Node::is_element) {
        let id = attribute(binding, "diagnostic")?;
        let rule = catalog
            .root_element()
            .children()
            .find(|n| n.attribute("diagnostic") == Some(id))
            .ok_or_else(|| format!("unknown diagnostic: {id}"))?;
        let explicit = policy.rules.iter().any(|s| s == id);
        let roles = if explicit { &policy.roles } else { official };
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
        if id == "APDDD1011"
            && !(policy.roles.contains_key("command") && policy.roles.contains_key("query"))
        {
            return Err(format!("{id} needs both command and query targets"));
        }
        if id == "APDDD1017" && !policy.roles.contains_key("use-case") {
            return Err(format!("{id} needs at least one known use-case"));
        }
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
        } else if needs_target && targets.is_empty() {
            if explicit {
                return Err(format!("{id} needs at least one mapped target"));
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
