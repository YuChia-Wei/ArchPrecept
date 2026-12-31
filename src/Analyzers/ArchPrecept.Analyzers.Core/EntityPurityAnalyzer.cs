using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace ArchPrecept.Analyzers.Core;

/// <summary>檢查實體與聚合根何處取得現在時間、接收時鐘或依賴外部服務，並指出宣告為非同步的領域操作。</summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class EntityPurityAnalyzer : DiagnosticAnalyzer
{
    /// <summary>辨識平台 System.Net.Http 組件時比對的公開金鑰權杖，用以排除參考組件中與 HttpClient 同名的其他型別。</summary>
    private static readonly byte[] HttpAssemblyPublicKeyToken = { 0xb0, 0x3f, 0x5f, 0x7f, 0x11, 0xd5, 0x0a, 0x3a };
    /// <summary>實體不應直接依賴的儲存庫與訊息傳遞角色。只有明確的契約依據才會觸發這項檢查。</summary>
    private static readonly string[] IoRoles =
    {
        "repository", "aggregate-repository", "query-repository", "compatibility-repository", "generic-repository",
        "bus", "domain-event-dispatcher", "integration-event-publisher", "outbox-port"
    };

    /// <summary>建立實體相依性分析器。每次編譯會依啟用的規則選擇要檢查的宣告與操作。</summary>
    public EntityPurityAnalyzer() { }

    /// <summary>列出讀取時間、持有時鐘、方法接收時鐘、外部服務與非同步操作，以及評估範圍的診斷。</summary>
    /// <value>APDDD1029 到 APDDD1032 涵蓋時間與外部服務相依，APDDD0002 另記錄指定方法的時鐘參數評估狀態。</value>
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => ImmutableArray.Create(
        RuleDescriptors.EntityCurrentTime, RuleDescriptors.EntityClockDependency,
        RuleDescriptors.EntityClockParameter, RuleDescriptors.EntityIoDependency, ConfigurationCoverageAnalyzer.Coverage);

    /// <summary>依規則註冊時間讀取、成員宣告和區域變數檢查。針對設定要求追蹤的實體，另記錄方法參數是否已完成評估。</summary>
    /// <param name="context">Roslyn 提供的分析註冊環境，用來指定要檢查的宣告或操作。</param>
    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterCompilationStartAction(start =>
        {
            var classifier = RoleClassifier.For(start.Compilation, start.Options);
            if (classifier.MayAnalyze("APDDD1029"))
                start.RegisterOperationAction(c => AnalyzeTimeRead(c, classifier), OperationKind.PropertyReference, OperationKind.Invocation);
            if (classifier.MayAnalyze("APDDD1030") || classifier.MayAnalyze("APDDD1031")
                || classifier.MayAnalyze("APDDD1032"))
            {
                var expected = ExpectedClockTargets(start.Compilation, classifier);
                start.RegisterSymbolAction(c => AnalyzeMember(c, classifier, expected), SymbolKind.Field, SymbolKind.Property, SymbolKind.Method);
            }
            if (classifier.MayAnalyze("APDDD1032"))
                start.RegisterSyntaxNodeAction(c => AnalyzeLocal(c, classifier), SyntaxKind.VariableDeclarator,
                    SyntaxKind.SingleVariableDesignation, SyntaxKind.ForEachStatement, SyntaxKind.CatchDeclaration);
        });
    }

    /// <summary>辨識實體內實際取得現在時間的屬性存取與方法呼叫，排除只在 nameof 運算式中取得名稱的情況。</summary>
    private static void AnalyzeTimeRead(OperationAnalysisContext context, RoleClassifier classifier)
    {
        var owner = context.ContainingSymbol.ContainingType;
        if (!IsEntityOwner(classifier, owner)) return;
        ISymbol? member = context.Operation switch
        {
            IPropertyReferenceOperation reference when IsCurrentTimeProperty(reference.Property, context.Compilation) => reference.Property,
            IInvocationOperation call when IsTimeProviderRead(call.TargetMethod, context.Compilation) => call.TargetMethod,
            _ => null
        };
        if (member is null) return;
        for (var parent = context.Operation.Parent; parent is not null; parent = parent.Parent)
            if (parent is INameOfOperation) return;
        DiagnosticReporting.Report(context, RuleDescriptors.EntityCurrentTime, context.Operation.Syntax.GetLocation(),
            owner!.Name, member.ToDisplayString());
    }

    /// <summary>比對平台 DateTime 的 Now、UtcNow、Today 及 DateTimeOffset 的 Now、UtcNow 靜態屬性。</summary>
    private static bool IsCurrentTimeProperty(IPropertySymbol property, Compilation compilation) =>
        property.IsStatic && property.Name is "Now" or "UtcNow" or "Today"
        && (property.ContainingType.SpecialType == SpecialType.System_DateTime
            || property.Name != "Today" && KnownSymbols.IsBcl(property.ContainingType, compilation, "System.DateTimeOffset"));

    /// <summary>沿覆寫關係確認無參數的 GetUtcNow 或 GetLocalNow 來自平台 TimeProvider，排除自訂的同名方法。</summary>
    private static bool IsTimeProviderRead(IMethodSymbol method, Compilation compilation)
    {
        if (method.Name is not ("GetUtcNow" or "GetLocalNow") || method.Parameters.Length != 0 || method.IsStatic) return false;
        while (method.OverriddenMethod is { } overridden) method = overridden;
        return KnownSymbols.IsBcl(method.ContainingType, compilation, "System.TimeProvider");
    }

    /// <summary>從設定要求追蹤的型別中，挑出角色明確且已啟用時鐘參數檢查的實體和聚合根。</summary>
    private static IReadOnlyDictionary<ISymbol, (string Type, RoleMatch Match)> ExpectedClockTargets(
        Compilation compilation, RoleClassifier classifier)
    {
        var targets = new Dictionary<ISymbol, (string, RoleMatch)>(SymbolEqualityComparer.Default);
        var config = classifier.Configuration;
        var id = RuleDescriptors.EntityClockParameter.Id;
        if (!classifier.MayAnalyze(id)
            || compilation.Options.SpecificDiagnosticOptions.TryGetValue(id, out var option) && option == ReportDiagnostic.Suppress)
            return targets;
        foreach (var expected in config.Expected)
        {
            if (expected.Value is not ("entity" or "aggregate")
                || compilation.GetTypeByMetadataName(expected.Key) is not { } type
                || !classifier.IsEnabled(id, type)) continue;
            var match = classifier.Match(type, expected.Value);
            if (match.Confidence == "high") targets[type] = (expected.Key, match);
        }
        return targets;
    }

    /// <summary>判斷方法是否由開發者明確宣告、具有參數，且屬一般方法或明確介面實作。</summary>
    internal static bool HasClockParameterTargets(IMethodSymbol method) =>
        !method.IsImplicitlyDeclared && method.MethodKind is (MethodKind.Ordinary or MethodKind.ExplicitInterfaceImplementation)
        && method.Parameters.Length != 0;

    /// <summary>區分建構子與一般方法的時鐘參數，檢查成員的外部相依和方法的非同步宣告，避免將記錄型別的主要建構子參數與對應的自動屬性重複計算。</summary>
    private static void AnalyzeMember(SymbolAnalysisContext context, RoleClassifier classifier,
        IReadOnlyDictionary<ISymbol, (string Type, RoleMatch Match)> expected)
    {
        var member = context.Symbol;
        if (member.IsImplicitlyDeclared || !IsEntityOwner(classifier, member.ContainingType)) return;
        switch (member)
        {
            case IFieldSymbol field:
                CheckDependency(context, classifier, field, field.Type, false);
                break;
            case IPropertySymbol property when !property.IsIndexer:
                // 位置 record 的建構式參數已在相同位置回報。
                if (!property.DeclaringSyntaxReferences.Any(r => r.GetSyntax(context.CancellationToken) is ParameterSyntax))
                    CheckDependency(context, classifier, property, property.Type, false);
                break;
            case IMethodSymbol method when method.MethodKind is MethodKind.Constructor or MethodKind.Ordinary or MethodKind.ExplicitInterfaceImplementation:
                var ordinary = method.MethodKind != MethodKind.Constructor;
                foreach (var parameter in method.Parameters)
                    CheckDependency(context, classifier, parameter, parameter.Type, ordinary);
                if (HasClockParameterTargets(method) && expected.TryGetValue(method.ContainingType, out var target))
                    ReportClockEvaluation(context, method, target.Type, target.Match);
                if (ordinary && (method.IsAsync || IsTask(method.ReturnType, context.Compilation)))
                    DiagnosticReporting.Report(context, RuleDescriptors.EntityIoDependency, method.Locations[0],
                        method.ContainingType.Name, method.ToDisplayString());
                break;
        }
    }

    /// <summary>逐一回報指定方法的時鐘參數評估狀態。若參數型別無法解析，則標為未評估。檔案中已停用的檢查不回報狀態。</summary>
    private static void ReportClockEvaluation(SymbolAnalysisContext context, IMethodSymbol method, string type, RoleMatch match)
    {
        var location = method.Locations[0];
        var id = RuleDescriptors.EntityClockParameter.Id;
        if (location.SourceTree is not { } tree || ConfigurationCoverageAnalyzer.IsDisabledInTree(
            context.Compilation, context.Options, tree, id, context.CancellationToken)) return;
        var unresolved = method.Parameters.Any(parameter => parameter.Type.TypeKind == TypeKind.Error);
        var reason = unresolved ? "unresolved parameter type" : "checked method parameters for TimeProvider";
        context.ReportDiagnostic(ConfigurationCoverageAnalyzer.Status(location, type, match.Role, id,
            unresolved ? "not-evaluated" : "evaluated", method.ToDisplayString() + ": " + reason, match, scopeKind: "member"));
    }

    /// <summary>依宣告位置選擇時鐘相依或方法參數診斷，並獨立判斷同一型別是否也提供外部服務。</summary>
    private static void CheckDependency(SymbolAnalysisContext context, RoleClassifier classifier,
        ISymbol declaration, ITypeSymbol type, bool methodParameter)
    {
        var location = declaration.Locations[0];
        if (IsClock(type, context.Compilation))
            DiagnosticReporting.Report(context, methodParameter ? RuleDescriptors.EntityClockParameter : RuleDescriptors.EntityClockDependency,
                location, declaration.ContainingType.Name, type.ToDisplayString());
        if (IsIoDependency(type, context.Compilation, classifier))
            DiagnosticReporting.Report(context, RuleDescriptors.EntityIoDependency, location,
                declaration.ContainingType.Name, type.ToDisplayString());
    }

    /// <summary>檢查宣告型別、繼承關係與泛型條件約束，判斷它是否為 TimeProvider 或其衍生型別。</summary>
    private static bool IsClock(ITypeSymbol type, Compilation compilation) =>
        RoleClassifier.TypeClosure(type).Any(t => t.Name == "TimeProvider" && KnownSymbols.IsBcl(t, compilation, "System.TimeProvider"));

    /// <summary>辨識平台提供的 Task 與 ValueTask，以及各自帶有一個結果型別引數的泛型形式。</summary>
    private static bool IsTask(ITypeSymbol type, Compilation compilation) =>
        type is INamedTypeSymbol named && named.Name is "Task" or "ValueTask" && named.Arity <= 1
        && KnownSymbols.IsBcl(named, compilation, "System.Threading.Tasks." + named.MetadataName);

    /// <summary>判斷型別是否具備可確認的儲存庫或訊息傳遞角色，或屬於平台 HttpClient 的繼承關係。</summary>
    private static bool IsIoDependency(ITypeSymbol type, Compilation compilation, RoleClassifier classifier) =>
        IoRoles.Any(role => classifier.Match(type, role).Confidence == "high")
        || RoleClassifier.TypeClosure(type).Any(t => IsHttpClient(t, compilation));

    /// <summary>核對外部組件名稱、公開金鑰權杖與型別定義，避免把專案自行宣告的同名型別誤認為平台 HttpClient。</summary>
    private static bool IsHttpClient(ITypeSymbol type, Compilation compilation)
    {
        if (type.Name != "HttpClient" || type.ContainingAssembly is not { } assembly) return false;
        return assembly.Identity.Name == "System.Net.Http"
            && assembly.Identity.PublicKeyToken.SequenceEqual(HttpAssemblyPublicKeyToken)
            && !SymbolEqualityComparer.Default.Equals(assembly, compilation.Assembly)
            && SymbolEqualityComparer.Default.Equals(type.OriginalDefinition, assembly.GetTypeByMetadataName("System.Net.Http.HttpClient"));
    }

    /// <summary>確認受檢成員直接隸屬於有明確實體或聚合根角色的類別或結構，包含記錄型別。</summary>
    private static bool IsEntityOwner(RoleClassifier classifier, INamedTypeSymbol? owner) =>
        owner?.TypeKind is TypeKind.Class or TypeKind.Struct && EntityRuleFacts.IsEntity(classifier, owner);

    /// <summary>從語意模型取得區域變數明示或推斷的型別，在宣告處指出已辨識的外部服務相依。</summary>
    private static void AnalyzeLocal(SyntaxNodeAnalysisContext context, RoleClassifier classifier)
    {
        var owner = context.ContainingSymbol?.ContainingType;
        if (!IsEntityOwner(classifier, owner)) return;
        if (context.SemanticModel.GetDeclaredSymbol(context.Node, context.CancellationToken) is ILocalSymbol local
            && IsIoDependency(local.Type, context.Compilation, classifier))
            DiagnosticReporting.Report(context, RuleDescriptors.EntityIoDependency, local.Locations[0],
                owner!.Name, local.Type.ToDisplayString());
    }
}
