//! Message data contracts with no delivery or serialization dependencies.
#![doc=include_str!("../README.md")]
#![forbid(unsafe_code)]
#![deny(missing_docs)]

use std::time::SystemTime;

/// A request shared between participants.
pub trait RequestContract {}

/// An integration event with a producer-provided occurrence time.
pub trait IntegrationEvent {
    /// The time of the event, independent of publication or receipt time.
    fn occurred_on(&self) -> SystemTime;
}
