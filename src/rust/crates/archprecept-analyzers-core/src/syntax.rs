//! Locations needed in addition to archrules' resolved paths. Only join
//! syntax to active declarations/references at the same file and position.
use archrules::core::Reference;
use std::collections::{BTreeMap, BTreeSet};
use syn::{
    Expr, ExprCall, FnArg, Generics, ImplItemFn, ItemEnum, ItemImpl, ItemStruct, ItemType,
    PathArguments, ReturnType, Token, Type, TypeParamBound, WherePredicate,
    punctuated::Punctuated,
    spanned::Spanned,
    visit::{self, Visit},
};

pub type Point = (u32, u32);
pub type Names<'a> = BTreeMap<Point, Vec<&'a Reference>>;
type Bounds = BTreeMap<String, Vec<Point>>;

pub fn at(span: proc_macro2::Span) -> Point {
    let start = span.start();
    (start.line as u32, start.column as u32 + 1)
}

#[derive(Default)]
pub struct Positions {
    pub calls: BTreeSet<Point>,
    pub qualified_calls: BTreeMap<Point, String>,
    pub variants: BTreeMap<Point, Vec<(Point, String)>>,
    pub fields: BTreeMap<Point, Vec<Point>>,
    pub methods: BTreeMap<Point, Method>,
    pub aliases: BTreeMap<Point, Alias>,
    pub direct_types: BTreeMap<Point, Point>,
    pub collections: BTreeSet<Point>,
    pub units: BTreeSet<Point>,
    pub literals: BTreeSet<Point>,
    pub initializers: BTreeSet<Point>,
}

pub struct Alias {
    pub points: Vec<Point>,
    pub direct: bool,
}

#[derive(Default)]
pub struct Method {
    pub name: String,
    pub trait_point: Option<Point>,
    pub receiver: bool,
    pub generic: bool,
    pub effects: crate::effects::Effects,
    pub result: Option<Point>,
    pub returns_self: bool,
    pub args: Vec<(Point, Vec<Point>)>,
    pub output: Vec<Point>,
    pub exposes_borrow: bool,
    pub asynchronous: bool,
}

pub fn parse(text: &str, names: &Names<'_>) -> Result<Positions, syn::Error> {
    let file = syn::parse_file(text)?;
    let mut visitor = Syntax {
        names,
        positions: Positions::default(),
        bounds: Bounds::new(),
        trait_point: None,
    };
    visitor.visit_file(&file);
    Ok(visitor.positions)
}

struct Syntax<'a> {
    names: &'a Names<'a>,
    positions: Positions,
    bounds: Bounds,
    trait_point: Option<Point>,
}

fn first(path: &syn::Path) -> Point {
    at(path.segments[0].ident.span())
}

// Remember which bounds belong to which type parameter. A bound on an
// unrelated parameter does not establish the type of a field or argument.
fn bounds(outer: &Bounds, generics: &Generics) -> Bounds {
    let mut result = outer.clone();
    let collect = |bound: &TypeParamBound| match bound {
        TypeParamBound::Trait(t) => Some(first(&t.path)),
        _ => None,
    };
    for param in generics.type_params() {
        result.insert(
            param.ident.to_string(),
            param.bounds.iter().filter_map(collect).collect(),
        );
    }
    if let Some(clause) = &generics.where_clause {
        for predicate in &clause.predicates {
            if let WherePredicate::Type(t) = predicate
                && let Type::Path(path) = &t.bounded_ty
                && let Some(id) = path.path.get_ident()
            {
                result
                    .entry(id.to_string())
                    .or_default()
                    .extend(t.bounds.iter().filter_map(collect));
            }
        }
    }
    result
}

struct StoredTypes<'a> {
    names: &'a Names<'a>,
    bounds: &'a Bounds,
    points: Vec<Point>,
}

impl<'ast> Visit<'ast> for StoredTypes<'_> {
    fn visit_type_fn_ptr(&mut self, _: &'ast syn::TypeFnPtr) {}
    fn visit_expr(&mut self, _: &'ast Expr) {}

    fn visit_path(&mut self, path: &'ast syn::Path) {
        let point = first(path);
        if let Some(id) = path.get_ident()
            && let Some(bounds) = self.bounds.get(&id.to_string())
        {
            self.points.extend(bounds);
            return;
        }
        // Only unwrap containers with known storage semantics. A user-defined
        // Wrapper<T> might hold PhantomData<T> or just a callback.
        self.points.push(point);
        if path
            .segments
            .iter()
            .any(|p| matches!(p.arguments, PathArguments::Parenthesized(_)))
            || !self
                .names
                .get(&point)
                .is_some_and(|refs| refs.iter().any(|r| container(&r.target)))
        {
            return;
        }
        visit::visit_path(self, path);
    }
}

fn container(target: &[String]) -> bool {
    let [krate, module, ty] = target else {
        return false;
    };
    matches!(krate.as_str(), "std" | "core" | "alloc")
        && matches!(
            (module.as_str(), ty.as_str()),
            ("boxed", "Box")
                | ("rc", "Rc")
                | ("sync", "Arc" | "Mutex" | "RwLock" | "OnceLock")
                | ("cell", "Cell" | "OnceCell" | "RefCell")
                | ("option", "Option")
                | ("result", "Result")
                | ("vec", "Vec")
                | ("pin", "Pin")
                | (
                    "collections",
                    "HashMap" | "HashSet" | "BTreeMap" | "BTreeSet" | "VecDeque"
                )
        )
}

fn field_location(field: &syn::Field) -> Point {
    field
        .ident
        .as_ref()
        .map_or_else(|| at(field.ty.span()), |id| at(id.span()))
}

impl Syntax<'_> {
    fn signature(&mut self, signature: &syn::Signature) {
        let generic = bounds(&self.bounds, &signature.generics);
        let receiver = signature.receiver().is_some();
        let mut returns_self = false;
        let mut result = None;
        if let ReturnType::Type(_, ty) = &signature.output
            && let Type::Path(path) = &**ty
            && path.qself.is_none()
        {
            result = Some(first(&path.path));
            returns_self = path.path.is_ident("Self");
            if self.names.get(&first(&path.path)).is_some_and(|refs| {
                refs.iter().any(|r| {
                    matches!(
                        r.target.join("::").as_str(),
                        "std::result::Result"
                            | "core::result::Result"
                            | "std::option::Option"
                            | "core::option::Option"
                    )
                })
            }) && let Some(seg) = path.path.segments.last()
                && let PathArguments::AngleBracketed(a) = &seg.arguments
                && let Some(syn::GenericArgument::Type(Type::Path(value))) = a.args.first()
                && value.qself.is_none()
            {
                // Only the success value can be the constructed subject.
                // Result<(), Order> creates no Order on its success path.
                result = Some(first(&value.path));
                returns_self = value.path.is_ident("Self");
            }
        }
        let pos = at(signature.ident.span());
        let mut output = Vec::new();
        let mut mutable_return = false;
        let mut asynchronous = signature.asyncness.is_some();
        if let ReturnType::Type(_, ty) = &signature.output {
            self.record_type(pos, ty, true);
            mutable_return = matches!(&**ty,Type::Reference(r) if r.mutability.is_some());
            output = self.types(ty, &generic);
            if let Type::ImplTrait(t) = &**ty {
                asynchronous |= t.bounds.iter().any(|b|matches!(b,TypeParamBound::Trait(t)
                    if self.names.get(&first(&t.path)).is_some_and(|refs|refs.iter().any(|r|matches!(r.target.join("::").as_str(),"core::future::Future"|"std::future::Future")))));
            }
        }
        let args = signature
            .inputs
            .iter()
            .filter_map(|arg| match arg {
                FnArg::Typed(arg) => {
                    let pos = at(arg.pat.span());
                    self.record_type(pos, &arg.ty, false);
                    Some((pos, self.types(&arg.ty, &generic)))
                }
                _ => None,
            })
            .collect();
        self.positions.methods.insert(
            at(signature.ident.span()),
            Method {
                effects: crate::effects::Effects::default(),
                name: signature.ident.to_string(),
                trait_point: self.trait_point,
                receiver,
                generic: signature.generics.type_params().next().is_some()
                    || signature.generics.const_params().next().is_some(),
                returns_self,
                result,
                args,
                output,
                exposes_borrow: mutable_return
                    && signature.receiver().is_some_and(|r| {
                        matches!(&r.kind, syn::ReceiverKind::Reference(_, _, Some(_)))
                    })
                    && signature.inputs.len() == 1,
                asynchronous,
            },
        );
    }

    fn record_type(&mut self, pos: Point, ty: &Type, result: bool) {
        let borrowed = matches!(ty, Type::Reference(_));
        let mutable = matches!(ty,Type::Reference(r) if r.mutability.is_some());
        let mut direct = ty;
        while let Type::Reference(r) = direct {
            direct = &r.elem;
        }
        if let Type::Path(path) = direct
            && path.qself.is_none()
        {
            self.positions.direct_types.insert(pos, first(&path.path));
        }
        // A borrowed slice and a returned owned Vec do not permit mutation
        // of the aggregate's collection. A mutable borrow can.
        if (!result && !borrowed || mutable)
            && match direct {
                Type::Path(path) => self.names.get(&first(&path.path)).is_some_and(|refs| {
                    refs.iter().any(|r| {
                        matches!(
                            r.target.join("::").as_str(),
                            "std::vec::Vec"
                                | "alloc::vec::Vec"
                                | "std::collections::HashSet"
                                | "std::collections::HashMap"
                                | "std::collections::BTreeMap"
                                | "std::collections::BTreeSet"
                                | "std::collections::VecDeque"
                                | "std::collections::LinkedList"
                                | "std::collections::BinaryHeap"
                        )
                    })
                }),
                Type::Array(_) | Type::Slice(_) => true,
                _ => false,
            }
        {
            self.positions.collections.insert(pos);
        }
    }

    fn types(&self, ty: &Type, bounds: &Bounds) -> Vec<Point> {
        let mut visitor = StoredTypes {
            names: self.names,
            bounds,
            points: vec![],
        };
        visitor.visit_type(ty);
        visitor.points
    }
}

impl<'ast> Visit<'ast> for Syntax<'_> {
    fn visit_item_struct(&mut self, item: &'ast ItemStruct) {
        let outer = std::mem::take(&mut self.bounds);
        self.bounds = bounds(&Bounds::new(), &item.generics);
        if matches!(item.fields, syn::Fields::Unit) {
            self.positions.units.insert(at(item.ident.span()));
        }
        visit::visit_item_struct(self, item);
        self.bounds = outer;
    }

    fn visit_item_enum(&mut self, item: &'ast ItemEnum) {
        let outer = std::mem::take(&mut self.bounds);
        self.bounds = bounds(&Bounds::new(), &item.generics);
        let fields = self
            .positions
            .variants
            .entry(at(item.ident.span()))
            .or_default();
        for variant in &item.variants {
            for (i, field) in variant.fields.iter().enumerate() {
                let name = field
                    .ident
                    .as_ref()
                    .map_or_else(|| i.to_string(), ToString::to_string);
                fields.push((field_location(field), format!("{}::{name}", variant.ident)));
            }
        }
        visit::visit_item_enum(self, item);
        self.bounds = outer;
    }

    fn visit_item_impl(&mut self, item: &'ast ItemImpl) {
        let outer = std::mem::take(&mut self.bounds);
        self.bounds = bounds(&Bounds::new(), &item.generics);
        let previous = self.trait_point;
        self.trait_point = item.trait_.as_ref().map(|(path, _)| first(path));
        visit::visit_item_impl(self, item);
        self.trait_point = previous;
        self.bounds = outer;
    }

    fn visit_field(&mut self, field: &'ast syn::Field) {
        let pos = field_location(field);
        self.record_type(pos, &field.ty, false);
        self.positions
            .fields
            .insert(pos, self.types(&field.ty, &self.bounds));
    }

    fn visit_item_type(&mut self, item: &'ast ItemType) {
        let direct = matches!(&*item.ty, Type::Path(path) if path.qself.is_none() && path.path.segments.iter().all(|p| p.arguments.is_empty()));
        let points = self.types(&item.ty, &self.bounds);
        self.positions
            .aliases
            .insert(at(item.ident.span()), Alias { points, direct });
    }

    fn visit_impl_item_fn(&mut self, method: &'ast ImplItemFn) {
        // A trait implementation has no standalone archrules declaration.
        // Without one, do not guess whether a conditional method was active.
        if self.trait_point.is_none()
            || !method.attrs.iter().any(|a| {
                a.path().is_ident("cfg")
                    || a.path().is_ident("cfg_attr")
                    || a.path().is_ident("test")
            })
        {
            self.signature(&method.sig);
            if let Some(m) = self.positions.methods.get_mut(&at(method.sig.ident.span())) {
                m.effects = crate::effects::collect(&method.sig, &method.block);
            }
        }
        visit::visit_impl_item_fn(self, method);
    }

    fn visit_trait_item_fn(&mut self, method: &'ast syn::TraitItemFn) {
        self.signature(&method.sig);
        visit::visit_trait_item_fn(self, method);
    }

    fn visit_item_fn(&mut self, function: &'ast syn::ItemFn) {
        let enclosing = self.trait_point.take();
        self.signature(&function.sig);
        if let Some(m) = self
            .positions
            .methods
            .get_mut(&at(function.sig.ident.span()))
        {
            m.effects = crate::effects::collect(&function.sig, &function.block);
        }
        self.trait_point = enclosing;
        visit::visit_item_fn(self, function);
    }

    fn visit_expr_struct(&mut self, expr: &'ast syn::ExprStruct) {
        let point = first(&expr.path);
        self.positions.literals.insert(point);
        if !expr.fields.is_empty() {
            self.positions.initializers.insert(point);
        }
        visit::visit_expr_struct(self, expr);
    }

    fn visit_expr_call(&mut self, call: &'ast ExprCall) {
        let mut callee = &*call.func;
        while let Expr::Paren(group) = callee {
            callee = &group.expr;
        }
        if let Expr::Path(path) = callee {
            if let Some(q) = &path.qself {
                if q.position == 0
                    && let Type::Path(p) = &*q.ty
                    && path.path.segments.len() == 1
                {
                    self.positions
                        .qualified_calls
                        .insert(first(&p.path), path.path.segments[0].ident.to_string());
                }
            } else {
                self.positions.calls.insert(first(&path.path));
            }
        }
        visit::visit_expr_call(self, call);
    }

    fn visit_macro(&mut self, mac: &'ast syn::Macro) {
        let Some(name) = mac.path.segments.last().map(|p| p.ident.to_string()) else {
            return;
        };
        if (name == "vec" || archrules::EXPRESSION_LIST_MACROS.contains(&name.as_str()))
            && let Ok(args) = mac.parse_body_with(Punctuated::<Expr, Token![,]>::parse_terminated)
        {
            for expr in args {
                self.visit_expr(&expr);
            }
        } else if name == "vec"
            && let Ok((expr, len)) = mac.parse_body_with(|args: syn::parse::ParseStream<'_>| {
                let expr = args.parse::<Expr>()?;
                args.parse::<Token![;]>()?;
                Ok((expr, args.parse::<Expr>()?))
            })
        {
            self.visit_expr(&expr);
            self.visit_expr(&len);
        }
    }
}
