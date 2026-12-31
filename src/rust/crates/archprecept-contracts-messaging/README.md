# archprecept-contracts-messaging

Use `RequestContract` as a marker on a request shared by participants. Implement `IntegrationEvent` to expose the producer's occurrence time. Preserve the original time when retrying a delivery. The consumer can record a separate receipt time.

```rust
use archprecept_contracts_messaging::IntegrationEvent;
use std::time::SystemTime;

struct Opened(SystemTime);
impl IntegrationEvent for Opened {
    fn occurred_on(&self) -> SystemTime { self.0 }
}
```

This crate has no serialization or delivery dependency. Define the wire format, routing and retry policy in the application. Add `archprecept-contracts-application-messaging` separately if you need a publisher interface.

## Try the local candidate

Version `0.1.0` is available from source only. Add the following to the consuming crate's `Cargo.toml`, adjusting paths relative to that file.

```toml
[dependencies]
archprecept-contracts-messaging = { path = "../ArchPrecept/src/rust/crates/archprecept-contracts-messaging" }
```

[Choosing contracts and running the examples](https://github.com/YuChia-Wei/ArchPrecept/blob/main/docs/rust/contracts.md)
