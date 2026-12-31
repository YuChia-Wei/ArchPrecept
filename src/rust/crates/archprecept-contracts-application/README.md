# archprecept-contracts-application

Implement `UseCase<Input>` for one application operation. Its `execute` method returns a `Send` future with an application-defined result and error. Choose an executor and a cancellation policy in the host.

Use `AggregateRepository<A>` to load by `&A::Id` or save through `&mut A`. A missing aggregate returns `Ok(None)`. A storage failure returns `Err`. Confirm a version only after the write succeeds. Transaction boundaries stay with the application and storage adapter.

Define read operations on your own interface and mark it with `QueryRepository`. `PageResult` preserves the supplied order and metadata. The caller chooses how to number pages and validates the counts.

```rust
use archprecept_contracts_application::PageResult;

let page = PageResult::new(vec![7, 4], 10, 0, 2);
assert_eq!(page.items(), &[7, 4]);
assert_eq!(page.total_count(), 10);
```

`DomainEventDispatcher<E>` takes a borrowed slice of events. The caller decides when to dispatch and when it is safe to clear an ordinary event buffer. Dispatching does not commit an event-sourced aggregate.

## Try the local candidate

Version `0.1.0` is available from source only. Add the following to the consuming crate's `Cargo.toml`, adjusting paths relative to that file. This crate depends on `archprecept-contracts-domain`. Include it directly when importing its traits in your own code.

```toml
[dependencies]
archprecept-contracts-application = { path = "../ArchPrecept/src/rust/crates/archprecept-contracts-application" }
```

[Choosing contracts and running the examples](https://github.com/YuChia-Wei/ArchPrecept/blob/main/docs/rust/contracts.md)
