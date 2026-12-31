pub mod changes;
pub mod boundaries;
pub mod advanced;

pub mod data {
    pub struct Session;
    pub trait Repository {}
    pub trait Clock {}
}

pub mod application {
    pub struct Command;
}

pub mod ports {
    pub use crate::data::Session as Database;
}

pub mod domain {
    use crate::application::Command;
    pub struct Incoming(pub Command);

    use crate::data::{Clock, Session as Db};
    use std::time::SystemTime as Time;

    pub struct Order {
        pub session: Db,
        pub clock: Box<dyn Clock>,
    }

    impl Order {
        pub fn run(&self, _clock: &dyn Clock) {
            let _ = Time::now();
            let _f = Time::now;
            let _ = (std::time::SystemTime::now)();
            let _ = ("時間", Time::now());
        }

        pub fn create(_clock: &dyn Clock) {}
    }

    pub struct Imported(pub crate::ports::Database);
    pub struct Scheduler(pub Box<dyn Clock>);
    impl Scheduler {
        pub fn tick(&self, _: &dyn Clock) {
            let _ = Time::now();
        }
    }

    pub struct Clean;
    pub struct Shadow(pub crate::other::Session);
    impl Clean {
        pub fn use_value(&self, _: Time) {
            let _reference = Time::now;
            crate::other::SystemTime::now();
        }

        #[cfg(test)]
        pub fn fixture(&self) {
            let _ = Time::now();
        }
    }

    pub mod nested {
        pub struct Order(pub crate::data::Session);
    }
}

pub mod other {
    pub struct Session;
    pub struct SystemTime;
    impl SystemTime {
        pub fn now() {}
    }
    pub struct Order(pub Session);
    pub struct View(pub Box<dyn crate::data::Repository>);
    pub struct SimpleView;
}

pub mod clean {
    pub struct Order;
    #[cfg(test)]
    mod tests {
        use crate::application::Command;
        pub fn sample() -> Command {
            Command
        }
    }
}

pub mod composition {
    pub fn job() -> crate::data::Session {
        crate::data::Session
    }
}

pub mod product {
    mod domain {
        use super::Store;
        use super::TimeService;
        use super::Db;
        pub struct Mapper;
        impl Mapper { pub fn run(_s: &impl Store) {} }
        pub struct Model {
            pub store: Db,
            pub clock: Box<dyn TimeService>,
        }
        impl Model {
            pub fn method(&self,_:&dyn TimeService) {}
        }
    }
    pub use domain::*;
    mod application {
        pub trait Store {}
        pub trait TimeService {}
        pub struct Db;
    }
    pub use application::*;
}
