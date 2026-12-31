pub struct Account;
impl Account {
    pub fn read_time(&self) -> std::time::SystemTime {
        std::time::SystemTime::now()
    }
}
