use archprecept_contracts_application::PageResult;

#[test]
fn preserves_the_querys_order_total_and_page_convention() {
    let result = PageResult::new(vec!["b", "a"], 17, 0, 2);
    assert_eq!(result.items(), ["b", "a"]);
    assert_eq!(
        (
            result.total_count(),
            result.page_index(),
            result.page_size()
        ),
        (17, 0, 2)
    );
}
