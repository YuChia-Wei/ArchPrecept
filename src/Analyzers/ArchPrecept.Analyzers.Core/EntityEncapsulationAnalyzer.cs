using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace ArchPrecept.Analyzers.Core;

/// <summary>檢查有精確 Entity 角色證據的型別所暴露的 setter 與可變集合。</summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class EntityEncapsulationAnalyzer : DiagnosticAnalyzer
{
    /// <summary>建立 Entity 成員封裝分析器。</summary>
    public EntityEncapsulationAnalyzer() { }

    /// <summary>取得 Entity setter 與可變集合診斷。</summary>
    /// <value>可分別選用的兩條 Entity 封裝規則。</value>
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => ImmutableArray.Create(
        RuleDescriptors.EntitySetter, RuleDescriptors.EntityMutableCollection);

    /// <summary>註冊 Entity 型別分析並略過 generated code。</summary>
    /// <param name="context">Roslyn 分析器註冊環境。</param>
    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterSymbolAction(Analyze, SymbolKind.NamedType);
    }

    /// <summary>沿精確辨識的 Entity 型別及其基底檢查已啟用的成員規則。</summary>
    private static void Analyze(SymbolAnalysisContext context)
    {
        var type = (INamedTypeSymbol)context.Symbol;
        if (type.TypeKind is not (TypeKind.Class or TypeKind.Struct)) return;

        var classifier = RoleClassifier.For(context.Compilation, context.Options);
        if (!classifier.MayAnalyze(RuleDescriptors.EntitySetter.Id)
            && !classifier.MayAnalyze(RuleDescriptors.EntityMutableCollection.Id)) return;
        if (!EntityRuleFacts.IsEntity(classifier, type)) return;
        var checkSetters = classifier.IsEnabled(RuleDescriptors.EntitySetter.Id, type);
        var checkCollections = classifier.IsEnabled(RuleDescriptors.EntityMutableCollection.Id, type);
        if ((!checkSetters && !checkCollections) || ConfigurationCoverageAnalyzer.IsGenerated(type)) return;

        INamedTypeSymbol? checkedBase = null;
        for (var current = type; current is not null && current.SpecialType != SpecialType.System_Object; current = current.BaseType)
        {
            var generated = ConfigurationCoverageAnalyzer.IsGenerated(current);
            if (!generated && !SymbolEqualityComparer.Default.Equals(current, type)
                && current.DeclaringSyntaxReferences.Length != 0 && EntityRuleFacts.IsEntity(classifier, current))
            {
                // A mapped base can have a different set of enabled rules than its official subtype.
                if (classifier.IsEnabled(RuleDescriptors.EntitySetter.Id, current)) checkSetters = false;
                if (checkedBase is null && classifier.IsEnabled(RuleDescriptors.EntityMutableCollection.Id, current))
                    checkedBase = current.OriginalDefinition;
            }

            if (!generated)
                AnalyzeMembers(context, type, current, checkedBase, checkSetters, checkCollections);

            // Walk the base types as seen from the source ancestor's declaration. A specialization in the
            // current Entity can expose a mutable collection that the ancestor's open signature did not.
            checkedBase = checkedBase?.BaseType;
        }
    }

    /// <summary>回報尚未由來源基底涵蓋的 setter 或可變集合成員。</summary>
    private static void AnalyzeMembers(SymbolAnalysisContext context, INamedTypeSymbol entity, INamedTypeSymbol declaringType,
        INamedTypeSymbol? checkedBase, bool checkSetters, bool checkCollections)
    {
        foreach (var member in declaringType.GetMembers())
        {
            if (member.IsStatic) continue;

            var setter = checkSetters && HasAccessibleSetter(member, context.Compilation.Assembly);
            var collection = checkCollections && ExposesMutableCollection(member) && !WasReportedOnBase(member, checkedBase);
            if ((!setter && !collection) || ConfigurationCoverageAnalyzer.IsGenerated(member)) continue;

            var location = (checkedBase is null ? member.Locations.FirstOrDefault(candidate => candidate.IsInSource) : null)
                ?? entity.Locations.FirstOrDefault(candidate => candidate.IsInSource) ?? Location.None;
            var memberName = declaringType.Name + "." + member.Name;
            if (setter)
                DiagnosticReporting.Report(context, RuleDescriptors.EntitySetter, location, entity.Name, memberName);
            if (collection)
                DiagnosticReporting.Report(context, RuleDescriptors.EntityMutableCollection, location, entity.Name, memberName);
        }
    }

    /// <summary>判斷實例屬性是否開放一般公開 setter 或對 Entity 組件可用的 internal setter。</summary>
    private static bool HasAccessibleSetter(ISymbol member, IAssemblySymbol entityAssembly) =>
        member is IPropertySymbol { SetMethod: { IsInitOnly: false } setter }
        && (setter.DeclaredAccessibility == Accessibility.Public
            || (setter.DeclaredAccessibility is Accessibility.Internal or Accessibility.ProtectedOrInternal
                && (SymbolEqualityComparer.Default.Equals(setter.ContainingAssembly, entityAssembly)
                    || setter.ContainingAssembly.GivesAccessTo(entityAssembly))));

    /// <summary>確認呼叫端能從公開欄位或 getter 取得已知可變集合。</summary>
    private static bool ExposesMutableCollection(ISymbol member) => member switch
    {
        IFieldSymbol { DeclaredAccessibility: Accessibility.Public, IsImplicitlyDeclared: false } field =>
            CollectionTypeFacts.ExposesMutableCollection(field.Type),
        IPropertySymbol { GetMethod.DeclaredAccessibility: Accessibility.Public } property =>
            CollectionTypeFacts.ExposesMutableCollection(property.Type),
        _ => false
    };

    /// <summary>判斷來源基底可否由自身簽章確認同一成員暴露可變集合。</summary>
    private static bool WasReportedOnBase(ISymbol member, INamedTypeSymbol? checkedBase) => checkedBase is not null
        && checkedBase.GetMembers(member.Name).Any(candidate =>
            SymbolEqualityComparer.Default.Equals(candidate.OriginalDefinition, member.OriginalDefinition)
            && ExposesMutableCollection(candidate));
}
