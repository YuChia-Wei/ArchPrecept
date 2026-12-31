//! Pure examples of application and delivery boundaries.
#![allow(dead_code)]

pub struct Session;
pub struct Bus;
pub struct Locator;
pub struct Transport;
pub struct Store(u32);
impl Store {
    pub fn new() -> Self { Self(0) }
    pub fn new_value() -> u32 { 0 }
}
pub struct Command;
pub struct Query;
pub struct Empty();
pub struct Read;
pub struct Write;
pub struct Service;
impl Read {
    pub async fn execute(&self) {}
}
impl Write {
    pub async fn execute(&self, _: Command) {}
}
impl Empty {
    fn execute(&self) {}
}
pub trait Missing {}
pub trait Generic {
    fn execute<T>(&self, input: T);
}
pub trait OneOperation {
    fn execute(&self, input: Query);
}

pub struct Handler(Read);
impl Handler {
    pub fn new(op: Read) -> Self { Self(op) }
    pub fn handle(&self, _: Command) {}
    pub fn handle_async(&self, _: Query) {}
}

pub struct One(Read);
impl One {
    pub fn new(op: Read) -> Self { Self(op) }
    pub fn handle(&self, _: Command, _: Query) {}
}

pub struct Two(Read, Write, Store);
pub struct NoneMapped;
pub struct BadUse {
    locator: Locator,
    bus: Bus,
    service: Read,
}
impl BadUse {
    pub async fn execute(&self, _: Transport) {
        let _ = Store::new();
        let _ = Store(1);
        let _ = Store;
        let _ = Store::new_value();
    }
    pub fn handle(&self) {}
}

pub struct Api;
impl Api {
    pub fn new(_: Handler, _: Store) -> Self { Self }
    pub fn route(&self, _: &Session) {
        let _ = Handler::new(Read);
        let _ = Handler::new;
        let _ = Handler;
        let _ = Empty;
    }
}
pub struct Worker;
impl Worker {
    pub fn new(_: Bus, _: Read) -> Self { Self }
    pub fn start(&self) {
        let _: Option<Session> = None;
        let _ = Handler(Read);
    }
}
pub struct Legal;
impl Legal {
    pub fn new(_: Read) -> Self { Self }
    pub fn route(&self, _: &Handler) {}
}
pub struct Outside;
impl Outside {
    pub fn wire(&self, _: Session) {
        let _ = Handler::new(Read);
        let _ = Store::new();
    }
}
