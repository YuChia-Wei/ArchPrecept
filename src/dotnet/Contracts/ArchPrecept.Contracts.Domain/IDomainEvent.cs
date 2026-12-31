namespace ArchPrecept.Contracts.Domain;

/// <summary>
/// 用識別碼與發生時間描述一件已發生的領域事件。
/// 具體事件型別負責記錄發生了什麼事，例如哪一筆訂單已取消。
/// </summary>
/// <remarks>事件建立者負責提供識別碼並維持事件內容不變。介面不會自動產生識別碼，也不會排除重複事件。</remarks>
public interface IDomainEvent
{
    /// <summary>
    /// 取得這筆事件的識別碼，讓接收端能辨識重複收到的事件。
    /// </summary>
    /// <value>同一筆事件再次傳送時應沿用原識別碼。接收端須自行避免重複處理。</value>
    Guid EventId { get; }

    /// <summary>
    /// 取得領域事件實際發生的時間。
    /// </summary>
    /// <value>由建立者決定的事件時間；本介面不強制 DateTime.Kind 或提供時鐘。</value>
    DateTime OccurredOn { get; }
}
