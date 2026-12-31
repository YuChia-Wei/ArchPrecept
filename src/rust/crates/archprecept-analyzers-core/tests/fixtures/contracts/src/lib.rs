use archprecept_contracts_application::AggregateRepository;
use domain::{AggregateRoot, DomainEntity as Entity, ValueObject};

#[derive(PartialEq, Eq, Hash)]
pub struct Order {
    pub id: u64,
    lines: Vec<u8>,
}
impl Entity for Order {
    type Id = u64;
    fn id(&self) -> &u64 { &self.id }
}
impl AggregateRoot for Order {
    fn version(&self) -> u64 { 0 }
}
impl Order {
    pub fn lines(&self) -> &[u8] { &self.lines }
    pub fn borrowed<'a>(&mut self, value:&'a mut Vec<u8>) -> &'a mut Vec<u8> { value }
    pub fn copy(&self) -> Vec<u8> { self.lines.clone() }
    pub fn edit(&mut self) -> &mut Vec<u8> { &mut self.lines }
    pub async fn read(&self) {
        let _ = std::time::SystemTime::now();
    }
}

#[derive(PartialEq, Eq, Hash)]
pub struct Amount(pub u32);
impl ValueObject for Amount {}

#[derive(PartialEq, Eq, Hash)]
pub struct Snapshot(Option<Order>);
impl ValueObject for Snapshot {}

pub struct Store;
impl AggregateRepository<Order> for Store {
    type Error = ();
    async fn find_by_id(&self, _: &u64) -> Result<Option<Order>, ()> { Ok(None) }
    async fn save(&self, _: &mut Order) -> Result<(), ()> { Ok(()) }
}
impl Store {
    pub fn delete_all(&self) {}
}

pub mod local {
    pub trait DomainEntity {}
    pub struct Local;
    impl DomainEntity for Local {}
    impl Local {
        pub fn read(&self) { let _ = std::time::SystemTime::now(); }
    }
}

pub struct Session;
pub struct Adapter {
    pub exposed: Session,
    hidden: Session,
}
impl Adapter {
    pub fn new(ctx: Session) -> Self { Self { exposed: Session, hidden: ctx } }
    pub fn get(&self) -> &Session { &self.hidden }
    pub fn maybe(&self) -> Option<&Session> { Some(&self.hidden) }
    #[allow(dead_code)]
    fn private(&self, _: Session) {}
}
pub trait Reader {
    fn lookup(&self) -> Vec<u64>;
    fn list(&self) -> Vec<Order>;
    fn purge_items(&self);
}

mod hidden {
    #[allow(dead_code)]
    pub struct Secret { pub id: u64 }
}

pub struct Fetch;
impl archprecept_contracts_application::UseCase<u64> for Fetch {
    type Output = u64;
    type Error = ();
    async fn execute(&self, id: u64) -> Result<u64, ()> { Ok(id) }
}
