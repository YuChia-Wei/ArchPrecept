//! Only the code outside the mapped boundaries should produce findings.
#![allow(dead_code,unused_variables)]
pub struct Account { balance: i32 }
pub trait State {
    fn when(&mut self, value: i32);
}
impl State for Account {
    fn when(&mut self, value: i32) { self.balance += value; }
}
impl Account {
    pub fn open() -> Self { Account { balance: 0 } }
    pub fn when(&mut self, value: i32) { self.balance += value; }
    pub fn reset(&mut self) {
        self.balance = 0;
    }
    #[cfg(any())]
    pub fn excluded(&mut self) { self.balance = 5; }
    pub fn compare(&self) { let _ = self.balance == 0; }
    pub fn correct(other:&mut Account) { other.balance = 1; }
}
pub struct Store;
impl Store {
    pub fn load(&self) -> Account { Account { balance: 0 } }
}
pub fn restore() -> Account { Account { balance: 0 } }
pub fn build() -> Account { Account { balance: 10 } }
pub fn create() -> Account { Account::open() }
pub fn leak(account:&mut Account) {
    account.balance += 1;
    let account = Other { balance: 0 };
    let mut account = account;
    account.balance = 3;
    let _ = account.balance;
}
pub struct Other { balance: i32 }
impl Other {
    pub fn add(&self) {}
    pub fn update(&self) {}
}

pub struct Session;
impl Session {
    pub fn save_changes(&self) {}
    pub fn read(&self) {}
    pub fn add(&self) {}
}
pub struct Projection { db: Session }
impl Projection {
    pub fn run(&self, db:&Session, counter:&Other){
        self.db.save_changes();
        db.add();
        db.read();
        counter.add();
        counter.update();
        let db = Other {balance: 0};
        db.add();
    }
}

#[cfg(test)]
pub fn sample(account:&mut Account) {
    account.balance = 2;
    let _ = Account { balance: 1 };
}
