namespace ArchPrecept.Contracts.Messaging;

/// <summary>
/// 記錄其他系統或有界上下文需要知道的業務事實，以及這件事發生的時間。
/// </summary>
/// <remarks>
/// 事件建立者須提供能穩定序列化的資料，並維持內容不變。發布、重試、排除重複訊息與交付確認由傳輸實作負責。
/// </remarks>
public interface IIntegrationEvent
{
    /// <summary>
    /// 取得業務事件發生的時間，這個時間可能早於訊息送出的時間。
    /// </summary>
    /// <value>事件建立者提供的發生時間；時區與序列化格式由交換契約決定。</value>
    DateTime OccurredOn { get; }
}
