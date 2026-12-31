use archprecept_contracts_application::{AggregateRepository, PageResult};
use archprecept_contracts_application_messaging::{
    IntegrationEventPublisher, IntegrationMessageDelivery,
};
use archprecept_contracts_domain::{DomainEntity, DomainEvent};
use archprecept_contracts_domain_event_sourcing::{EventSourced, EventState};
use archprecept_contracts_messaging::IntegrationEvent;
use std::time::SystemTime;

pub struct Account {
    id: u64,
    balance: u32,
}

impl DomainEntity for Account {
    type Id = u64;
    fn id(&self) -> &u64 {
        &self.id
    }
}

impl Account {
    pub fn read_time(&self) -> SystemTime {
        SystemTime::now()
    }
}

pub struct Credited(u32);
impl DomainEvent for Credited {
    fn event_id(&self) -> [u8; 16] {
        [1; 16]
    }
    fn occurred_on(&self) -> SystemTime {
        SystemTime::UNIX_EPOCH
    }
}
impl EventState for Account {
    type Event = Credited;
    type Error = ();
    fn when(&mut self, event: &Self::Event) -> Result<(), Self::Error> {
        self.balance += event.0;
        Ok(())
    }
}

pub struct Store;
impl AggregateRepository<EventSourced<Account>> for Store {
    type Error = ();
    async fn find_by_id(&self, _: &u64) -> Result<Option<EventSourced<Account>>, ()> {
        Ok(None)
    }
    async fn save(&self, _: &mut EventSourced<Account>) -> Result<(), ()> {
        Ok(())
    }
}

pub struct Posted(SystemTime);
impl IntegrationEvent for Posted {
    fn occurred_on(&self) -> SystemTime {
        self.0
    }
}

pub struct Adapter;
impl IntegrationEventPublisher<Posted> for Adapter {
    type Error = ();
    async fn publish(&self, _: &Posted) -> Result<(), ()> {
        Ok(())
    }
}

pub fn page() -> PageResult<IntegrationMessageDelivery> {
    PageResult::new(Vec::new(), 0, 0, 20)
}

#[test]
fn successful_commit_preserves_state() {
    use archprecept_contracts_domain::{AggregateRoot, DomainEventSource};
    use archprecept_contracts_domain_event_sourcing::EventSourcedAggregate;
    let mut account = EventSourced::new(Account { id: 0, balance: 0 });
    account.load_from_history([Credited(1)]).unwrap();
    account.apply(Credited(2)).unwrap();
    assert_eq!(account.version(), 1);
    assert_eq!(account.domain_events().len(), 1);
    account.mark_changes_as_committed(2).unwrap();
    assert_eq!(account.state().balance, 3);
    assert!(account.domain_events().is_empty());
}
