using Microsoft.CodeAnalysis;

namespace ArchPrecept.Analyzers.Core;

internal static class RuleDescriptors
{
    internal static readonly DiagnosticDescriptor RepositoryQueryMethod = RuleCatalog.Descriptor("APDDD1001");
    internal static readonly DiagnosticDescriptor UseCaseServiceProviderInjection = RuleCatalog.Descriptor("APDDD1002");
    internal static readonly DiagnosticDescriptor AggregateInfrastructureDependency = RuleCatalog.Descriptor("APDDD1003");
    internal static readonly DiagnosticDescriptor ControllerApiAttribute = RuleCatalog.Descriptor("APDDD1004");
    internal static readonly DiagnosticDescriptor ControllerPersistenceAccess = RuleCatalog.Descriptor("APDDD1005");
    internal static readonly DiagnosticDescriptor ControllerDirectConstruction = RuleCatalog.Descriptor("APDDD1006");
    internal static readonly DiagnosticDescriptor MapperMustBeStatic = RuleCatalog.Descriptor("APDDD1007");
    internal static readonly DiagnosticDescriptor MapperForbiddenDependency = RuleCatalog.Descriptor("APDDD1008");
    internal static readonly DiagnosticDescriptor EventSourcedAggregateDirectMutation = RuleCatalog.Descriptor("APDDD1009");
    internal static readonly DiagnosticDescriptor UseCaseDependencyResolution = RuleCatalog.Descriptor("APDDD1010");
    internal static readonly DiagnosticDescriptor MixedCommandQueryHandler = RuleCatalog.Descriptor("APDDD1011");
    internal static readonly DiagnosticDescriptor UseCaseDirectRepositoryConstruction = RuleCatalog.Descriptor("APDDD1012");
    internal static readonly DiagnosticDescriptor ProjectionWriteOperation = RuleCatalog.Descriptor("APDDD1013");
    internal static readonly DiagnosticDescriptor ControllerForbiddenDependency = RuleCatalog.Descriptor("APDDD1014");
    internal static readonly DiagnosticDescriptor UseCaseContractShape = RuleCatalog.Descriptor("APDDD1015");
    internal static readonly DiagnosticDescriptor UseCaseForbiddenDependency = RuleCatalog.Descriptor("APDDD1016");
    internal static readonly DiagnosticDescriptor DispatchHandlerBoundary = RuleCatalog.Descriptor("APDDD1017");
    internal static readonly DiagnosticDescriptor ValueObjectMutableState = RuleCatalog.Descriptor("APDDD1018");
    internal static readonly DiagnosticDescriptor ValueObjectEntityReference = RuleCatalog.Descriptor("APDDD1019");
    internal static readonly DiagnosticDescriptor AdapterPersistenceExposure = RuleCatalog.Descriptor("APDDD1020");
    internal static readonly DiagnosticDescriptor AdapterEncapsulation = RuleCatalog.Descriptor("APDDD1021");
    internal static readonly DiagnosticDescriptor DeliveryPersistenceAccess = RuleCatalog.Descriptor("APDDD1022");
    internal static readonly DiagnosticDescriptor DeliveryDirectConstruction = RuleCatalog.Descriptor("APDDD1023");
    internal static readonly DiagnosticDescriptor DeliveryForbiddenDependency = RuleCatalog.Descriptor("APDDD1024");
    internal static readonly DiagnosticDescriptor EntitySetter = RuleCatalog.Descriptor("APDDD1025");
    internal static readonly DiagnosticDescriptor EntityMutableCollection = RuleCatalog.Descriptor("APDDD1026");
    internal static readonly DiagnosticDescriptor EntityExternalWrite = RuleCatalog.Descriptor("APDDD1027");
    internal static readonly DiagnosticDescriptor EntityInitializer = RuleCatalog.Descriptor("APDDD1028");
    internal static readonly DiagnosticDescriptor EntityCurrentTime = RuleCatalog.Descriptor("APDDD1029");
    internal static readonly DiagnosticDescriptor EntityClockDependency = RuleCatalog.Descriptor("APDDD1030");
    internal static readonly DiagnosticDescriptor EntityClockParameter = RuleCatalog.Descriptor("APDDD1031");
    internal static readonly DiagnosticDescriptor EntityIoDependency = RuleCatalog.Descriptor("APDDD1032");
}
