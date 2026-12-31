use archprecept_contracts_domain::{
    DomainEvent, DomainEventBuffer, DomainEventSource, EventBuffer,
};
use std::time::SystemTime;

#[derive(Debug, PartialEq)]
struct Booked(u8);
impl DomainEvent for Booked {
    fn event_id(&self) -> [u8; 16] {
        [self.0; 16]
    }
    fn occurred_on(&self) -> SystemTime {
        SystemTime::UNIX_EPOCH
    }
}

#[test]
fn ordinary_entities_can_remove_one_event_while_preserving_order() {
    let mut events = EventBuffer::default();
    for id in [1, 2, 1] {
        events.add_domain_event(Booked(id));
    }
    assert!(!events.remove_domain_event(&Booked(3)));
    assert!(events.remove_domain_event(&Booked(1)));
    assert_eq!(events.domain_events(), &[Booked(2), Booked(1)]);
    events.clear_domain_events();
    assert!(events.domain_events().is_empty());
}
