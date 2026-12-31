//! Direct statements only. Keep receiver bindings local to a signature.
//! Do not infer through shadowing, arbitrary blocks, aliases of a value or macros.
use crate::syntax::{Point, at};
use std::collections::BTreeMap;
use syn::{BinOp, Block, Expr, FnArg, Pat, Signature, Stmt, spanned::Spanned};

#[derive(Default)]
pub struct Effects {
    pub state: Vec<(Point, String)>,
    pub external: Vec<(Point, Point, String)>,
    pub calls: Vec<(Point, Receiver, String)>,
}

pub enum Receiver {
    Parameter(Point),
    Field(String),
}

fn ident(expr: &Expr) -> Option<String> {
    let Expr::Path(path) = expr else {
        return None;
    };
    path.path.get_ident().map(ToString::to_string)
}

fn receiver(expr: &Expr, params: &BTreeMap<String, Point>) -> Option<Receiver> {
    if let Expr::Field(field) = expr
        && ident(&field.base).as_deref() == Some("self")
    {
        let syn::Member::Named(id) = &field.member else {
            return None;
        };
        Some(Receiver::Field(id.to_string()))
    } else {
        params.get(&ident(expr)?).copied().map(Receiver::Parameter)
    }
}

fn assignment(expr: &Expr) -> Option<&Expr> {
    match expr {
        Expr::Assign(a) if a.attrs.is_empty() => Some(&a.left),
        Expr::Binary(b)
            if b.attrs.is_empty()
                && matches!(
                    b.op,
                    BinOp::AddAssign(_)
                        | BinOp::SubAssign(_)
                        | BinOp::MulAssign(_)
                        | BinOp::DivAssign(_)
                        | BinOp::RemAssign(_)
                        | BinOp::BitXorAssign(_)
                        | BinOp::BitAndAssign(_)
                        | BinOp::BitOrAssign(_)
                        | BinOp::ShlAssign(_)
                        | BinOp::ShrAssign(_)
                ) =>
        {
            Some(&b.left)
        }
        _ => None,
    }
}

fn method_call(expr: &Expr) -> Option<&syn::ExprMethodCall> {
    match expr {
        Expr::MethodCall(m) if m.attrs.is_empty() => Some(m),
        Expr::Try(t) if t.attrs.is_empty() => method_call(&t.expr),
        Expr::Await(a) if a.attrs.is_empty() => method_call(&a.base),
        _ => None,
    }
}

pub fn collect(sig: &Signature, block: &Block) -> Effects {
    let mut effects = Effects::default();
    let mut params = BTreeMap::new();
    for arg in &sig.inputs {
        if let FnArg::Typed(arg) = arg
            && let Pat::Ident(p) = &*arg.pat
            && p.subpat.is_none()
        {
            params.insert(p.ident.to_string(), at(arg.pat.span()));
        }
    }
    for stmt in &block.stmts {
        let expr = match stmt {
            Stmt::Expr(expr, _) => expr,
            Stmt::Local(local) => {
                if let Pat::Ident(p) = &local.pat {
                    params.remove(&p.ident.to_string());
                } else {
                    // A destructuring pattern may replace more than one binding.
                    params.clear();
                }
                continue;
            }
            Stmt::Macro(_) => {
                params.clear();
                continue;
            }
            _ => continue,
        };
        if let Some(Expr::Field(field)) = assignment(expr)
            && let Some(base) = ident(&field.base)
        {
            let point = at(field.member.span());
            let name = match &field.member {
                syn::Member::Named(id) => id.to_string(),
                syn::Member::Unnamed(idx) => idx.index.to_string(),
            };
            if base == "self" {
                effects.state.push((point, name));
            } else if let Some(parameter) = params.get(&base) {
                effects.external.push((point, *parameter, name));
            }
        }
        if let Some(call) = method_call(expr)
            && let Some(object) = receiver(&call.receiver, &params)
        {
            effects
                .calls
                .push((at(call.method.span()), object, call.method.to_string()));
        }
    }
    effects
}
