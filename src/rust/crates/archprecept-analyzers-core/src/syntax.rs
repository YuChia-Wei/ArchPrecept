//! Only parse files that archrules identified as relevant. Its expr paths do
//! not distinguish a reference to a function from a call to that function.
use crate::Finding;
use std::collections::{BTreeMap, BTreeSet};
use std::path::Path;
use syn::{
    Expr, ExprCall, ImplItemFn,
    visit::{self, Visit},
};

#[derive(Default)]
pub(super) struct Syntax(BTreeMap<String, Positions>);

#[derive(Default)]
pub(super) struct Positions {
    pub calls: BTreeSet<(u32, u32)>,
    pub methods: BTreeSet<(u32, u32)>,
}

impl Syntax {
    pub fn positions(&mut self, root: &Path, hit: &Finding) -> Result<&Positions, String> {
        use std::collections::btree_map::Entry;
        Ok(match self.0.entry(hit.file.clone()) {
            Entry::Occupied(entry) => entry.into_mut(),
            Entry::Vacant(entry) => {
                let path = root.join(&hit.file);
                let text = std::fs::read_to_string(&path)
                    .map_err(|e| format!("{}: {e}", path.display()))?;
                let file =
                    syn::parse_file(&text).map_err(|e| format!("{}: {e}", path.display()))?;
                let mut positions = Positions::default();
                positions.visit_file(&file);
                entry.insert(positions)
            }
        })
    }
}

fn position(span: proc_macro2::Span) -> (u32, u32) {
    let start = span.start();
    (start.line as u32, start.column as u32 + 1)
}

impl<'ast> Visit<'ast> for Positions {
    fn visit_expr_call(&mut self, call: &'ast ExprCall) {
        let mut callee = &*call.func;
        while let Expr::Paren(group) = callee {
            callee = &group.expr;
        }
        if let Expr::Path(path) = callee
            && let Some(first) = path.path.segments.first()
        {
            self.calls.insert(position(first.ident.span()));
        }
        visit::visit_expr_call(self, call);
    }

    fn visit_impl_item_fn(&mut self, method: &'ast ImplItemFn) {
        if method.sig.receiver().is_some() {
            self.methods.insert(position(method.sig.ident.span()));
        }
        visit::visit_impl_item_fn(self, method);
    }
}
