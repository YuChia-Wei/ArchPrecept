//! Opt-in domain contracts. Implement these traits on your own types.
//! Identity is available at construction. A domain event can be an enum
//! when one aggregate records several kinds of events.
#![doc=include_str!("../README.md")]
#![forbid(unsafe_code)]
#![deny(missing_docs)]

use std::{hash::Hash, time::SystemTime};

/// An entity with an assigned identity. An ID of zero is still a valid ID.
pub trait DomainEntity {
    /// The application's identifier type.
    type Id;
    /// Borrow the identity without requiring it to be copyable.
    fn id(&self) -> &Self::Id;
}

/// An entity that defines a consistency boundary.
pub trait AggregateRoot: DomainEntity {
    /// The committed version of the aggregate.
    fn version(&self) -> u64;
}

/// Opt in to value semantics using Rust's equality and hashing contracts.
pub trait ValueObject: Eq + Hash {}

/// An event that has already happened in the domain.
pub trait DomainEvent {
    /// Stable 16-byte identifier, preserved during replay.
    fn event_id(&self) -> [u8; 16];
    /// The occurrence time supplied by the producer.
    fn occurred_on(&self) -> SystemTime;
}

/// Read-only access to the events recorded by an entity.
pub trait DomainEventSource {
    /// The event or event enum recorded by this source.
    type Event: DomainEvent;
    /// Events in recording order. Interior mutability is up to the event type.
    fn domain_events(&self) -> &[Self::Event];
}

/// Mutable event collection for ordinary entities. Event-sourced aggregates
/// use the separate commit protocol instead.
pub trait DomainEventBuffer: DomainEventSource {
    /// Append an event.
    fn add_domain_event(&mut self, event: Self::Event);
    /// Remove the first equal event and report whether it existed.
    fn remove_domain_event(&mut self, event: &Self::Event) -> bool
    where
        Self::Event: PartialEq;
    /// Discard recorded events.
    fn clear_domain_events(&mut self);
}

/// An in-memory event buffer for composition into a regular entity.
#[derive(Debug)]
pub struct EventBuffer<E: DomainEvent> {
    events: Vec<E>,
}

impl<E: DomainEvent> Default for EventBuffer<E> {
    fn default() -> Self {
        Self { events: Vec::new() }
    }
}

impl<E: DomainEvent> DomainEventSource for EventBuffer<E> {
    type Event = E;
    fn domain_events(&self) -> &[E] {
        &self.events
    }
}

impl<E: DomainEvent> DomainEventBuffer for EventBuffer<E> {
    fn add_domain_event(&mut self, event: E) {
        self.events.push(event);
    }
    fn remove_domain_event(&mut self, event: &E) -> bool
    where
        E: PartialEq,
    {
        if let Some(i) = self.events.iter().position(|e| e == event) {
            self.events.remove(i);
            true
        } else {
            false
        }
    }
    fn clear_domain_events(&mut self) {
        self.events.clear();
    }
}
