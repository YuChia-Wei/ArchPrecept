namespace ArchPrecept.Contracts.Domain;

/// <summary>讓領域實體依序記錄、移除或清空待處理的領域事件。</summary>
/// <typeparam name="TId">實體識別碼的型別。</typeparam>
/// <remarks>實例由單一呼叫端管理。傳遞、持久化及清除時機由應用程式決定。</remarks>
public abstract class BufferedDomainEntity<TId> : DomainEntity<TId>, IDomainEventBuffer where TId : notnull
{
    private readonly List<IDomainEvent> _domainEvents = new();

    /// <summary>以指定的識別碼建立實體，待處理的事件集合起初為空。</summary>
    /// <param name="id">非 null 的領域識別碼。</param>
    /// <exception cref="ArgumentNullException"><paramref name="id"/> 為 null。</exception>
    protected BufferedDomainEntity(TId id) : base(id) { }

    /// <summary>讓重建程序先建立實體，再指派識別碼。</summary>
    protected BufferedDomainEntity() { }

    /// <summary>
    /// 取得尚待處理的領域事件唯讀集合。
    /// </summary>
    /// <value>依加入順序呈現事件。新增或移除事件時，已取得的檢視也會跟著更新。</value>
    /// <remarks>集合保留原本的事件物件。呼叫端須維持事件內容不變，並在清除集合前確認處理結果。</remarks>
    public IReadOnlyCollection<IDomainEvent> DomainEvents => _domainEvents.AsReadOnly();

    /// <summary>
    /// 將領域事件加入待處理集合。
    /// </summary>
    /// <param name="domainEvent">要加入的領域事件。</param>
    /// <remarks>保留傳入物件參考，允許重複事件；不發布事件或驗證其內容。</remarks>
    public void AddDomainEvent(IDomainEvent domainEvent)
    {
        _domainEvents.Add(domainEvent);
    }

    /// <summary>
    /// 移除待處理集合中第一筆與指定事件相等的領域事件。
    /// </summary>
    /// <param name="domainEvent">要移除的領域事件。</param>
    /// <remarks>依預設相等性移除第一個相符項目；不存在時不變更集合，不撤銷事件的業務效果。</remarks>
    public void RemoveDomainEvent(IDomainEvent domainEvent)
    {
        _domainEvents.Remove(domainEvent);
    }

    /// <summary>
    /// 清除所有待處理的領域事件。
    /// </summary>
    /// <remarks>只清除此實例的事件集合；呼叫端負責決定何時已完成事件處理。</remarks>
    public void ClearDomainEvents()
    {
        _domainEvents.Clear();
    }
}
