using ArchPrecept.Contracts.Domain;

namespace ArchPrecept.Contracts.Domain.EventSourcing;

/// <summary>讓儲存端讀取聚合根的識別碼、版本與待提交事件，並在寫入成功後通知聚合根。</summary>
/// <typeparam name="TId">聚合根的非 null 識別碼型別。</typeparam>
/// <remarks>DomainEvents 依套用順序列出尚待附加的事件。Version 計算已重播或確認的事件。
/// 同一實例在儲存期間應由單一呼叫端使用；重播及狀態轉換由聚合擁有。</remarks>
public interface IESAggregateRoot<out TId> : IAggregateRoot<TId>, IDomainEventSource where TId : notnull
{
    /// <summary>在整批事件寫入成功後，更新聚合根的版本並清空待提交事件。此方法不會寫入事件儲存區。</summary>
    /// <param name="committedVersion">儲存成功後的事件總數，應等於原 Version 加上待提交事件數。</param>
    /// <exception cref="InvalidOperationException">版本不符、正在轉換或實例已失效。</exception>
    /// <exception cref="OverflowException">事件總數超出 Int32 範圍。</exception>
    /// <remarks>儲存端須在同一個原子操作中核對預期版本並附加整批事件。若無法確定寫入結果，請先查證再呼叫此方法。</remarks>
    void MarkChangesAsCommitted(int committedVersion);
}
