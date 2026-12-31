# archprecept-contracts-domain

Implement domain identity and aggregate versioning on your own models.
Use `ValueObject` with Rust equality and hashing. `DomainEventSource` exposes
an ordered slice. An ordinary entity can own an `EventBuffer`.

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

[ArchPrecept source and documentation](https://github.com/YuChia-Wei/ArchPrecept)
