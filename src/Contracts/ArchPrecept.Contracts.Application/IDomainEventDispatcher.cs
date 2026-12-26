using ArchPrecept.Contracts.Domain;

namespace ArchPrecept.Contracts.Application;

/// <summary>
/// 讓應用程式將領域事件交給同一程序內的事件處理器。
/// </summary>
/// <remarks>
/// 實作決定如何呼叫處理器。應用程式與轉接器須約定何時清除事件、如何重試及處理失敗。
/// 如需透過訊息代理程式交付事件、使用交易式寄件匣（Outbox）或保證只處理一次，須另外設計傳遞方式與資料庫交易。
/// </remarks>
public interface IDomainEventDispatcher
{
    /// <summary>
    /// 將傳入的領域事件分派給目前程序中對應的事件處理器。
    /// </summary>
    /// <param name="events">要分派的領域事件集合。</param>
    /// <param name="ct">取消非同步作業的權杖。</param>
    /// <returns>代表非同步分派作業的工作。</returns>
    /// <remarks>呼叫端在分派期間不得修改傳入序列或事件；介面不複製事件，也不規定處理順序。
    /// 實作決定如何回報取消與例外。取消時部分處理器可能已執行，先前完成的操作不會自動復原。</remarks>
    Task DispatchAsync(IEnumerable<IDomainEvent> events, CancellationToken ct = default);
}
