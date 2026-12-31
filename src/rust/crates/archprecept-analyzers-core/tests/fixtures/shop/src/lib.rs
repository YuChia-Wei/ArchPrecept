pub mod application {
    pub struct Command;
}

pub mod domain {
    use crate::application::Command;

    pub struct Order(pub Command);
}

pub mod ports {
    pub struct Store;
}

pub mod clean {
    pub struct Order;

    #[cfg(test)]
    mod tests {
        use crate::application::Command;
        pub fn sample() -> Command { Command }
    }
}
