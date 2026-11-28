using ArchPrecept.Contracts.Messaging;

namespace ArchPrecept.Contracts.Application.Messaging;

/// <summary>
/// 定義應用程式向外發布整合事件的連接埠，由外層轉接器實作。
/// </summary>
/// <remarks>
/// 呼叫端保有事件所有權，在發布作業完成前須維持事件內容穩定。
/// 工作完成表示 adapter 所定義的接受界線。錯誤依 adapter 契約傳遞。
/// 此契約不依賴特定 broker、組態來源或傳輸實作。
/// 介面沒有 <see cref="CancellationToken"/>。取消、重試、持久化及交付保證須由 adapter 明確定義，
/// 包含 broker acknowledgement、交易與 exactly-once 語意。
/// </remarks>
public interface IIntegrationEventPublisher
{
    /// <summary>
    /// 將整合事件交給發布 adapter。
    /// </summary>
    /// <param name="integrationEvent">欲發布的整合事件。</param>
    /// <returns>代表 adapter 發布作業的工作。</returns>
    Task PublishAsync(IIntegrationEvent integrationEvent);

    /// <summary>
    /// 使用穩定的傳遞中繼資料發布整合事件。
    /// </summary>
    /// <remarks>
    /// 預設實作委派至單參數版本，不處理中繼資料，以保留既有實作相容性。
    /// 需要去重或分割語意的轉接器必須自行實作此多載；呼叫成功不代表已提供這些保證。
    /// </remarks>
    /// <param name="integrationEvent">欲發布的整合事件；不複製內容。</param>
    /// <param name="delivery">呼叫端提供的穩定 MessageId 及選用 PartitionKey。</param>
    /// <returns>預設為單參數發布作業的工作；覆寫時依 adapter 的完成語意。</returns>
    Task PublishAsync(IIntegrationEvent integrationEvent, IntegrationMessageDelivery delivery)
    {
        return PublishAsync(integrationEvent);
    }
}
