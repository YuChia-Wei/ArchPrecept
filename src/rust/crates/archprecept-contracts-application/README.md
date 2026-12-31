# archprecept-contracts-application

Define use cases, aggregate repositories, query ports and domain event
dispatchers without choosing a transport or an async runtime.
`AggregateRepository<A>` uses the identity type of the aggregate and
exposes only load-by-ID and save. Applications choose their own error types.

```rust
use archprecept_contracts_application::PageResult;

let page = PageResult::new(vec![7, 4], 10, 0, 2);
assert_eq!(page.items(), &[7, 4]);
assert_eq!(page.total_count(), 10);
```

[ArchPrecept source and documentation](https://github.com/YuChia-Wei/ArchPrecept)
