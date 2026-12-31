# archprecept-contracts-application-messaging

Use `IntegrationEventPublisher<E>` when an application needs to publish a typed event without choosing a broker. The caller supplies the event by reference. The adapter chooses an error type and returns a `Send` future. Handle failures before acknowledging the operation.

The default `publish_with_delivery` calls `publish` once and drops the delivery metadata. Override it to use the 16-byte message identifier or partition key. Keeping the same identifier across retries, persisting an outbox and deduplicating messages are application and adapter responsibilities.

```rust
use archprecept_contracts_application_messaging::IntegrationMessageDelivery;

let delivery = IntegrationMessageDelivery {
    message_id: [7; 16],
    partition_key: Some("orders".into()),
};
assert_eq!(delivery.partition_key.as_deref(), Some("orders"));
```

The example builds the metadata only. The application supplies its own unique identifier in production.

## Try the local candidate

Version `0.1.0` is available from source only. Add the following to the consuming crate's `Cargo.toml`, adjusting paths relative to that file. This crate depends on `archprecept-contracts-messaging`. Include it directly when importing its traits in your own code.

```toml
[dependencies]
archprecept-contracts-application-messaging = { path = "../ArchPrecept/src/rust/crates/archprecept-contracts-application-messaging" }
archprecept-contracts-messaging = { path = "../ArchPrecept/src/rust/crates/archprecept-contracts-messaging" }
```

[Choosing contracts and running the examples](https://github.com/YuChia-Wei/ArchPrecept/blob/main/docs/rust/contracts.md)
