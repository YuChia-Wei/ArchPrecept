using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace ArchPrecept.Analyzers.Core;

/// <summary>檢查 Entity 的目前時間讀取、時鐘相依，以及已辨識的 I/O 或非同步方法。</summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class EntityPurityAnalyzer : DiagnosticAnalyzer
{
    private static readonly byte[] HttpAssemblyPublicKeyToken = { 0xb0, 0x3f, 0x5f, 0x7f, 0x11, 0xd5, 0x0a, 0x3a };
    private static readonly string[] IoRoles =
    {
        "repository", "aggregate-repository", "query-repository", "compatibility-repository", "generic-repository",
        "bus", "domain-event-dispatcher", "integration-event-publisher", "outbox-port"
    };

    /// <summary>建立以 consumer 編譯符號為準的 Entity 分析器。</summary>
    public EntityPurityAnalyzer() { }

    /// <summary>取得純度規則與方法參數評估證據的描述項。</summary>
    /// <value>目前時間、時鐘相依、方法時鐘參數、I/O 與範圍診斷。</value>
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => ImmutableArray.Create(
        RuleDescriptors.EntityCurrentTime, RuleDescriptors.EntityClockDependency,
        RuleDescriptors.EntityClockParameter, RuleDescriptors.EntityIoDependency, ConfigurationCoverageAnalyzer.Coverage);

    /// <summary>依規則設定註冊語意運算、成員及區域變數檢查。</summary>
    /// <param name="context">由 Roslyn 提供的註冊環境。</param>
    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterCompilationStartAction(start =>
        {
            var classifier = RoleClassifier.For(start.Compilation, start.Options);
            if (classifier.Configuration.IsEnabled("APDDD1029"))
                start.RegisterOperationAction(c => AnalyzeTimeRead(c, classifier), OperationKind.PropertyReference, OperationKind.Invocation);
            if (classifier.Configuration.IsEnabled("APDDD1030") || classifier.Configuration.IsEnabled("APDDD1031")
                || classifier.Configuration.IsEnabled("APDDD1032"))
            {
                var expected = ExpectedClockTargets(start.Compilation, classifier);
                start.RegisterSymbolAction(c => AnalyzeMember(c, classifier, expected), SymbolKind.Field, SymbolKind.Property, SymbolKind.Method);
            }
            if (classifier.Configuration.IsEnabled("APDDD1032"))
                start.RegisterSyntaxNodeAction(c => AnalyzeLocal(c, classifier), SyntaxKind.VariableDeclarator,
                    SyntaxKind.SingleVariableDesignation, SyntaxKind.ForEachStatement, SyntaxKind.CatchDeclaration);
        });
    }

    /// <summary>在最內層所屬 Entity 中找出實際讀取時間的符號，略過 nameof。</summary>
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

    /// <summary>辨識 DateTime 與 DateTimeOffset 定義的目前時間屬性。</summary>
    private static bool IsCurrentTimeProperty(IPropertySymbol property, Compilation compilation) =>
        property.IsStatic && property.Name is "Now" or "UtcNow" or "Today"
        && (property.ContainingType.SpecialType == SpecialType.System_DateTime
            || property.Name != "Today" && KnownSymbols.IsBcl(property.ContainingType, compilation, "System.DateTimeOffset"));

    /// <summary>沿覆寫鏈確認呼叫的是標準 TimeProvider 讀時 API。</summary>
    private static bool IsTimeProviderRead(IMethodSymbol method, Compilation compilation)
    {
        if (method.Name is not ("GetUtcNow" or "GetLocalNow") || method.Parameters.Length != 0 || method.IsStatic) return false;
        while (method.OverriddenMethod is { } overridden) method = overridden;
        return KnownSymbols.IsBcl(method.ContainingType, compilation, "System.TimeProvider");
    }

    /// <summary>保留 Expected 的 metadata 名稱，讓巢狀與泛型方法所屬型別能對回宣告範圍。</summary>
    private static IReadOnlyDictionary<ISymbol, (string Type, RoleMatch Match)> ExpectedClockTargets(
        Compilation compilation, RoleClassifier classifier)
    {
        var targets = new Dictionary<ISymbol, (string, RoleMatch)>(SymbolEqualityComparer.Default);
        var config = classifier.Configuration;
        var id = RuleDescriptors.EntityClockParameter.Id;
        if (!config.IsEnabled(id) || config.Severity(id) == "none"
            || compilation.Options.SpecificDiagnosticOptions.TryGetValue(id, out var option) && option == ReportDiagnostic.Suppress)
            return targets;
        foreach (var expected in config.Expected)
        {
            if (expected.Value is not ("entity" or "aggregate")
                || compilation.GetTypeByMetadataName(expected.Key) is not { } type) continue;
            var match = classifier.Match(type, expected.Value);
            if (match.Confidence == "high") targets[type] = (expected.Key, match);
        }
        return targets;
    }

    /// <summary>只有一般方法與明確介面實作的明文參數才是 APDDD1031 的檢查對象。</summary>
    internal static bool HasClockParameterTargets(IMethodSymbol method) =>
        !method.IsImplicitlyDeclared && method.MethodKind is (MethodKind.Ordinary or MethodKind.ExplicitInterfaceImplementation)
        && method.Parameters.Length != 0;

    /// <summary>按成員種類區分時鐘相依、時鐘參數與非同步方法。</summary>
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

    /// <summary>僅在實際完成該方法的參數檢查後回報，無論是否產生可見違規。</summary>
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

    /// <summary>依宣告位置分別回報服務相依與方法參數。</summary>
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

    /// <summary>辨識 BCL TimeProvider 及其衍生型別或泛型限制。</summary>
    private static bool IsClock(ITypeSymbol type, Compilation compilation) =>
        RoleClassifier.TypeClosure(type).Any(t => t.Name == "TimeProvider" && KnownSymbols.IsBcl(t, compilation, "System.TimeProvider"));

    /// <summary>辨識標準 Task、ValueTask 與兩者的泛型回傳。</summary>
    private static bool IsTask(ITypeSymbol type, Compilation compilation) =>
        type is INamedTypeSymbol named && named.Name is "Task" or "ValueTask" && named.Arity <= 1
        && KnownSymbols.IsBcl(named, compilation, "System.Threading.Tasks." + named.MetadataName);

    /// <summary>獨立比對已知 I/O 契約與 HttpClient；僅有 DbContext 角色的型別不會觸發此規則。</summary>
    private static bool IsIoDependency(ITypeSymbol type, Compilation compilation, RoleClassifier classifier) =>
        IoRoles.Any(role => classifier.Match(type, role).Confidence == "high")
        || RoleClassifier.TypeClosure(type).Any(t => IsHttpClient(t, compilation));

    /// <summary>比對參考的 HttpClient 定義及其平台組件身分，避免另一個同名組件遮蔽判定。</summary>
    private static bool IsHttpClient(ITypeSymbol type, Compilation compilation)
    {
        if (type.Name != "HttpClient" || type.ContainingAssembly is not { } assembly) return false;
        return assembly.Identity.Name == "System.Net.Http"
            && assembly.Identity.PublicKeyToken.SequenceEqual(HttpAssemblyPublicKeyToken)
            && !SymbolEqualityComparer.Default.Equals(assembly, compilation.Assembly)
            && SymbolEqualityComparer.Default.Equals(type.OriginalDefinition, assembly.GetTypeByMetadataName("System.Net.Http.HttpClient"));
    }

    /// <summary>只有具備 Entity 契約的類別或結構可作為純度規則的宣告主體。</summary>
    private static bool IsEntityOwner(RoleClassifier classifier, INamedTypeSymbol? owner) =>
        owner?.TypeKind is TypeKind.Class or TypeKind.Struct && EntityRuleFacts.IsEntity(classifier, owner);

    /// <summary>依區域變數的推斷或宣告型別找出 Entity 內的 I/O 相依。</summary>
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
