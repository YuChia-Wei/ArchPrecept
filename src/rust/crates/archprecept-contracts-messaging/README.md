# archprecept-contracts-messaging

Transport-neutral data contracts for requests and integration events.
Serialization, routing and delivery are application decisions.

```rust
use archprecept_contracts_messaging::IntegrationEvent;
use std::time::SystemTime;

struct Opened(SystemTime);
impl IntegrationEvent for Opened {
    fn occurred_on(&self) -> SystemTime { self.0 }
}
```

[ArchPrecept source and documentation](https://github.com/YuChia-Wei/ArchPrecept)
