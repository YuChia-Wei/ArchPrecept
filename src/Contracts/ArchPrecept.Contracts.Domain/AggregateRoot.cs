namespace ArchPrecept.Contracts.Domain;

/// <summary>
/// 為聚合根提供識別碼、版本和暫存領域事件的集合。
/// </summary>
/// <typeparam name="TId">聚合根識別碼的型別。</typeparam>
/// <remarks>衍生類別負責維護聚合的業務規則。儲存端須自行處理交易與並行寫入。</remarks>
public abstract class AggregateRoot<TId>
    : BufferedDomainEntity<TId>, IAggregateRoot<TId> where TId : notnull
{
    /// <summary>
    /// 以指定識別碼初始化聚合根。
    /// </summary>
    /// <param name="id">聚合根識別碼。</param>
    /// <exception cref="ArgumentNullException"><paramref name="id"/> 為 null。</exception>
    protected AggregateRoot(TId id) : base(id)
    {
    }

    /// <summary>
    /// 讓物件關聯對應工具或反序列化程序先建立聚合根，再指派識別碼。
    /// </summary>
    /// <remarks>重建完成前須經由 Id setter 指派識別碼；提早讀取 Id 會擲回 InvalidOperationException。</remarks>
    protected AggregateRoot()
    {
    }

    /// <summary>
    /// 取得聚合根的版本，或由衍生類別設定版本。
    /// </summary>
    /// <value>由領域模型或儲存轉接器維護的版本，初始為零。</value>
    /// <remarks>加入領域事件時，版本不會自動遞增。儲存端須自行驗證預期版本。</remarks>
    public int Version { get; protected set; }
}
