using System.Collections.Immutable;
using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace ArchPrecept.Analyzers.Core;

/// <summary>
/// 檢查使用案例與處理常式如何取得相依物件、接收命令和查詢、公開應用程式操作，以及與訊息或傳輸框架互動。
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class UseCaseServiceProviderInjectionAnalyzer : DiagnosticAnalyzer
{
    /// <summary>建立使用案例與處理常式分析器。依各次編譯的規則設定及契約決定哪些型別受檢查。</summary>
    public UseCaseServiceProviderInjectionAnalyzer() { }

    /// <summary>
    /// 列出服務解析、命令與查詢混用、建立儲存庫、使用案例契約與相依，以及派送處理常式可回報的診斷。
    /// </summary>
    /// <value>包含 APDDD1002、APDDD1010、APDDD1011、APDDD1012、APDDD1015、APDDD1016 和 APDDD1017，可依規則組或個別設定啟用。</value>
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics =>
        ImmutableArray.Create(
            RuleDescriptors.UseCaseServiceProviderInjection,
            RuleDescriptors.UseCaseDependencyResolution,
            RuleDescriptors.MixedCommandQueryHandler,
            RuleDescriptors.UseCaseDirectRepositoryConstruction,
            RuleDescriptors.UseCaseContractShape,
            RuleDescriptors.UseCaseForbiddenDependency,
            RuleDescriptors.DispatchHandlerBoundary);

    /// <summary>
    /// 分別註冊型別宣告、物件建立與方法呼叫的檢查，允許並行執行並略過工具產生的程式碼。
    /// </summary>
    /// <param name="context">Roslyn 提供的分析註冊環境，用來指定要檢查的宣告或操作。</param>
    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterSymbolAction(AnalyzeNamedType, SymbolKind.NamedType);
        context.RegisterSyntaxNodeAction(AnalyzeObjectCreation, SyntaxKind.ObjectCreationExpression, SyntaxKind.ImplicitObjectCreationExpression);
        context.RegisterOperationAction(AnalyzeInvocation, OperationKind.Invocation);
    }

    /// <summary>
    /// 區分使用案例介面、具體實作及派送處理常式，再從成員宣告檢查相依來源與命令、查詢的分工。
    /// </summary>
    private static void AnalyzeNamedType(SymbolAnalysisContext context)
    {
        var type = (INamedTypeSymbol)context.Symbol;
        if (type.TypeKind == TypeKind.Interface && RoleClassifier.For(context.Compilation, context.Options).Is(type, "use-case"))
        {
            AnalyzeUseCaseContract(context, type);
            return;
        }

        if (type.TypeKind is not (TypeKind.Class or TypeKind.Struct) || !(RoleClassifier.For(context.Compilation, context.Options).Is(type, "use-case") || RoleClassifier.For(context.Compilation, context.Options).Is(type, "handler")))
        {
            return;
        }

        if (RoleClassifier.For(context.Compilation, context.Options).Is(type, "use-case"))
        {
            AnalyzeUseCaseImplementation(context, type);
        }

        if (RoleClassifier.For(context.Compilation, context.Options).Is(type, "dispatch-handler"))
        {
            AnalyzeDispatchHandler(context, type);
        }

        var handlesCommand = false;
        var handlesQuery = false;

        foreach (var member in type.GetMembers())
        {
            if (member.IsImplicitlyDeclared) continue;
            if (member is IFieldSymbol field)
            {
                ReportForbiddenMemberType(context, type, field.Type, field.Locations, field.Name);
                continue;
            }

            if (member is IPropertySymbol property)
            {
                ReportForbiddenMemberType(context, type, property.Type, property.Locations, property.Name);
                ReportInjectionAttributes(context, type, property);
                continue;
            }

            if (member is not IMethodSymbol method)
            {
                continue;
            }
            if (method.MethodKind is not (MethodKind.Ordinary or MethodKind.Constructor or MethodKind.ExplicitInterfaceImplementation)) continue;

            foreach (var parameter in method.Parameters)
            {
                ReportForbiddenMemberType(context, type, parameter.Type, parameter.Locations, parameter.Name);
            }

            if (method.Name is not "Handle" and not "HandleAsync" || method.Parameters.Length == 0)
            {
                continue;
            }

            handlesCommand |= RoleClassifier.For(context.Compilation, context.Options).Is(method.Parameters[0].Type, "command");
            handlesQuery |= RoleClassifier.For(context.Compilation, context.Options).Is(method.Parameters[0].Type, "query");
        }

        if (handlesCommand && handlesQuery)
        {
            DiagnosticReporting.Report(context,
                RuleDescriptors.MixedCommandQueryHandler,
                type.Locations[0],
                type.Name);
        }
    }

    /// <summary>
    /// 核對使用案例介面自行宣告與繼承的公開一般方法，確認只提供一個符合要求的 ExecuteAsync 操作。
    /// </summary>
    private static void AnalyzeUseCaseContract(SymbolAnalysisContext context, INamedTypeSymbol type)
    {
        var methods = RepositoryPortView.GetEffectiveMethods(type).ToArray();
        var executeMethods = methods.Where(method => method.Name == "ExecuteAsync").ToArray();

        if (executeMethods.Length != 1)
        {
            ReportUseCaseShape(context, type, "declare exactly one ExecuteAsync operation");
            return;
        }

        if (methods.Any(method => method.Name != "ExecuteAsync"))
        {
            ReportUseCaseShape(context, type, "must expose only its canonical ExecuteAsync operation");
        }

        AnalyzeExecuteAsyncShape(context, type, executeMethods[0]);
    }

    /// <summary>
    /// 核對非抽象使用案例的有效方法，確認只有一個 ExecuteAsync 實作，並檢查是否同時提供 Handle 或 HandleAsync 入口。
    /// </summary>
    private static void AnalyzeUseCaseImplementation(SymbolAnalysisContext context, INamedTypeSymbol type)
    {
        if (type.IsAbstract)
        {
            return;
        }

        var executeMethods = EffectiveImplementationMethods(type)
            .Where(method => method.Name == "ExecuteAsync" || method.ExplicitInterfaceImplementations.Any(contract => contract.Name == "ExecuteAsync"))
            .ToArray();
        if (executeMethods.Length != 1)
        {
            ReportUseCaseShape(context, type, "implement exactly one ExecuteAsync operation");
        }
        else
        {
            AnalyzeExecuteAsyncShape(context, type, executeMethods[0]);
        }

        if (EffectiveImplementationMethods(type)
            .Any(method => method.Name is "Handle" or "HandleAsync"
                || method.ExplicitInterfaceImplementations.Any(contract => contract.Name is "Handle" or "HandleAsync")))
        {
            ReportUseCaseShape(context, type, "must not also expose a Handler entry point");
        }

    }

    /// <summary>
    /// 檢查 ExecuteAsync 的執行個體方法簽章、非同步回傳型別、必要的取消權杖及業務輸入，並找出輸入或輸出帶入的傳輸型別。
    /// </summary>
    private static void AnalyzeExecuteAsyncShape(
        SymbolAnalysisContext context,
        INamedTypeSymbol type,
        IMethodSymbol method)
    {
        if (method.IsStatic || method.IsGenericMethod || method.Parameters.Any(parameter => parameter.RefKind != RefKind.None))
            ReportUseCaseShape(context, type, "ExecuteAsync must be an instance, non-generic operation with value parameters");
        if (!IsTask(method.ReturnType, context.Compilation))
        {
            ReportUseCaseShape(context, type, "ExecuteAsync must return Task or Task<T>");
        }
        else if (method.ReturnType is INamedTypeSymbol { IsGenericType: true } taskType
            && taskType.TypeArguments.Length == 1
            && ContainsTransport(taskType.TypeArguments[0], RoleClassifier.For(context.Compilation, context.Options), true))
        {
            ReportUseCaseShape(context, type, "HTTP, broker acknowledgement, or framework output is forbidden");
        }

        if (method.Parameters.Length == 0
            || !KnownSymbols.IsBcl(method.Parameters[method.Parameters.Length - 1].Type, context.Compilation, "System.Threading.CancellationToken")
            || method.Parameters[method.Parameters.Length - 1].IsOptional)
        {
            ReportUseCaseShape(context, type, "ExecuteAsync must end with a non-optional CancellationToken");
            return;
        }

        var inputParameters = method.Parameters.Take(method.Parameters.Length - 1).ToArray();
        if (inputParameters.Length > 1)
        {
            ReportUseCaseShape(context, type, "multiple input values require one dedicated Input object");
            return;
        }

        if (inputParameters.Any(parameter => ContainsTransport(parameter.Type, RoleClassifier.For(context.Compilation, context.Options), true)))
        {
            ReportUseCaseShape(context, type, "transport input or a directly exposed transport member is forbidden");
            return;
        }

        if (inputParameters.Length == 1
            && !IsStandardScalar(inputParameters[0].Type, context.Compilation)
            && !inputParameters[0].Type.Name.EndsWith("Input", System.StringComparison.Ordinal))
        {
            ReportUseCaseShape(context, type, "a non-scalar input type must use the Input suffix");
        }
    }

    /// <summary>
    /// 計算派送處理常式宣告的不同使用案例型別，另行檢查是否依賴儲存庫或領域服務。這項計數不代表實際呼叫次數。
    /// </summary>
    private static void AnalyzeDispatchHandler(SymbolAnalysisContext context, INamedTypeSymbol type)
    {
        var dependencies = DeclaredDependencies(type).ToArray();
        var useCaseDependencies = dependencies
            .Where(dependency => RoleClassifier.For(context.Compilation, context.Options).Is(dependency, "use-case"))
            .Distinct(SymbolEqualityComparer.Default)
            .Count();

        if (useCaseDependencies != 1)
        {
            DiagnosticReporting.Report(context,
                RuleDescriptors.DispatchHandlerBoundary,
                type.Locations[0],
                type.Name,
                "depend on exactly one Use Case");
        }

        if (dependencies.Any(dependency => RoleClassifier.For(context.Compilation, context.Options).Is(dependency, "repository") || RoleClassifier.For(context.Compilation, context.Options).Is(dependency, "domain-service")))
        {
            DiagnosticReporting.Report(context,
                RuleDescriptors.DispatchHandlerBoundary,
                type.Locations[0],
                type.Name,
                "must not depend on repositories or Domain services");
        }
    }

    /// <summary>
    /// 在使用案例型別的宣告位置回報不符合契約的原因，協助定位需要調整的操作或參數。
    /// </summary>
    private static void ReportUseCaseShape(
        SymbolAnalysisContext context,
        INamedTypeSymbol type,
        string detail)
    {
        DiagnosticReporting.Report(context,
            RuleDescriptors.UseCaseContractShape,
            type.Locations[0],
            type.Name,
            detail);
    }

    /// <summary>
    /// 辨識使用案例或處理常式直接建立的儲存庫，包含明寫型別與由目標型別推斷的物件建立運算式。
    /// </summary>
    private static void AnalyzeObjectCreation(SyntaxNodeAnalysisContext context)
    {
        var creation = (BaseObjectCreationExpressionSyntax)context.Node;
        var containingType = context.ContainingSymbol?.ContainingType;
        if (containingType is null || !(RoleClassifier.For(context.Compilation, context.Options).Is(containingType, "use-case") || RoleClassifier.For(context.Compilation, context.Options).Is(containingType, "handler")))
        {
            return;
        }

        var createdType = context.SemanticModel.GetTypeInfo(creation, context.CancellationToken).Type;
        if (createdType is null || !RoleClassifier.For(context.Compilation, context.Options).Is(createdType, "repository"))
        {
            return;
        }

        DiagnosticReporting.Report(context,
            RuleDescriptors.UseCaseDirectRepositoryConstruction,
            creation is ObjectCreationExpressionSyntax explicitCreation ? explicitCreation.Type.GetLocation() : creation.GetLocation(),
            containingType.Name,
            createdType.Name);
    }

    /// <summary>
    /// 檢查欄位、屬性和參數是否直接使用服務提供者或服務定位器。若所屬型別是使用案例，也檢查不允許的相依角色。
    /// </summary>
    private static void ReportForbiddenMemberType(
        SymbolAnalysisContext context,
        INamedTypeSymbol containingType,
        ITypeSymbol memberType,
        ImmutableArray<Location> locations,
        string memberName)
    {
        var location = locations.Length > 0 ? locations[0] : containingType.Locations[0];
        var classifier = RoleClassifier.For(context.Compilation, context.Options);
        if (classifier.Is(containingType, "use-case") && classifier.IsForbiddenUseCaseDependency(memberType))
            DiagnosticReporting.Report(context, RuleDescriptors.UseCaseForbiddenDependency, location, containingType.Name, memberType.Name);
        if (KnownSymbols.IsBcl(memberType, context.Compilation, "System.IServiceProvider"))
        {
            DiagnosticReporting.Report(context,
                RuleDescriptors.UseCaseServiceProviderInjection,
                location,
                containingType.Name);
        }
        else if (classifier.Is(memberType, "service-locator"))
        {
            DiagnosticReporting.Report(context,
                RuleDescriptors.UseCaseDependencyResolution,
                location,
                containingType.Name,
                memberName);
        }
    }

    /// <summary>
    /// 核對屬性是否標有平台提供的 InjectAttribute 或 FromServicesAttribute，避免誤報自行宣告的同名屬性。
    /// </summary>
    private static void ReportInjectionAttributes(
        SymbolAnalysisContext context,
        INamedTypeSymbol containingType,
        IPropertySymbol property)
    {
        foreach (var attribute in property.GetAttributes())
        {
            var attributeType = attribute.AttributeClass;
            if (!KnownSymbols.IsPlatform(attributeType, context.Compilation, "Microsoft.AspNetCore.Components.InjectAttribute", "Microsoft.AspNetCore.Components")
                && !KnownSymbols.IsPlatform(attributeType, context.Compilation, "Microsoft.AspNetCore.Mvc.FromServicesAttribute", "Microsoft.AspNetCore.Mvc.Core"))
            {
                continue;
            }

            DiagnosticReporting.Report(context,
                RuleDescriptors.UseCaseDependencyResolution,
                property.Locations[0],
                containingType.Name,
                attributeType!.Name);
        }
    }

    /// <summary>
    /// 確認回傳型別是平台的 Task 或 帶結果型別的泛型 Task，排除同名的自訂型別和其他非同步型別。
    /// </summary>
    private static bool IsTask(ITypeSymbol type, Compilation compilation) =>
        KnownSymbols.IsBcl(type, compilation, "System.Threading.Tasks.Task")
        || KnownSymbols.IsBcl(type, compilation, "System.Threading.Tasks.Task`1");

    /// <summary>
    /// 辨識可單獨傳給 ExecuteAsync 的標準純量，例如數值、字串、識別碼與指定的日期時間型別。
    /// </summary>
    private static bool IsStandardScalar(ITypeSymbol type, Compilation compilation)
    {
        return type.SpecialType is SpecialType.System_Boolean
            or SpecialType.System_Byte
            or SpecialType.System_SByte
            or SpecialType.System_Int16
            or SpecialType.System_UInt16
            or SpecialType.System_Int32
            or SpecialType.System_UInt32
            or SpecialType.System_Int64
            or SpecialType.System_UInt64
            or SpecialType.System_Single
            or SpecialType.System_Double
            or SpecialType.System_Decimal
            or SpecialType.System_Char
            or SpecialType.System_String
            || new[] { "System.Guid", "System.DateTime", "System.DateTimeOffset", "System.DateOnly", "System.TimeOnly" }
                .Any(metadataName => KnownSymbols.IsBcl(type, compilation, metadataName));
    }

    /// <summary>
    /// 檢查型別、陣列元素和泛型引數是否包含傳輸型別，並依要求檢查一層公開執行個體欄位與屬性。遇到已走訪型別或超過深度上限就停止。
    /// </summary>
    private static bool ContainsTransport(ITypeSymbol type, RoleClassifier classifier, bool inspectMembers,
        HashSet<ITypeSymbol>? visited = null, int depth = 0)
    {
        visited ??= new HashSet<ITypeSymbol>(SymbolEqualityComparer.Default);
        if (depth > 8 || !visited.Add(type)) return false;
        if (classifier.Is(type, "transport")) return true;
        if (type is IArrayTypeSymbol array) return ContainsTransport(array.ElementType, classifier, inspectMembers, visited, depth + 1);
        if (type is not INamedTypeSymbol named) return false;
        if (named.TypeArguments.Any(argument => ContainsTransport(argument, classifier, inspectMembers, visited, depth + 1))) return true;
        return inspectMembers && RoleClassifier.TypeClosure(named).OfType<INamedTypeSymbol>()
            .SelectMany(candidate => candidate.GetMembers())
            .Where(member => !member.IsStatic && member.DeclaredAccessibility == Accessibility.Public)
            .Any(member => member switch
            {
                IPropertySymbol property => ContainsTransport(property.Type, classifier, false, visited, depth + 1),
                IFieldSymbol field => ContainsTransport(field.Type, classifier, false, visited, depth + 1),
                _ => false
            });
    }

    /// <summary>合併可見的一般方法與介面實作，排除已被覆寫或由相同簽章隱藏的基底方法，避免重複計算同一入口。</summary>
    private static IEnumerable<IMethodSymbol> EffectiveImplementationMethods(INamedTypeSymbol type)
    {
        var contracts = type.AllInterfaces.SelectMany(contract => contract.GetMembers().OfType<IMethodSymbol>())
            .Select(type.FindImplementationForInterfaceMember).OfType<IMethodSymbol>();
        var methods = RepositoryPortView.GetEffectiveMethods(type).Concat(contracts)
            .Distinct<IMethodSymbol>(SymbolEqualityComparer.Default).ToArray();
        return methods.Where(method => !methods.Any(other => Overrides(other, method) || HidesSameSignature(other, method)));
    }

    /// <summary>核對公開方法的名稱、泛型參數個數、參數型別及傳遞方式，判斷衍生類別是否隱藏了相同簽章的基底方法。</summary>
    private static bool HidesSameSignature(IMethodSymbol candidate, IMethodSymbol baseMethod)
    {
        if (candidate.DeclaredAccessibility != Accessibility.Public || baseMethod.DeclaredAccessibility != Accessibility.Public
            || candidate.Name != baseMethod.Name || candidate.Arity != baseMethod.Arity
            || candidate.Parameters.Length != baseMethod.Parameters.Length) return false;
        for (var index = 0; index < candidate.Parameters.Length; index++)
            if (candidate.Parameters[index].RefKind != baseMethod.Parameters[index].RefKind
                || !SymbolEqualityComparer.Default.Equals(candidate.Parameters[index].Type, baseMethod.Parameters[index].Type)) return false;
        for (var parent = candidate.ContainingType.BaseType; parent is not null; parent = parent.BaseType)
            if (SymbolEqualityComparer.Default.Equals(parent, baseMethod.ContainingType)) return true;
        return false;
    }

    /// <summary>沿候選方法的覆寫關係往上查找，確認它是否覆寫指定的基底方法。</summary>
    private static bool Overrides(IMethodSymbol candidate, IMethodSymbol baseMethod)
    {
        for (var current = candidate.OverriddenMethod; current is not null; current = current.OverriddenMethod)
            if (SymbolEqualityComparer.Default.Equals(current, baseMethod)) return true;
        return false;
    }

    /// <summary>列出型別明確宣告的欄位型別、屬性型別與方法參數型別，作為派送處理常式相依檢查的依據。</summary>
    private static IEnumerable<ITypeSymbol> DeclaredDependencies(INamedTypeSymbol type) =>
        type.GetMembers().Where(member => !member.IsImplicitlyDeclared).SelectMany(member => member switch
        {
            IFieldSymbol field => new[] { field.Type },
            IPropertySymbol property => new[] { property.Type },
            IMethodSymbol method => method.Parameters.Select(parameter => parameter.Type),
            _ => Enumerable.Empty<ITypeSymbol>()
        });

    /// <summary>依呼叫的接收物件或目標方法的宣告型別，找出使用案例對其他使用案例、傳輸框架或訊息匯流排的呼叫，略過同型別的呼叫。</summary>
    private static void AnalyzeInvocation(OperationAnalysisContext context)
    {
        var invocation = (IInvocationOperation)context.Operation;
        var owner = context.ContainingSymbol.ContainingType;
        var classifier = RoleClassifier.For(context.Compilation, context.Options);
        if (owner is null || !classifier.Is(owner, "use-case")) return;
        var dependency = invocation.Instance?.Type ?? invocation.TargetMethod.ContainingType;
        if (SymbolEqualityComparer.Default.Equals(dependency, owner) || !classifier.IsForbiddenUseCaseDependency(dependency)) return;
        DiagnosticReporting.Report(context, RuleDescriptors.UseCaseForbiddenDependency, invocation.Syntax.GetLocation(), owner.Name, dependency.Name);
    }
}
