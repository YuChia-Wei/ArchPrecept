using Microsoft.CodeAnalysis;

namespace ArchPrecept.Analyzers.Core;

/// <summary>依診斷編號從規則目錄取得各項檢查共用的診斷描述，讓訊息與預設嚴重性保持一致。</summary>
internal static class RuleDescriptors
{
    /// <summary>指出聚合根儲存庫的載入與儲存簽章、相容契約或查詢介面不符合規則的位置。</summary>
    internal static readonly DiagnosticDescriptor RepositoryQueryMethod = RuleCatalog.Descriptor("APDDD1001");
    /// <summary>指出使用案例或處理常式直接以 IServiceProvider 宣告成員或參數的位置。</summary>
    internal static readonly DiagnosticDescriptor UseCaseServiceProviderInjection = RuleCatalog.Descriptor("APDDD1002");
    /// <summary>指出實體或聚合根直接引用 DbContext 或其他已辨識資料庫內容型別的位置。</summary>
    internal static readonly DiagnosticDescriptor AggregateInfrastructureDependency = RuleCatalog.Descriptor("APDDD1003");
    /// <summary>指出缺少有效 ApiControllerAttribute 的具體控制器。</summary>
    internal static readonly DiagnosticDescriptor ControllerApiAttribute = RuleCatalog.Descriptor("APDDD1004");
    /// <summary>指出控制器直接使用資料庫內容物件或呼叫已知寫入方法的位置。</summary>
    internal static readonly DiagnosticDescriptor ControllerPersistenceAccess = RuleCatalog.Descriptor("APDDD1005");
    /// <summary>指出控制器自行建立處理常式或使用案例的運算式。</summary>
    internal static readonly DiagnosticDescriptor ControllerDirectConstruction = RuleCatalog.Descriptor("APDDD1006");
    /// <summary>指出未宣告為靜態類別的物件對應器。</summary>
    internal static readonly DiagnosticDescriptor MapperMustBeStatic = RuleCatalog.Descriptor("APDDD1007");
    /// <summary>指出物件對應器對儲存庫、使用案例或處理常式的型別參考。</summary>
    internal static readonly DiagnosticDescriptor MapperForbiddenDependency = RuleCatalog.Descriptor("APDDD1008");
    /// <summary>指出事件溯源聚合根在指定的事件轉換方法之外直接改寫自身狀態的位置。</summary>
    internal static readonly DiagnosticDescriptor EventSourcedAggregateDirectMutation = RuleCatalog.Descriptor("APDDD1009");
    /// <summary>指出使用案例或處理常式對服務定位器的相依，或以平台屬性要求注入服務的位置。</summary>
    internal static readonly DiagnosticDescriptor UseCaseDependencyResolution = RuleCatalog.Descriptor("APDDD1010");
    /// <summary>指出同時以 Handle 或 HandleAsync 接收命令和查詢的型別。</summary>
    internal static readonly DiagnosticDescriptor MixedCommandQueryHandler = RuleCatalog.Descriptor("APDDD1011");
    /// <summary>指出使用案例或處理常式自行建立儲存庫的運算式。</summary>
    internal static readonly DiagnosticDescriptor UseCaseDirectRepositoryConstruction = RuleCatalog.Descriptor("APDDD1012");
    /// <summary>指出讀取端投影直接呼叫已知持久化寫入方法的位置。</summary>
    internal static readonly DiagnosticDescriptor ProjectionWriteOperation = RuleCatalog.Descriptor("APDDD1013");
    /// <summary>指出控制器建構子直接接收受限制服務的參數，符合純查詢例外者除外。</summary>
    internal static readonly DiagnosticDescriptor ControllerForbiddenDependency = RuleCatalog.Descriptor("APDDD1014");
    /// <summary>說明使用案例介面或實作的操作數量、ExecuteAsync 簽章或輸入輸出型別不符合哪一項要求。</summary>
    internal static readonly DiagnosticDescriptor UseCaseContractShape = RuleCatalog.Descriptor("APDDD1015");
    /// <summary>指出使用案例對其他使用案例、傳輸框架或訊息匯流排的直接相依與呼叫。</summary>
    internal static readonly DiagnosticDescriptor UseCaseForbiddenDependency = RuleCatalog.Descriptor("APDDD1016");
    /// <summary>說明派送處理常式依賴的使用案例型別數量是否符合要求，以及是否直接依賴儲存庫或領域服務。</summary>
    internal static readonly DiagnosticDescriptor DispatchHandlerBoundary = RuleCatalog.Descriptor("APDDD1017");
    /// <summary>指出值物件中仍可改寫的成員或可變集合，並列出到達該狀態的路徑。</summary>
    internal static readonly DiagnosticDescriptor ValueObjectMutableState = RuleCatalog.Descriptor("APDDD1018");
    /// <summary>指出值物件從哪個成員或容器元素持有實體或聚合根。</summary>
    internal static readonly DiagnosticDescriptor ValueObjectEntityReference = RuleCatalog.Descriptor("APDDD1019");
    /// <summary>指出轉接器透過公開欄位、屬性或契約以外的方法直接暴露的持久化型別。</summary>
    internal static readonly DiagnosticDescriptor AdapterPersistenceExposure = RuleCatalog.Descriptor("APDDD1020");
    /// <summary>指出其他組件能夠存取並繼承的具體轉接器。</summary>
    internal static readonly DiagnosticDescriptor AdapterEncapsulation = RuleCatalog.Descriptor("APDDD1021");
    /// <summary>指出 gRPC 服務或背景服務直接使用資料庫內容物件或呼叫寫入方法的位置。</summary>
    internal static readonly DiagnosticDescriptor DeliveryPersistenceAccess = RuleCatalog.Descriptor("APDDD1022");
    /// <summary>指出 gRPC 服務或背景服務自行建立處理常式或使用案例的運算式。</summary>
    internal static readonly DiagnosticDescriptor DeliveryDirectConstruction = RuleCatalog.Descriptor("APDDD1023");
    /// <summary>指出 gRPC 服務或背景服務從建構子直接取得受限制服務的參數。</summary>
    internal static readonly DiagnosticDescriptor DeliveryForbiddenDependency = RuleCatalog.Descriptor("APDDD1024");
    /// <summary>指出實體中允許一般呼叫端在初始化後直接寫入的屬性或索引子。</summary>
    internal static readonly DiagnosticDescriptor EntitySetter = RuleCatalog.Descriptor("APDDD1025");
    /// <summary>指出實體透過公開欄位或屬性提供可變集合的位置，即使集合參考本身無法重新指派。</summary>
    internal static readonly DiagnosticDescriptor EntityMutableCollection = RuleCatalog.Descriptor("APDDD1026");
    /// <summary>指出實體外部直接改寫既有實體欄位或屬性的操作。</summary>
    internal static readonly DiagnosticDescriptor EntityExternalWrite = RuleCatalog.Descriptor("APDDD1027");
    /// <summary>指出在允許的建立或重建位置之外，以初始化器逐項設定新實體的運算式。</summary>
    internal static readonly DiagnosticDescriptor EntityInitializer = RuleCatalog.Descriptor("APDDD1028");
    /// <summary>指出實體透過平台屬性或時鐘方法直接取得現在時間的位置。</summary>
    internal static readonly DiagnosticDescriptor EntityCurrentTime = RuleCatalog.Descriptor("APDDD1029");
    /// <summary>指出實體透過欄位、屬性或建構子參數依賴平台時鐘的宣告。</summary>
    internal static readonly DiagnosticDescriptor EntityClockDependency = RuleCatalog.Descriptor("APDDD1030");
    /// <summary>指出實體方法接收 TimeProvider 或其衍生型別的參數，供開發者考慮改傳時間值。</summary>
    internal static readonly DiagnosticDescriptor EntityClockParameter = RuleCatalog.Descriptor("APDDD1031");
    /// <summary>指出實體直接依賴外部服務或宣告非同步方法的位置。非同步宣告本身無法證明實際存取了外部資源。</summary>
    internal static readonly DiagnosticDescriptor EntityIoDependency = RuleCatalog.Descriptor("APDDD1032");
}
