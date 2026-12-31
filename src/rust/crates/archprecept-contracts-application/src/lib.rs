//! Application ports. Implementations supply their own error types and
//! async execution. No transport, executor or persistence provider is required.
#![doc=include_str!("../README.md")]
#![forbid(unsafe_code)]
#![deny(missing_docs)]

use archprecept_contracts_domain::{AggregateRoot, DomainEvent};

/// A single operation at the application's input boundary.
pub trait UseCase<Input> {
    /// Successful application result.
    type Output;
    /// Application failure returned to the caller.
    type Error;
    /// Execute the use case with its application input.
    fn execute(
        &self,
        input: Input,
    ) -> impl Future<Output = Result<Self::Output, Self::Error>> + Send;
}

/// Load a single aggregate by identity or save the supplied aggregate.
/// Queries, transaction ownership and bulk writes belong outside this port.
pub trait AggregateRepository<A: AggregateRoot> {
    /// Application-specific persistence failure.
    type Error;
    /// A missing aggregate is represented by `Ok(None)`.
    fn find_by_id(&self, id: &A::Id)
    -> impl Future<Output = Result<Option<A>, Self::Error>> + Send;
    /// Persist changes. A repository may acknowledge a successful commit on
    /// the aggregate. The port itself provides no transaction guarantees.
    fn save(&self, aggregate: &mut A) -> impl Future<Output = Result<(), Self::Error>> + Send;
}

/// Marker for a read-only port returning application-specific read models.
pub trait QueryRepository {}

/// Dispatch an ordered slice of domain events within an application.
pub trait DomainEventDispatcher<E: DomainEvent> {
    /// Error reported by the dispatcher.
    type Error;
    /// Dispatch these events. Clearing any source buffer is the caller's responsibility.
    fn dispatch(&self, events: &[E]) -> impl Future<Output = Result<(), Self::Error>> + Send;
}

/// A page of query results with metadata supplied by the query implementation.
/// The application chooses the indexing convention.
#[derive(Clone, Debug, Eq, PartialEq)]
pub struct PageResult<T> {
    items: Vec<T>,
    total_count: usize,
    page_index: usize,
    page_size: usize,
}

impl<T> PageResult<T> {
    /// Take ownership of the items in their supplied order. The caller
    /// validates counts, page size and the choice of zero- or one-based indexing.
    /// This constructor does not check that the metadata matches the items.
    pub fn new(items: Vec<T>, total_count: usize, page_index: usize, page_size: usize) -> Self {
        Self {
            items,
            total_count,
            page_index,
            page_size,
        }
    }
    /// Borrow this page in the supplied order. The slice does not prevent
    /// interior mutation of individual items.
    pub fn items(&self) -> &[T] {
        &self.items
    }
    /// Total matches across all pages.
    pub fn total_count(&self) -> usize {
        self.total_count
    }
    /// Page number supplied by the application.
    pub fn page_index(&self) -> usize {
        self.page_index
    }
    /// Requested number of items per page.
    pub fn page_size(&self) -> usize {
        self.page_size
    }
}
