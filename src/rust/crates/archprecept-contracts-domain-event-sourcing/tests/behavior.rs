use archprecept_contracts_domain::{AggregateRoot, DomainEntity, DomainEvent, DomainEventSource};
use archprecept_contracts_domain_event_sourcing::{
    EventSourced, EventSourcedAggregate, EventSourcingError::*, EventState,
};
use std::{
    panic::{AssertUnwindSafe, catch_unwind},
    time::SystemTime,
};

struct Account {
    id: u64,
    balance: i32,
}
impl DomainEntity for Account {
    type Id = u64;
    fn id(&self) -> &Self::Id {
        &self.id
    }
}

#[derive(Debug, PartialEq)]
struct Credit(u8);
impl DomainEvent for Credit {
    fn event_id(&self) -> [u8; 16] {
        [self.0; 16]
    }
    fn occurred_on(&self) -> SystemTime {
        SystemTime::UNIX_EPOCH
    }
}

impl EventState for Account {
    type Event = Credit;
    type Error = &'static str;
    fn when(&mut self, event: &Credit) -> Result<(), Self::Error> {
        self.balance += i32::from(event.0);
        if event.0 == 99 {
            return Err("bad credit");
        }
        Ok(())
    }
}

fn account() -> EventSourced<Account> {
    EventSourced::new(Account { id: 0, balance: 0 })
}

#[test]
fn replay_rebuilds_state_and_only_new_events_are_pending_until_acknowledged() {
    let mut a = account();
    a.load_from_history([Credit(1), Credit(3)]).unwrap();
    assert_eq!(*a.id(), 0);
    assert_eq!(a.state().balance, 4);
    assert_eq!(a.version(), 2);
    assert!(a.domain_events().is_empty());
    a.apply(Credit(4)).unwrap();
    a.apply(Credit(5)).unwrap();
    assert_eq!(a.state().balance, 13);
    for actual in [2, 3, 5] {
        assert_eq!(
            a.mark_changes_as_committed(actual),
            Err(VersionMismatch {
                expected: 4,
                actual
            })
        );
        assert_eq!(a.version(), 2);
        assert_eq!(a.domain_events(), &[Credit(4), Credit(5)]);
        assert_eq!(a.last_domain_event(), Some(&Credit(5)));
    }
    a.mark_changes_as_committed(4).unwrap();
    assert_eq!(a.version(), 4);
    assert_eq!(a.state().balance, 13);
    assert!(a.domain_events().is_empty());
    assert_eq!(a.last_domain_event(), None);
    a.apply(Credit(6)).unwrap();
    assert_eq!(a.domain_events(), &[Credit(6)]);
}

#[test]
fn empty_replay_and_a_new_event_each_close_replay_permanently() {
    let mut empty = account();
    empty.load_from_history([]).unwrap();
    assert_eq!(empty.load_from_history([Credit(1)]), Err(AlreadyStarted));
    assert_eq!(empty.version(), 0);
    let mut a = account();
    a.apply(Credit(4)).unwrap();
    assert_eq!(a.load_from_history([]), Err(AlreadyStarted));
    a.mark_changes_as_committed(1).unwrap();
    assert_eq!(a.load_from_history([Credit(6)]), Err(AlreadyStarted));
    assert_eq!(a.state().balance, 4);
}

fn assert_unusable(a: &mut EventSourced<Account>) {
    assert_eq!(a.apply(Credit(5)), Err(Faulted));
    assert_eq!(a.load_from_history([]), Err(Faulted));
    assert_eq!(a.mark_changes_as_committed(1), Err(Faulted));
}

#[test]
fn failed_replay_or_apply_requires_a_new_instance() {
    let mut replay = account();
    assert_eq!(
        replay.load_from_history([Credit(1), Credit(99), Credit(2)]),
        Err(Transition("bad credit"))
    );
    assert_eq!(replay.version(), 1);
    assert!(replay.domain_events().is_empty());
    assert_unusable(&mut replay);
    let mut a = account();
    a.apply(Credit(3)).unwrap();
    assert_eq!(a.apply(Credit(99)), Err(Transition("bad credit")));
    assert_eq!(a.domain_events(), &[Credit(3)]);
    assert_unusable(&mut a);
}

#[test]
fn panicking_history_iterator_cannot_leave_a_partially_reusable_aggregate() {
    let mut a = account();
    let history = std::iter::once(Credit(1)).chain(std::iter::from_fn(|| panic!("interrupted")));
    assert!(catch_unwind(AssertUnwindSafe(|| a.load_from_history(history))).is_err());
    assert_eq!(a.version(), 1);
    assert_unusable(&mut a);
}
