using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace ArchPrecept.Analyzers.Core;

/// <summary>檢查從外部直接寫入 Entity 狀態，以及使用物件初始化器建立 Entity 的位置。</summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class EntityWriteAnalyzer : DiagnosticAnalyzer
{
    /// <summary>建立 Entity 寫入與初始化分析器。</summary>
    public EntityWriteAnalyzer() { }

    /// <summary>取得外部寫入及物件初始化器的診斷描述。</summary>
    /// <value>可分別選用的兩條 Entity 規則。</value>
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics =>
        ImmutableArray.Create(RuleDescriptors.EntityExternalWrite, RuleDescriptors.EntityInitializer);

    /// <summary>依本次編譯啟用的規則註冊指派、遞增遞減與物件初始化器分析。</summary>
    /// <param name="context">Roslyn 提供的分析註冊環境。</param>
    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterCompilationStartAction(start =>
        {
            var classifier = RoleClassifier.For(start.Compilation, start.Options);
            var config = classifier.Configuration;
            if (config.IsEnabled(RuleDescriptors.EntityExternalWrite.Id) && config.Severity(RuleDescriptors.EntityExternalWrite.Id) != "none")
                start.RegisterOperationAction(operation => AnalyzeWrite(operation, classifier),
                    OperationKind.SimpleAssignment, OperationKind.CompoundAssignment, OperationKind.CoalesceAssignment,
                    OperationKind.DeconstructionAssignment, OperationKind.Increment, OperationKind.Decrement);
            if (!config.IsTestProject && config.IsEnabled(RuleDescriptors.EntityInitializer.Id)
                && config.Severity(RuleDescriptors.EntityInitializer.Id) != "none")
                start.RegisterOperationAction(operation => AnalyzeInitializer(operation, classifier),
                    OperationKind.ObjectOrCollectionInitializer);
        });
    }

    /// <summary>檢查既有實例的寫入，將新實例與複製初始化器的直接成員指定分開處理。</summary>
    private static void AnalyzeWrite(OperationAnalysisContext context, RoleClassifier classifier)
    {
        // An initializer assigns its new instance. Explicit writes in its value expressions
        // have a different parent and still go through the external-write check.
        if (context.Operation.Parent is IObjectOrCollectionInitializerOperation initializer &&
            (IsObjectCreation(initializer.Parent) || initializer.Parent is IWithOperation))
            return;

        var target = context.Operation is IAssignmentOperation assignment
            ? assignment.Target : ((IIncrementOrDecrementOperation)context.Operation).Target;
        AnalyzeTarget(context, classifier, target);
    }

    /// <summary>沿解構目標找出欄位與屬性，依接收物件的 Entity 身分回報外部寫入。</summary>
    private static void AnalyzeTarget(OperationAnalysisContext context, RoleClassifier classifier, IOperation target)
    {
        if (target is ITupleOperation tuple)
        {
            foreach (var element in tuple.Elements)
                AnalyzeTarget(context, classifier, element);
            return;
        }
        if (target is IParenthesizedOperation parenthesized)
        {
            AnalyzeTarget(context, classifier, parenthesized.Operand);
            return;
        }

        if (target is not (IFieldReferenceOperation or IPropertyReferenceOperation)) return;
        var member = (IMemberReferenceOperation)target;
        if (member.Instance?.Type is not { } entity || !EntityRuleFacts.IsEntity(classifier, entity) ||
            CanWriteReceiver(classifier, context.ContainingSymbol.ContainingType, member.Instance))
            return;

        DiagnosticReporting.ReportForType(context, RuleDescriptors.EntityExternalWrite, target.Syntax.GetLocation(),
            entity, entity.ToDisplayString(), member.Member.Name);
    }

    /// <summary>逐一檢查建立 Entity 的初始化器，同一物件的多次成員指定只回報一次。</summary>
    private static void AnalyzeInitializer(OperationAnalysisContext context, RoleClassifier classifier)
    {
        var initializer = (IObjectOrCollectionInitializerOperation)context.Operation;
        var creation = initializer.Parent;
        if (!IsObjectCreation(creation) || creation?.Type is not { } entity ||
            !EntityRuleFacts.IsEntity(classifier, entity) ||
            !initializer.Initializers.OfType<ISimpleAssignmentOperation>().Any(assignment =>
                assignment.Target is IPropertyReferenceOperation or IFieldReferenceOperation))
            return;

        var caller = context.ContainingSymbol.ContainingType;
        if (IsInsideEntity(caller, entity, includeDerived: false) || IsPersistenceType(classifier, caller))
            return;

        DiagnosticReporting.ReportForType(context, RuleDescriptors.EntityInitializer,
            creation.Syntax.GetFirstToken().GetLocation(), entity, entity.ToDisplayString(),
            caller?.ToDisplayString() ?? context.ContainingSymbol.ToDisplayString());
    }

    /// <summary>辨識指定型別、泛型參數與動態建構式多載的物件建立。</summary>
    private static bool IsObjectCreation(IOperation? operation) =>
        operation is IObjectCreationOperation or ITypeParameterObjectCreationOperation or IDynamicObjectCreationOperation;

    /// <summary>經由保留物件身分的轉型或泛型類別限制，確認寫入目標仍屬於呼叫端的 Entity 邊界。</summary>
    private static bool CanWriteReceiver(RoleClassifier classifier, INamedTypeSymbol? caller, IOperation receiver)
    {
        for (IOperation? current = receiver; current is not null;)
        {
            if (current.Type is { } type && EntityRuleFacts.IsEntity(classifier, type) &&
                IsInsideEntity(caller, type, includeDerived: true))
                return true;

            if (current.Type is ITypeParameterSymbol parameter)
            {
                // Only the actual class constraints establish an owner. Two different
                // Entity types may share a marker interface or a common base class.
                var constraints = RoleClassifier.TypeClosure(parameter).OfType<ITypeParameterSymbol>()
                    .SelectMany(candidate => candidate.ConstraintTypes);
                if (constraints.Any(constraint => constraint.TypeKind == TypeKind.Class &&
                    EntityRuleFacts.IsEntity(classifier, constraint) && IsInsideEntity(caller, constraint, includeDerived: true)))
                    return true;
            }

            current = current switch
            {
                IParenthesizedOperation parenthesized => parenthesized.Operand,
                IConversionOperation conversion when !conversion.Conversion.IsUserDefined &&
                    (conversion.Conversion.IsIdentity || conversion.Conversion.IsReference)
                    => conversion.Operand,
                _ => null
            };
        }
        return false;
    }

    /// <summary>沿呼叫端的巢狀範圍比對 Entity 型別，僅在既有實例寫入時納入衍生類別。</summary>
    private static bool IsInsideEntity(INamedTypeSymbol? caller, ITypeSymbol entity, bool includeDerived)
    {
        for (var scope = caller; scope is not null; scope = scope.ContainingType)
            for (var candidate = scope; candidate is not null; candidate = includeDerived ? candidate.BaseType : null)
                if (SymbolEqualityComparer.Default.Equals(candidate.OriginalDefinition, entity.OriginalDefinition))
                    return true;
        return false;
    }

    /// <summary>接受精確 Repository 契約，或持久化分層內的精確 Mapper 角色。</summary>
    private static bool IsPersistenceType(RoleClassifier classifier, INamedTypeSymbol? caller) =>
        classifier.Match(caller, "repository").Confidence == "high" ||
        classifier.Match(caller, "aggregate-repository").Confidence == "high" ||
        classifier.Match(caller, "compatibility-repository").Confidence == "high" ||
        classifier.Match(caller, "query-repository").Confidence == "high" ||
        classifier.Match(caller, "generic-repository").Confidence == "high" ||
        (classifier.Configuration.Layer == "persistence" && classifier.Match(caller, "mapper").Confidence == "high");
}
