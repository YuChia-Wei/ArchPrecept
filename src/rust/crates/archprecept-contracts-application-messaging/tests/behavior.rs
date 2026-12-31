use archprecept_contracts_application_messaging::{
    IntegrationEventPublisher, IntegrationMessageDelivery,
};
use archprecept_contracts_messaging::IntegrationEvent;
use std::{
    pin::pin,
    sync::atomic::{AtomicUsize, Ordering},
    task::{Context, Poll, Waker},
    time::SystemTime,
};

struct Opened;
impl IntegrationEvent for Opened {
    fn occurred_on(&self) -> SystemTime {
        SystemTime::UNIX_EPOCH
    }
}

struct FailingPublisher(AtomicUsize);
impl IntegrationEventPublisher<Opened> for FailingPublisher {
    type Error = &'static str;
    async fn publish(&self, _: &Opened) -> Result<(), Self::Error> {
        self.0.fetch_add(1, Ordering::Relaxed);
        Err("unavailable")
    }
}

#[test]
fn default_delivery_delegates_once_and_propagates_failure() {
    let publisher = FailingPublisher(AtomicUsize::new(0));
    let metadata = IntegrationMessageDelivery {
        message_id: [3; 16],
        partition_key: Some("store".into()),
    };
    let mut call = pin!(publisher.publish_with_delivery(&Opened, metadata));
    let mut cx = Context::from_waker(Waker::noop());
    assert_eq!(call.as_mut().poll(&mut cx), Poll::Ready(Err("unavailable")));
    assert_eq!(publisher.0.load(Ordering::Relaxed), 1);
}
