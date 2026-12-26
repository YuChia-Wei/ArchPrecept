namespace ArchPrecept.Contracts.Domain;

/// <summary>
/// 管理領域實體的識別碼，並在尚未指派識別碼時拒絕讀取。
/// </summary>
/// <typeparam name="TId">實體識別碼的型別。</typeparam>
/// <remarks>識別碼由領域建構子或重建程序指派。本基底只拒絕 null，不判斷零值、空字串或識別碼的業務有效性。
/// 基底只管理實例的識別碼。</remarks>
public abstract class DomainEntity<TId>
    : IDomainEntity<TId> where TId : notnull
{
    private TId? _identityValue;
    private bool _hasIdentity;

    /// <summary>
    /// 以指定識別碼初始化領域實體。
    /// </summary>
    /// <param name="id">實體識別碼。</param>
    /// <exception cref="ArgumentNullException"><paramref name="id"/> 為 null。</exception>
    protected DomainEntity(TId id)
    {
        Id = id;
    }

    /// <summary>
    /// 讓物件關聯對應工具或反序列化程序先建立實體，再指派識別碼。
    /// </summary>
    /// <remarks>重建程序須經由 <see cref="Id"/> 屬性指派識別碼，再將實例交給業務程式。
    /// 也可改用接收識別碼的建構子。重建時不支援直接寫入私有欄位。</remarks>
    protected DomainEntity()
    {
    }

    /// <summary>
    /// 取得實體識別碼，或由衍生類別在建立或重建實體時指派識別碼。
    /// </summary>
    /// <value>已明確指派且非 null 的識別碼；值型別的 default 值不代表尚未指派。</value>
    /// <exception cref="InvalidOperationException">尚未指派識別碼便讀取此屬性。</exception>
    /// <exception cref="ArgumentNullException">嘗試指派 null。</exception>
    /// <remarks>衍生類別可在重建實體或套用建立事件時指派識別碼。
    /// 識別碼一旦指派，領域模型就應維持同一個實體的身分。</remarks>
    public TId Id
    {
        get => _hasIdentity && _identityValue is not null
            ? _identityValue
            : throw new InvalidOperationException("Entity identity has not been assigned.");
        protected set
        {
            ArgumentNullException.ThrowIfNull(value);
            _identityValue = value;
            _hasIdentity = true;
        }
    }
}
