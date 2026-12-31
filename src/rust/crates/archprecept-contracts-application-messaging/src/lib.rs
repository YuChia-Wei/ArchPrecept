//! Application-side publishing port. Brokers, retries, delivery guarantees
//! and outbox persistence are responsibilities of the adapter and application.
#![doc=include_str!("../README.md")]
#![forbid(unsafe_code)]
#![deny(missing_docs)]

use archprecept_contracts_messaging::IntegrationEvent;

/// Per-message delivery metadata supplied separately from the payload.
#[derive(Clone, Debug, Eq, PartialEq)]
pub struct IntegrationMessageDelivery {
    /// Stable delivery identifier assigned by the caller.
    pub message_id: [u8; 16],
    /// Optional partition key interpreted by the adapter.
    pub partition_key: Option<String>,
}

/// An application port for publishing an integration event.
pub trait IntegrationEventPublisher<E: IntegrationEvent> {
    /// Failure returned to the caller without an implicit retry.
    type Error;
    /// Publish a borrowed event and return the adapter's result. Success is
    /// defined by the adapter and does not imply that a consumer processed it.
    fn publish(&self, event: &E) -> impl Future<Output = Result<(), Self::Error>> + Send;
    /// The default delegates once to [Self::publish] and ignores metadata.
    /// Override this method when the adapter must preserve the ID or partition.
    fn publish_with_delivery(
        &self,
        event: &E,
        _delivery: IntegrationMessageDelivery,
    ) -> impl Future<Output = Result<(), Self::Error>> + Send {
        self.publish(event)
    }
}
