using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace ArchPrecept.Analyzers.Core;

/// <summary>檢查實體與聚合根是否允許外部直接設定屬性，或透過公開欄位與屬性修改集合內容。</summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class EntityEncapsulationAnalyzer : DiagnosticAnalyzer
{
    /// <summary>建立實體封裝分析器。每次編譯會分別決定是否檢查屬性寫入與集合存取。</summary>
    public EntityEncapsulationAnalyzer() { }

    /// <summary>列出可由呼叫端寫入的屬性與對外公開的可變集合所對應的診斷。</summary>
    /// <value>APDDD1025 檢查屬性的寫入權限，APDDD1026 檢查對外提供的集合型別，兩者可以分別啟用。</value>
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => ImmutableArray.Create(
        RuleDescriptors.EntitySetter, RuleDescriptors.EntityMutableCollection);

    /// <summary>為具名型別註冊可並行執行的封裝檢查，略過工具產生的程式碼。</summary>
    /// <param name="context">Roslyn 提供的分析註冊環境，用來指定要檢查的宣告或操作。</param>
    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterSymbolAction(Analyze, SymbolKind.NamedType);
    }

    /// <summary>沿實體的繼承關係檢查成員。略過基底類別已處理的情況，同時保留代入泛型引數後才看得出的可變集合。</summary>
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

    /// <summary>逐一檢查執行個體成員。能定位原始宣告時在成員上回報，否則在受檢實體上指出繼承而來的問題。</summary>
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

    /// <summary>判斷實體所在組件的一般呼叫端能否使用非 init 的寫入存取子，並考慮基底組件開放的內部存取權。</summary>
    private static bool HasAccessibleSetter(ISymbol member, IAssemblySymbol entityAssembly) =>
        member is IPropertySymbol { SetMethod: { IsInitOnly: false } setter }
        && (setter.DeclaredAccessibility == Accessibility.Public
            || (setter.DeclaredAccessibility is Accessibility.Internal or Accessibility.ProtectedOrInternal
                && (SymbolEqualityComparer.Default.Equals(setter.ContainingAssembly, entityAssembly)
                    || setter.ContainingAssembly.GivesAccessTo(entityAssembly))));

    /// <summary>判斷公開欄位或具有公開讀取存取子的屬性，是否讓呼叫端取得宣告為可變集合的物件。</summary>
    private static bool ExposesMutableCollection(ISymbol member) => member switch
    {
        IFieldSymbol { DeclaredAccessibility: Accessibility.Public, IsImplicitlyDeclared: false } field =>
            CollectionTypeFacts.ExposesMutableCollection(field.Type),
        IPropertySymbol { GetMethod.DeclaredAccessibility: Accessibility.Public } property =>
            CollectionTypeFacts.ExposesMutableCollection(property.Type),
        _ => false
    };

    /// <summary>回查同一個基底成員在原始泛型宣告中是否已暴露可變集合，避免在衍生實體上重複回報。</summary>
    private static bool WasReportedOnBase(ISymbol member, INamedTypeSymbol? checkedBase) => checkedBase is not null
        && checkedBase.GetMembers(member.Name).Any(candidate =>
            SymbolEqualityComparer.Default.Equals(candidate.OriginalDefinition, member.OriginalDefinition)
            && ExposesMutableCollection(candidate));
}
