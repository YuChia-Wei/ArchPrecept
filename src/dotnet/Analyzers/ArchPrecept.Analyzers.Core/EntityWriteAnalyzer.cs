using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace ArchPrecept.Analyzers.Core;

/// <summary>檢查外部程式碼直接改寫既有實體成員的操作，並另行檢查建立實體時用初始化器逐項指派的情況。</summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class EntityWriteAnalyzer : DiagnosticAnalyzer
{
    /// <summary>建立實體寫入分析器。規則設定和測試專案的判定由各次編譯提供。</summary>
    public EntityWriteAnalyzer() { }

    /// <summary>列出改寫既有實體與初始化新實體兩種操作所對應的診斷。</summary>
    /// <value>APDDD1027 檢查既有實體的寫入，APDDD1028 檢查建立新實體時的成員指派。</value>
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics =>
        ImmutableArray.Create(RuleDescriptors.EntityExternalWrite, RuleDescriptors.EntityInitializer);

    /// <summary>依啟用的規則註冊指派、遞增、遞減及初始化器檢查。測試專案只略過新實體的初始化器檢查。</summary>
    /// <param name="context">Roslyn 提供的分析註冊環境，用來指定要檢查的宣告或操作。</param>
    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterCompilationStartAction(start =>
        {
            var classifier = RoleClassifier.For(start.Compilation, start.Options);
            var config = classifier.Configuration;
            if (classifier.MayAnalyze(RuleDescriptors.EntityExternalWrite.Id))
                start.RegisterOperationAction(operation => AnalyzeWrite(operation, classifier),
                    OperationKind.SimpleAssignment, OperationKind.CompoundAssignment, OperationKind.CoalesceAssignment,
                    OperationKind.DeconstructionAssignment, OperationKind.Increment, OperationKind.Decrement);
            if (!config.IsTestProject && classifier.MayAnalyze(RuleDescriptors.EntityInitializer.Id))
                start.RegisterOperationAction(operation => AnalyzeInitializer(operation, classifier),
                    OperationKind.ObjectOrCollectionInitializer);
        });
    }

    /// <summary>找出實際寫入的目標。直接初始化新物件或複本的指派會略過，右側運算式對既有實體的寫入仍會檢查。</summary>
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

    /// <summary>展開括號與解構指派的各個目標，依接收物件的編譯期型別判斷呼叫端能否改寫該欄位或屬性。</summary>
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

    /// <summary>檢查直接設定新實體成員的初始化器。若建立位置不在實體內部，也不符合持久化例外，則在建立運算式上回報一次。</summary>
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

    /// <summary>辨識一般物件、泛型參數及動態繫結的建立操作，以區分新物件與既有成員的巢狀初始化。</summary>
    private static bool IsObjectCreation(IOperation? operation) =>
        operation is IObjectCreationOperation or ITypeParameterObjectCreationOperation or IDynamicObjectCreationOperation;

    /// <summary>判斷呼叫端是否位於受寫入實體的型別範圍內。可沿一般參考轉型和泛型類別約束回查，遇到自訂轉型便停止。</summary>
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

    /// <summary>逐層比對呼叫端及其外層型別與實體的原始泛型定義。檢查既有實體寫入時，另納入衍生類別。</summary>
    private static bool IsInsideEntity(INamedTypeSymbol? caller, ITypeSymbol entity, bool includeDerived)
    {
        for (var scope = caller; scope is not null; scope = scope.ContainingType)
            for (var candidate = scope; candidate is not null; candidate = includeDerived ? candidate.BaseType : null)
                if (SymbolEqualityComparer.Default.Equals(candidate.OriginalDefinition, entity.OriginalDefinition))
                    return true;
        return false;
    }

    /// <summary>判斷呼叫端是否有明確的儲存庫角色，或是在持久化層明確指定的對應器。這項例外只適用於建立新實體。</summary>
    private static bool IsPersistenceType(RoleClassifier classifier, INamedTypeSymbol? caller) =>
        classifier.Match(caller, "repository").Confidence == "high" ||
        classifier.Match(caller, "aggregate-repository").Confidence == "high" ||
        classifier.Match(caller, "compatibility-repository").Confidence == "high" ||
        classifier.Match(caller, "query-repository").Confidence == "high" ||
        classifier.Match(caller, "generic-repository").Confidence == "high" ||
        (classifier.Configuration.Layer == "persistence" && classifier.Match(caller, "mapper").Confidence == "high");
}
