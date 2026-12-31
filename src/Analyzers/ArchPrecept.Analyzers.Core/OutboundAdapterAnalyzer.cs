using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace ArchPrecept.Analyzers.Core;

/// <summary>檢查連接外部系統的轉接器是否在公開成員直接暴露資料存取型別，以及其他組件能否繼承具體實作。</summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class OutboundAdapterAnalyzer : DiagnosticAnalyzer
{
    /// <summary>從規則目錄取得受檢轉接器的角色清單。相同型別具備多個角色時，依此順序選取辨識依據。</summary>
    private static readonly string[] OutboundRoles = RuleCatalog.GetRoles("APDDD1020");

    /// <summary>建立分析器，供編譯器檢查儲存庫、事件分派、整合事件發布與寄件匣等介面的實作。</summary>
    public OutboundAdapterAnalyzer() { }

    /// <summary>取得持久化型別外洩（APDDD1020）與公開轉接器可被繼承（APDDD1021）的診斷描述。</summary>
    /// <value>兩條規則預設皆為警告。除官方契約的預設檢查外，亦可透過 adapters 和 framework 規則組分別選用。</value>
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => ImmutableArray.Create(
        RuleDescriptors.AdapterPersistenceExposure, RuleDescriptors.AdapterEncapsulation);

    /// <summary>編譯開始時先判斷是否有需要執行的轉接器規則，再註冊具名型別檢查。</summary>
    /// <param name="context">Roslyn 提供的分析註冊環境，用來指定要檢查的宣告或操作。</param>
    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterCompilationStartAction(start =>
        {
            var classifier = RoleClassifier.For(start.Compilation, start.Options);
            var checkExposure = classifier.MayAnalyze(RuleDescriptors.AdapterPersistenceExposure.Id);
            var checkEncapsulation = classifier.MayAnalyze(RuleDescriptors.AdapterEncapsulation.Id);
            if (checkExposure || checkEncapsulation)
                start.RegisterSymbolAction(symbol => Analyze(symbol, classifier, checkExposure, checkEncapsulation), SymbolKind.NamedType);
        });
    }

    /// <summary>判斷受檢型別是否為可具現化的類別，排除介面、結構、抽象類別及靜態類別。</summary>
    internal static bool IsConcreteClass(INamedTypeSymbol type) => type.TypeKind == TypeKind.Class && !type.IsAbstract && !type.IsStatic;

    /// <summary>按規則目錄的角色順序尋找第一個有契約依據的角色，排除僅憑型別名稱推測的結果。</summary>
    private static RoleMatch MatchOutboundRole(ITypeSymbol type, RoleClassifier classifier) =>
        OutboundRoles.Select(role => classifier.Match(type, role)).FirstOrDefault(match => match.Confidence == "high") ?? RoleMatch.None;

    /// <summary>對已辨識的具體轉接器分別檢查可繼承性，以及自身宣告的公開欄位、屬性、索引子和額外方法。</summary>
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

    /// <summary>從受檢類別往外檢查每層包含型別，全部宣告為 public 才視為可公開存取。</summary>
    private static bool IsPublic(INamedTypeSymbol type)
    {
        for (var current = type; current is not null; current = current.ContainingType)
            if (current.DeclaredAccessibility != Accessibility.Public) return false;
        return true;
    }

    /// <summary>確認型別具有資料庫內容或資料集的契約證據，單靠 DbContext 或 DbSet 這類名稱不足以判定。</summary>
    private static bool IsPersistenceType(ITypeSymbol type, RoleClassifier classifier) =>
        classifier.Match(type, "db-context").Confidence == "high" || classifier.Match(type, "db-set").Confidence == "high";

    /// <summary>先檢查回傳型別，再依序檢查參數型別，回傳第一個直接暴露的持久化型別。</summary>
    private static ITypeSymbol? ExposedType(ITypeSymbol result, ImmutableArray<IParameterSymbol> parameters, RoleClassifier classifier) =>
        IsPersistenceType(result, classifier) ? result : parameters.FirstOrDefault(parameter => IsPersistenceType(parameter.Type, classifier))?.Type;

    /// <summary>比對介面成員的實際實作及方法的覆寫鏈，讓已辨識契約要求的方法免於額外公開方法的檢查。</summary>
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
