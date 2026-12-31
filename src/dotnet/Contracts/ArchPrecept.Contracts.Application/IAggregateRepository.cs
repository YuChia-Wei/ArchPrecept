using ArchPrecept.Contracts.Domain;

namespace ArchPrecept.Contracts.Application;

/// <summary>
/// 讓應用程式依識別碼載入單一聚合根，執行領域操作後再儲存變更。
/// </summary>
/// <typeparam name="TAggregate">儲存庫負責載入與儲存的聚合根型別。</typeparam>
/// <typeparam name="TId">聚合根識別碼的型別。</typeparam>
/// <remarks>需要依條件篩選、排序、分頁或只取出部分欄位時，請另外定義查詢介面。
/// 儲存庫實作決定如何新增或更新資料、附加事件，以及如何處理交易、並行寫入與事件提交。</remarks>
public interface IAggregateRepository<TAggregate, in TId>
    where TAggregate : IAggregateRoot<TId>
    where TId : notnull
{
    /// <summary>
    /// 依識別碼載入聚合根。找不到時回傳 <see langword="null"/>。
    /// </summary>
    /// <param name="id">聚合根識別碼。</param>
    /// <param name="cancellationToken">取消非同步作業的權杖。</param>
    /// <returns>找到的聚合根；找不到時為 <see langword="null" />。</returns>
    /// <remarks>載入後仍須依聚合根目前的狀態檢查業務規則。儲存庫實作決定是否快取、追蹤變更，以及如何回報取消或讀取失敗。</remarks>
    Task<TAggregate?> FindByIdAsync(
        TId id,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// 非同步保存聚合根的狀態變更。
    /// </summary>
    /// <param name="aggregate">要保存的聚合根。</param>
    /// <param name="cancellationToken">取消非同步作業的權杖。</param>
    /// <returns>代表非同步保存作業的工作。</returns>
    /// <remarks>多個聚合根是否一起提交、何時發布或清除待處理事件，由實作另行約定。即使呼叫端收到取消通知，資料仍可能已經寫入。</remarks>
    Task SaveAsync(
        TAggregate aggregate,
        CancellationToken cancellationToken = default);
}

/// <summary>
/// 讓既有儲存庫沿用 IDomainRepository 名稱，提供與 IAggregateRepository 相同的載入及儲存功能。
/// </summary>
/// <typeparam name="TAggregate">儲存庫負責載入與儲存的聚合根型別。</typeparam>
/// <typeparam name="TId">聚合根識別碼的型別。</typeparam>
/// <remarks>此介面沒有增加直接編輯個別實體或依條件查詢的方法。</remarks>
public interface IDomainRepository<TAggregate, in TId>
    : IAggregateRepository<TAggregate, TId>
    where TAggregate : IAggregateRoot<TId>
    where TId : notnull
{
}
