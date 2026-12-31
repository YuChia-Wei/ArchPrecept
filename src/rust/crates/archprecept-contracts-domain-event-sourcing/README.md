# archprecept-contracts-domain-event-sourcing

Compose `EventSourced<S>` with your own `EventState`. Implement `when` to
apply a single event. Replay history once, then apply new events. After
a successful append, confirm the exact committed version. Discard the
instance after a failed transition. The store owns concurrency and transactions.

```rust
use archprecept_contracts_domain::{AggregateRoot, DomainEventSource};
use archprecept_contracts_domain_event_sourcing::{EventSourced, EventState};

fn pending<S: EventState>(aggregate: &EventSourced<S>) -> (u64, usize) {
    (aggregate.version(), aggregate.domain_events().len())
}
```

[ArchPrecept source and documentation](https://github.com/YuChia-Wei/ArchPrecept)
