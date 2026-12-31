# archprecept-contracts-application-messaging

Publish integration events through a transport-neutral application port.
The default `publish_with_delivery` forwards once to `publish` and ignores
metadata. Override it when delivery IDs or partitioning matter. Retries,
outbox persistence and delivery guarantees belong to the adapter.

```rust
use archprecept_contracts_application_messaging::IntegrationMessageDelivery;

let delivery = IntegrationMessageDelivery {
    message_id: [7; 16],
    partition_key: Some("orders".into()),
};
assert_eq!(delivery.partition_key.as_deref(), Some("orders"));
```

[ArchPrecept source and documentation](https://github.com/YuChia-Wei/ArchPrecept)
