using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace ArchPrecept.Analyzers.Core;

/// <summary>檢查具體 Outbound Adapter 的公開持久化型別與封裝慣例。</summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class OutboundAdapterAnalyzer : DiagnosticAnalyzer
{
    private static readonly string[] OutboundRoles = RuleCatalog.GetRoles("APDDD1020");

    /// <summary>建立分析器實例；每次編譯獨立判定角色及 Profile。</summary>
    public OutboundAdapterAnalyzer() { }

    /// <summary>取得 Outbound Adapter 持久化型別與封裝規則的診斷描述項。</summary>
    /// <value>APDDD1020 屬於 adapters Profile，APDDD1021 屬於 framework Profile；兩者預設為警告。</value>
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => ImmutableArray.Create(
        RuleDescriptors.AdapterPersistenceExposure, RuleDescriptors.AdapterEncapsulation);

    /// <summary>註冊已啟用規則的具名型別分析，略過 generated code。</summary>
    /// <param name="context">Roslyn 提供的分析註冊環境。</param>
    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterCompilationStartAction(start =>
        {
            var classifier = RoleClassifier.For(start.Compilation, start.Options);
            var checkExposure = IsEnabled(classifier.Configuration, RuleDescriptors.AdapterPersistenceExposure);
            var checkEncapsulation = IsEnabled(classifier.Configuration, RuleDescriptors.AdapterEncapsulation);
            if (checkExposure || checkEncapsulation)
                start.RegisterSymbolAction(symbol => Analyze(symbol, classifier, checkExposure, checkEncapsulation), SymbolKind.NamedType);
        });
    }

    /// <summary>適用於非抽象具體類別；Port 介面與抽象基底不受檢查。</summary>
    internal static bool IsConcreteClass(INamedTypeSymbol type) => type.TypeKind == TypeKind.Class && !type.IsAbstract && !type.IsStatic;

    /// <summary>確認規則在本次編譯已啟用且未被設定停用。</summary>
    private static bool IsEnabled(AnalyzerConfiguration configuration, DiagnosticDescriptor descriptor) =>
        configuration.IsEnabled(descriptor.Id) && configuration.Severity(descriptor.Id) != "none";

    /// <summary>取得具明確映射或內建契約證據的 Outbound 角色。</summary>
    private static RoleMatch MatchOutboundRole(ITypeSymbol type, RoleClassifier classifier) =>
        OutboundRoles.Select(role => classifier.Match(type, role)).FirstOrDefault(match => match.Confidence == "high") ?? RoleMatch.None;

    /// <summary>在具體 Adapter 宣告上檢查選用的封裝與持久化邊界。</summary>
    private static void Analyze(SymbolAnalysisContext context, RoleClassifier classifier, bool checkExposure, bool checkEncapsulation)
    {
        var type = (INamedTypeSymbol)context.Symbol;
        if (!IsConcreteClass(type)) return;
        var evidence = MatchOutboundRole(type, classifier);
        if (!evidence.Matched) return;

        if (checkEncapsulation && !type.IsSealed && IsPublic(type))
            DiagnosticReporting.Report(context, RuleDescriptors.AdapterEncapsulation, type.Locations[0], evidence, type.ToDisplayString());

        if (!checkExposure) return;
        foreach (var member in type.GetMembers())
        {
            if (member.IsImplicitlyDeclared || member.DeclaredAccessibility != Accessibility.Public) continue;
            var exposedType = member switch
            {
                IFieldSymbol field when IsPersistenceType(field.Type, classifier) => field.Type,
                IPropertySymbol property => ExposedType(property.Type, property.Parameters, classifier),
                IMethodSymbol { MethodKind: MethodKind.Ordinary } method => ExposedType(method.ReturnType, method.Parameters, classifier),
                _ => null
            };
            if (exposedType is null || member is IMethodSymbol candidate && IsPortMethod(type, candidate, classifier)) continue;
            DiagnosticReporting.Report(context, RuleDescriptors.AdapterPersistenceExposure, member.Locations[0],
                evidence, type.ToDisplayString(), member.Name, exposedType.ToDisplayString());
        }
    }

    /// <summary>沿外層型別確認巢狀類別是否對外公開。</summary>
    private static bool IsPublic(INamedTypeSymbol type)
    {
        for (var current = type; current is not null; current = current.ContainingType)
            if (current.DeclaredAccessibility != Accessibility.Public) return false;
        return true;
    }

    /// <summary>確認型別是否直接對應已映射或內建的持久化角色。</summary>
    private static bool IsPersistenceType(ITypeSymbol type, RoleClassifier classifier) =>
        classifier.Match(type, "db-context").Confidence == "high" || classifier.Match(type, "db-set").Confidence == "high";

    /// <summary>從結果型別及參數取得首個直接暴露的持久化型別。</summary>
    private static ITypeSymbol? ExposedType(ITypeSymbol result, ImmutableArray<IParameterSymbol> parameters, RoleClassifier classifier) =>
        IsPersistenceType(result, classifier) ? result : parameters.FirstOrDefault(parameter => IsPersistenceType(parameter.Type, classifier))?.Type;

    /// <summary>用有效介面實作判斷 Port 方法，避免只按方法名稱豁免 overload。</summary>
    private static bool IsPortMethod(INamedTypeSymbol type, IMethodSymbol method, RoleClassifier classifier)
    {
        foreach (var port in type.AllInterfaces)
        {
            if (!MatchOutboundRole(port, classifier).Matched) continue;
            foreach (var contract in RepositoryPortView.GetEffectiveMethods(port))
            {
                var implementation = type.FindImplementationForInterfaceMember(contract);
                for (var candidate = method; candidate is not null; candidate = candidate.OverriddenMethod)
                    if (SymbolEqualityComparer.Default.Equals(candidate, implementation)) return true;
            }
        }
        return false;
    }
}
