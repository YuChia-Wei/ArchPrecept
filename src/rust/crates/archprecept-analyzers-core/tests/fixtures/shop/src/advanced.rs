//! Cases where names alone would be ambiguous. Comments mark reportable locations.
#![allow(dead_code)]
use crate::data::{Clock, Repository, Session};
use std::marker::PhantomData;

type Context = Session;
type Port = Box<dyn Repository>;
type ClockRef = Box<dyn Clock>;
type Marker<T> = PhantomData<T>;
type Wall = std::time::SystemTime;
type Alias = Wall;
pub struct RealClock;
impl Clock for RealClock {}
impl Default for Session { fn default() -> Self { Self } }

pub struct Invoice<T: Clock> {
    db: Context, // APDDD1003
    time: T, // APDDD1030
    shared: std::sync::Arc<dyn Clock>, // APDDD1030
    marker: Marker<RealClock>,
    empty: PhantomData<Box<dyn Clock>>,
    callback: fn(&dyn Clock),
    listener: Box<dyn Fn(RealClock)>,
}

impl<T: Clock> Invoice<T> {
    pub fn build(_: ClockRef) -> Self { // APDDD1030
        panic!()
    }

    pub fn try_create(_: RealClock) -> Option<Self> { // APDDD1030
        None
    }

    pub fn named(_: RealClock) -> Result<Invoice<T>, ()> { // APDDD1030
        Err(())
    }
    pub fn error_only(_: RealClock) -> Result<(), Invoice<T>> { Ok(()) }

    pub fn check<C>(&self, _: &C) where C: Clock { // APDDD1031
        let _: Option<Context> = None; // APDDD1003
        let _ = Context::default(); // APDDD1003
        let _ = Alias::now(); // APDDD1029
        let _ = <std::time::SystemTime>::now(); // APDDD1029
        let _ = vec![Wall::now(); 2]; // APDDD1029
        let _ = vec![Wall::now()]; // APDDD1029
        let _ = Alias::now;
    }

    pub fn compare<C: Clock>(&self, _: &C) {} // APDDD1031
    pub fn unrelated<C: Clock>(&self, _: i32, _: fn(&dyn Clock)) {}
    #[cfg(any())]
    pub fn off(&self, _: ClockRef) { let _ = Alias::now(); }
    #[cfg(test)]
    pub fn only_in_tests(&self, _: ClockRef) { let _ = Alias::now(); }
}

pub trait Audit {
    fn audit(&self, clock: &dyn Clock);
}

impl<T: Clock> Audit for Invoice<T> {
    fn audit(&self, _: &dyn Clock) {} // APDDD1031
}

pub enum Status {
    Pending(ClockRef), // APDDD1030
    Active { time: RealClock }, // APDDD1030
    Done(fn() -> RealClock),
}

pub struct Preview;
impl Repository for Preview {}
impl Preview {
    pub fn open() -> Self { Self }
}

pub fn project(_: Port) { // APDDD1008
    let _ = Preview::open(); // APDDD1008
}

pub struct Other;
impl Other {
    #[cfg(feature = "wall")]
    pub fn read(&self) { let _ = Wall::now(); }
    #[cfg(target_os = "linux")]
    pub fn linux(&self) { let _ = Wall::now(); }
}
