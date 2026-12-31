# archprecept-contracts-domain-event-sourcing

Use `EventSourced<S>` when persisted events are the source of an aggregate's state. Implement `EventState::when` on your state type. The same transition runs for history and new events. The storage adapter must check the expected version and append atomically.

1. Start at version zero. Call `load_from_history` at most once, before `apply`. Even an empty history uses that opportunity.
2. Call `apply` for each accepted new event. It updates the state and adds a pending event. The committed version stays unchanged.
3. After storage confirms the append, call `mark_changes_as_committed` with the previous committed version plus the pending count. A mismatch retains the pending events. Reconcile the actual store version before retrying an acknowledgement.

A failed transition can leave partial state. Discard the faulted instance and reconstruct it from confirmed history. A missing storage acknowledgement alone does not tell you whether an append succeeded.

```rust
use archprecept_contracts_domain::{AggregateRoot, DomainEventSource};
use archprecept_contracts_domain_event_sourcing::{EventSourced, EventState};

fn pending<S: EventState>(aggregate: &EventSourced<S>) -> (u64, usize) {
    (aggregate.version(), aggregate.domain_events().len())
}
```

The helper reads the committed version and pending count. Import `EventSourcedAggregate` to call `mark_changes_as_committed`. The [account tests](https://github.com/YuChia-Wei/ArchPrecept/blob/main/src/rust/crates/archprecept-contracts-domain-event-sourcing/tests/behavior.rs) cover replay, acknowledgement and failure.

## Try the local candidate

Version `0.1.0` is available from source only. Add the following to the consuming crate's `Cargo.toml`, adjusting paths relative to that file. This crate depends on `archprecept-contracts-domain`. Include it directly when importing its traits in your own code.

```toml
[dependencies]
archprecept-contracts-domain-event-sourcing = { path = "../ArchPrecept/src/rust/crates/archprecept-contracts-domain-event-sourcing" }
archprecept-contracts-domain = { path = "../ArchPrecept/src/rust/crates/archprecept-contracts-domain" }
```

[Choosing contracts and running the examples](https://github.com/YuChia-Wei/ArchPrecept/blob/main/docs/rust/contracts.md)
