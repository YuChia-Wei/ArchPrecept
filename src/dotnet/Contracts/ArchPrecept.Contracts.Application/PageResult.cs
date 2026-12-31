namespace ArchPrecept.Contracts.Application;

/// <summary>
/// 提供這一頁的查詢資料、符合條件的總筆數、頁碼及每頁筆數。
/// </summary>
/// <typeparam name="TItem">分頁項目型別。</typeparam>
/// <remarks>保留呼叫端提供的清單參考，不複製項目或驗證分頁數值。頁碼從零或一開始由查詢介面約定。
/// 原始清單或項目仍可能被修改。需要保留查詢當下的資料時，請先建立快照。</remarks>
public sealed class PageResult<TItem>
{
    /// <summary>
    /// 用查詢端提供的資料和分頁資訊建立結果。
    /// </summary>
    /// <param name="items">當前頁面的資料集合。</param>
    /// <param name="totalCount">符合條件的總筆數。</param>
    /// <param name="pageIndex">頁碼索引。</param>
    /// <param name="pageSize">每頁筆數。</param>
    /// <remarks>直接保存參數，未執行範圍或一致性驗證；查詢端須先確認各項資料彼此一致。</remarks>
    public PageResult(IReadOnlyList<TItem> items, int totalCount, int pageIndex, int pageSize)
    {
        Items = items;
        TotalCount = totalCount;
        PageIndex = pageIndex;
        PageSize = pageSize;
    }

    /// <summary>
    /// 取得當前頁面的資料集合。
    /// </summary>
    /// <value>建構時提供的清單參考。</value>
    public IReadOnlyList<TItem> Items { get; }

    /// <summary>
    /// 取得符合條件的總筆數。
    /// </summary>
    /// <value>呼叫端提供的總筆數，不由 Items.Count 推算。</value>
    public int TotalCount { get; }

    /// <summary>
    /// 取得查詢端指定的頁碼索引。
    /// </summary>
    /// <value>呼叫端提供的索引；起算方式由查詢介面約定。</value>
    public int PageIndex { get; }

    /// <summary>
    /// 取得查詢要求的每頁筆數。這一頁實際傳回的筆數可能較少。
    /// </summary>
    /// <value>呼叫端提供的分頁大小，不限制 Items.Count。</value>
    public int PageSize { get; }
}
