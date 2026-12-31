//! In-memory event-sourced aggregates. Storage, expected-revision checks
//! and transactions are owned by the caller. There is no event buffer mutator.
#![doc=include_str!("../README.md")]
#![forbid(unsafe_code)]
#![deny(missing_docs)]

use archprecept_contracts_domain::{AggregateRoot, DomainEntity, DomainEvent, DomainEventSource};
use std::fmt;

/// State and transition logic supplied by a domain model.
/// The same transition is used for replay and for new events.
pub trait EventState: DomainEntity {
    /// A domain event or a closed enum of events accepted by this aggregate.
    type Event: DomainEvent;
    /// Reason for rejecting an event.
    type Error;
    /// Update the state using only this event. The aggregate is permanently
    /// faulted if a transition fails, including after a partial state change.
    fn when(&mut self, event: &Self::Event) -> Result<(), Self::Error>;
}

/// Read pending events, then acknowledge the precise version persisted by storage.
pub trait EventSourcedAggregate: AggregateRoot + DomainEventSource {
    /// Failure to confirm a commit.
    type Error;
    /// Confirm successful persistence. For [EventSourced], supply the committed
    /// version plus the number of pending events. Success clears the pending
    /// list. The caller must verify the append with storage first.
    ///
    /// # Errors
    ///
    /// [EventSourced] rejects faulted instances, version overflow and mismatches.
    /// A mismatch leaves the version and pending events intact. Reconcile the
    /// store's result before retrying the acknowledgement.
    fn mark_changes_as_committed(&mut self, version: u64) -> Result<(), Self::Error>;
}

/// A rejected operation on an [EventSourced] aggregate.
#[derive(Debug, PartialEq, Eq)]
pub enum EventSourcingError<E> {
    /// The state may be partially updated. Discard the instance.
    Faulted,
    /// Replay was attempted after replay (even empty) or a new event.
    AlreadyStarted,
    /// The version cannot be represented.
    VersionOverflow,
    /// A domain transition failed. Discard the instance.
    Transition(E),
    /// Storage did not confirm the expected revision.
    VersionMismatch {
        /// Committed version plus the number of pending events.
        expected: u64,
        /// Version reported by the caller.
        actual: u64,
    },
}

impl<E: fmt::Display> fmt::Display for EventSourcingError<E> {
    fn fmt(&self, f: &mut fmt::Formatter<'_>) -> fmt::Result {
        match self {
            Self::Faulted => f.write_str("discard the faulted aggregate"),
            Self::AlreadyStarted => f.write_str("history can only be loaded on a fresh aggregate"),
            Self::VersionOverflow => f.write_str("aggregate version overflow"),
            Self::Transition(err) => write!(f, "event transition failed: {err}"),
            Self::VersionMismatch { expected, actual } => {
                write!(f, "expected committed version {expected}, got {actual}")
            }
        }
    }
}
impl<E: std::error::Error + 'static> std::error::Error for EventSourcingError<E> {
    fn source(&self) -> Option<&(dyn std::error::Error + 'static)> {
        match self {
            Self::Transition(e) => Some(e),
            _ => None,
        }
    }
}

#[derive(PartialEq)]
enum Phase {
    Fresh,
    Started,
    Faulted,
}

/// Owns the state, committed version and new events of one aggregate.
/// Only a successful commit can remove pending events.
///
/// ```compile_fail
/// use archprecept_contracts_domain::DomainEventBuffer;
/// use archprecept_contracts_domain_event_sourcing::{EventSourced, EventState};
/// fn discard<S: EventState>(entity: &mut EventSourced<S>) {
///     entity.clear_domain_events();
/// }
/// ```
/// No mutable state reference escapes. A transition receives only the
/// state and event, so it cannot recursively apply or acknowledge an event.
pub struct EventSourced<S: EventState> {
    state: S,
    version: u64,
    pending: Vec<S::Event>,
    phase: Phase,
}

use EventSourcingError::{AlreadyStarted, Faulted, Transition, VersionMismatch, VersionOverflow};

impl<S: EventState> EventSourced<S> {
    /// Create a fresh aggregate at revision zero.
    pub fn new(state: S) -> Self {
        Self {
            state,
            version: 0,
            pending: vec![],
            phase: Phase::Fresh,
        }
    }
    /// Borrow the current state, including successful pending changes.
    /// A faulted instance is suitable only for inspection. A shared borrow
    /// does not rule out interior mutability in a caller-defined state.
    pub fn state(&self) -> &S {
        &self.state
    }
    /// The most recent uncommitted event, if any.
    pub fn last_domain_event(&self) -> Option<&S::Event> {
        self.pending.last()
    }

    /// Replay exactly once, before any new events. History advances the
    /// committed version but never enters the pending list. Supply events
    /// in storage order. This method consumes them without sorting or deduplication.
    ///
    /// # Errors
    ///
    /// Returns [EventSourcingError::AlreadyStarted] after a replay (even an
    /// empty one) or a new event. A transition error or version overflow
    /// during replay leaves the instance faulted. Discard it and reload
    /// from confirmed history. Further operations return [EventSourcingError::Faulted].
    pub fn load_from_history(
        &mut self,
        events: impl IntoIterator<Item = S::Event>,
    ) -> Result<(), EventSourcingError<S::Error>> {
        match self.phase {
            Phase::Faulted => return Err(Faulted),
            Phase::Started => return Err(AlreadyStarted),
            Phase::Fresh => {}
        }
        // Poison before calling user code, including the iterator. A panic
        // caught by the application must not make a partial replay reusable.
        self.phase = Phase::Faulted;
        for event in events {
            let next = self.version.checked_add(1).ok_or(VersionOverflow)?;
            self.state.when(&event).map_err(Transition)?;
            self.version = next;
        }
        self.phase = Phase::Started;
        Ok(())
    }

    fn expected(&self) -> Result<u64, EventSourcingError<S::Error>> {
        if self.phase == Phase::Faulted {
            return Err(Faulted);
        }
        let count = u64::try_from(self.pending.len()).map_err(|_| VersionOverflow)?;
        self.version.checked_add(count).ok_or(VersionOverflow)
    }

    /// Transition the state and append one pending event. The committed
    /// version remains unchanged until the caller acknowledges persistence
    /// through [EventSourcedAggregate::mark_changes_as_committed].
    ///
    /// # Errors
    ///
    /// Returns [EventSourcingError::Faulted] on a faulted instance or
    /// [EventSourcingError::VersionOverflow] before starting an unrepresentable
    /// transition. If [EventState::when] returns an error, the instance
    /// becomes faulted. Discard it because the state may have changed.
    pub fn apply(&mut self, event: S::Event) -> Result<(), EventSourcingError<S::Error>> {
        self.expected()?.checked_add(1).ok_or(VersionOverflow)?;
        self.phase = Phase::Faulted;
        self.state.when(&event).map_err(Transition)?;
        self.pending.push(event);
        self.phase = Phase::Started;
        Ok(())
    }
}

impl<S: EventState> DomainEntity for EventSourced<S> {
    type Id = S::Id;
    fn id(&self) -> &Self::Id {
        self.state.id()
    }
}

impl<S: EventState> AggregateRoot for EventSourced<S> {
    fn version(&self) -> u64 {
        self.version
    }
}

impl<S: EventState> DomainEventSource for EventSourced<S> {
    type Event = S::Event;
    fn domain_events(&self) -> &[Self::Event] {
        &self.pending
    }
}

impl<S: EventState> EventSourcedAggregate for EventSourced<S> {
    type Error = EventSourcingError<S::Error>;
    fn mark_changes_as_committed(&mut self, version: u64) -> Result<(), Self::Error> {
        let expected = self.expected()?;
        if version != expected {
            return Err(VersionMismatch {
                expected,
                actual: version,
            });
        }
        self.version = version;
        self.pending.clear();
        Ok(())
    }
}
