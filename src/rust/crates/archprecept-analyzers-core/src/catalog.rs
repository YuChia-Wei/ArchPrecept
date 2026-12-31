use crate::{Check, Policy};
use roxmltree::{Document, Node};
use std::collections::BTreeSet;

const CATALOG: &str = include_str!("../../../../../rules/catalog.xml");
const BINDINGS: &str = include_str!("../../../../../rules/rust/bindings.xml");

fn attribute<'a>(node: Node<'a, '_>, name: &str) -> Result<&'a str, String> {
    node.attribute(name)
        .ok_or_else(|| format!("missing {name} in {}", node.tag_name().name()))
}

/// Select subjects from the shared roles and targets from the Rust bindings.
/// A rule with no explicitly mapped subject or target did not run.
pub(super) fn select(policy: &Policy) -> Result<Vec<Check>, String> {
    let catalog = Document::parse(CATALOG).map_err(|e| e.to_string())?;
    let bindings = Document::parse(BINDINGS).map_err(|e| e.to_string())?;
    let mut checks = Vec::new();
    let mut seen = BTreeSet::new();
    for id in &policy.rules {
        if !seen.insert(id) {
            return Err(format!("duplicate rule: {id}"));
        }
        let matches = |node: &Node<'_, '_>| node.attribute("diagnostic") == Some(id.as_str());
        let rule = catalog
            .root_element()
            .children()
            .find(matches)
            .ok_or_else(|| format!("unknown diagnostic: {id}"))?;
        let binding = bindings
            .root_element()
            .children()
            .find(matches)
            .ok_or_else(|| format!("{id} has no Rust implementation"))?;
        let role = |name: &str| policy.roles.get(name).into_iter().flatten().cloned();
        let subjects: BTreeSet<_> = attribute(rule, "roles")?
            .split(',')
            .flat_map(role)
            .collect();
        if subjects.is_empty() {
            return Err(format!(
                "{id} needs at least one subject role: {}",
                attribute(rule, "roles")?
            ));
        }
        let mut targets = BTreeSet::new();
        for node in binding.children().filter(Node::is_element) {
            let value = node.text().unwrap_or_default().trim();
            if node.has_tag_name("TargetRole") {
                targets.extend(role(value));
            } else if node.has_tag_name("Target") {
                targets.insert(value.to_owned());
            }
        }
        if targets.is_empty() {
            return Err(format!("{id} needs at least one mapped target"));
        }
        for subject in subjects {
            checks.push(Check {
                diagnostic: id.clone(),
                rule_id: Some(attribute(rule, "id")?.into()),
                severity: attribute(rule, "severity")?.into(),
                mechanism: attribute(binding, "mechanism")?.into(),
                coverage: attribute(binding, "coverage")?.into(),
                message: attribute(binding, "message")?.into(),
                subject,
                targets: targets.iter().cloned().collect(),
                findings: Vec::new(),
            });
        }
    }
    Ok(checks)
}
