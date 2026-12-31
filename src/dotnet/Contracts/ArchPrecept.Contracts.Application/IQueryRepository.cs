namespace ArchPrecept.Contracts.Application;

/// <summary>
/// 將應用程式的儲存庫介面標記為唯讀查詢，實際的查詢方法由衍生介面定義。
/// </summary>
/// <remarks>查詢應回傳讀取用的資料模型，避免提供寫入方法或回傳可修改的實體與聚合根。
/// 即使方法簽章符合規則，仍須檢查實作是否會修改資料。快照與交易隔離由儲存端負責。</remarks>
public interface IQueryRepository
{
}
