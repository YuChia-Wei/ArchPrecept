namespace ArchPrecept.Contracts.Application.Messaging;

/// <summary>
/// 保存整合事件的訊息識別碼與選用的分割鍵。重試同一筆訊息時，請沿用這兩個值。
/// </summary>
/// <param name="MessageId">同一邏輯訊息跨重試維持不變的識別碼；不在此處產生或驗證。</param>
/// <param name="PartitionKey">選用的分割鍵；null 表示未指定，由轉接器決定傳送位置。</param>
/// <remarks>比較兩筆傳遞參數是否相等時，會同時比較訊息識別碼與分割鍵。複製及解構時也會保留這兩個值。
/// 這個型別只保存傳遞參數。如何排除重複訊息、排序、分割及確認交付，由傳輸實作負責。</remarks>
public sealed record IntegrationMessageDelivery(Guid MessageId, string? PartitionKey = null)
{
    /// <summary>取得或於初始化時指定跨重試維持穩定的訊息識別碼。</summary>
    /// <value>由呼叫端提供的 MessageId；不驗證 Guid.Empty，也不在複製時產生新值。</value>
    public Guid MessageId { get; init; } = MessageId;

    /// <summary>取得或於初始化時指定選用的分割鍵。</summary>
    /// <value>呼叫端提供的 PartitionKey；null 表示未指定。</value>
    public string? PartitionKey { get; init; } = PartitionKey;
}
