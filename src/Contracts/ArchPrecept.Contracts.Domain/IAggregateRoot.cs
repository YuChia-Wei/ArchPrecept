namespace ArchPrecept.Contracts.Domain;

/// <summary>
/// 將領域實體標記為聚合根，讓儲存庫能讀取它的識別碼和版本。
/// 聚合根負責維護聚合內的業務規則。
/// </summary>
/// <typeparam name="TId">聚合根識別碼的型別。</typeparam>
/// <remarks>儲存庫實作負責保存資料、比對版本及處理交易。介面本身無法阻止其他實例同時寫入。</remarks>
public interface IAggregateRoot<out TId>
    : IDomainEntity<TId> where TId : notnull
{
    /// <summary>
    /// 取得聚合根目前的版本，供儲存時比對是否有其他寫入。
    /// </summary>
    /// <value>版本如何遞增、如何與儲存端比對，由聚合根與儲存庫的實作約定。</value>
    int Version { get; }
}
