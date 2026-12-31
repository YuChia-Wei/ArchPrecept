# archprecept-contracts-domain

Use `DomainEntity` to borrow an assigned identity and `AggregateRoot` to expose the committed version. Your model decides which identifiers are valid. `ValueObject` requires `Eq` and `Hash`. Keep equality and hashing consistent and protect the fields that determine them.

```rust
use archprecept_contracts_domain::{AggregateRoot, DomainEntity};

struct Order(u64);
impl DomainEntity for Order {
    type Id = u64;
    fn id(&self) -> &u64 { &self.0 }
}
impl AggregateRoot for Order {
    fn version(&self) -> u64 { 0 }
}
assert_eq!(*Order(17).id(), 17);
```

Supply a stable 16-byte identifier and a `SystemTime` for each `DomainEvent`. A regular entity can compose `EventBuffer<E>`. `DomainEventSource` returns the events as a borrowed slice in recording order. `DomainEventBuffer` can append, remove the first equal event or clear the buffer. A shared slice does not prevent interior mutation of the event itself. Event-sourced aggregates have their own commit protocol.

## Try the local candidate

Version `0.1.0` is available from source only. Add the following to the consuming crate's `Cargo.toml`, adjusting paths relative to that file.

```toml
[dependencies]
archprecept-contracts-domain = { path = "../ArchPrecept/src/rust/crates/archprecept-contracts-domain" }
```

[Choosing contracts and running the examples](https://github.com/YuChia-Wei/ArchPrecept/blob/main/docs/rust/contracts.md)
