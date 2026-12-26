namespace ArchPrecept.Contracts.Messaging;

/// <summary>
/// 將型別標記為跨系統傳送的請求訊息。接收端自行決定如何執行請求。
/// </summary>
/// <remarks>這個介面只描述訊息的用途。請求與回應如何配對、如何取消、序列化及確認交付，須由雙方的轉接器另行約定。</remarks>
public interface IRequestContract
{
}
