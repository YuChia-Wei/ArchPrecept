using ArchPrecept.Contracts.Messaging;

namespace ArchPrecept.Contracts.Application.Messaging;

/// <summary>
/// 讓應用程式透過轉接器向其他系統發布整合事件。
/// </summary>
/// <remarks>
/// 呼叫端保有事件所有權，在發布作業完成前須維持事件內容穩定。
/// 發布作業何時算完成、如何回報錯誤，由轉接器定義。作業完成時，接收端可能還沒收到事件。
/// 此介面不指定訊息代理程式、設定來源或傳輸方式。
/// 介面沒有 <see cref="CancellationToken"/>。轉接器須說明如何處理取消與重試、是否保存訊息、
/// 是否等待訊息代理程式確認，以及能否提供交易或只處理一次的保證。
/// </remarks>
public interface IIntegrationEventPublisher
{
    /// <summary>
    /// 將整合事件交給發布轉接器，傳遞方式由轉接器決定。
    /// </summary>
    /// <param name="integrationEvent">欲發布的整合事件。</param>
    /// <returns>代表轉接器發布作業的非同步工作。</returns>
    Task PublishAsync(IIntegrationEvent integrationEvent);

    /// <summary>
    /// 發布整合事件時一併傳入訊息識別碼與選用的分割鍵。預設實作會忽略這兩個值。
    /// </summary>
    /// <remarks>
    /// 預設實作只將事件傳給單一參數的 PublishAsync。
    /// 若要依訊息識別碼排除重複訊息或依分割鍵決定傳送位置，轉接器須自行實作這個多載。
    /// </remarks>
    /// <param name="integrationEvent">欲發布的整合事件；不複製內容。</param>
    /// <param name="delivery">呼叫端提供的穩定 MessageId 及選用 PartitionKey。</param>
    /// <returns>預設回傳單一參數多載的非同步工作。若轉接器另有實作，完成條件由該實作定義。</returns>
    Task PublishAsync(IIntegrationEvent integrationEvent, IntegrationMessageDelivery delivery)
    {
        return PublishAsync(integrationEvent);
    }
}
