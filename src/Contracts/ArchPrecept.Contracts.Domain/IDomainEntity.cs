namespace ArchPrecept.Contracts.Domain;

/// <summary>
/// 提供領域實體的識別碼，讓呼叫端能辨認同一個實體。
/// 即使其他屬性改變，同一個實體仍應沿用原本的識別碼。
/// </summary>
/// <typeparam name="TId">實體識別碼的型別。</typeparam>
/// <remarks>此介面只要求能讀取識別碼，如何產生識別碼由實作者決定。</remarks>
public interface IDomainEntity<out TId> where TId : notnull
{
    /// <summary>
    /// 取得實體的識別碼。
    /// </summary>
    /// <value>已指派且不為 null 的識別碼。實作可以拒絕在重建完成前讀取。</value>
    TId Id { get; }
}
