using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace ArchPrecept.Analyzers.Core;

/// <summary>
/// 檢查事件溯源聚合根是否在契約指定的事件轉換方法之外，直接改寫自身或繼承的執行個體狀態。
/// </summary>
/// <remarks>只有內建或明確指定的事件溯源根型別所宣告的 <c>When</c> 及其覆寫可以直接更新狀態。分析器不會追蹤其他方法的間接副作用。</remarks>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class EventSourcedAggregateMutationAnalyzer : DiagnosticAnalyzer
{
    /// <summary>建立事件溯源狀態變更分析器。每次編譯依契約與角色設定辨識受檢聚合根。</summary>
    public EventSourcedAggregateMutationAnalyzer() { }

    /// <summary>需要檢查寫入目標的指派運算式種類，包括複合指派和空值聯合指派（<c>??=</c>）。遞增與遞減另行註冊。</summary>
    private static readonly ImmutableArray<SyntaxKind> AssignmentKinds =
        ImmutableArray.Create(
            SyntaxKind.SimpleAssignmentExpression,
            SyntaxKind.AddAssignmentExpression,
            SyntaxKind.SubtractAssignmentExpression,
            SyntaxKind.MultiplyAssignmentExpression,
            SyntaxKind.DivideAssignmentExpression,
            SyntaxKind.ModuloAssignmentExpression,
            SyntaxKind.AndAssignmentExpression,
            SyntaxKind.ExclusiveOrAssignmentExpression,
            SyntaxKind.OrAssignmentExpression,
            SyntaxKind.LeftShiftAssignmentExpression,
            SyntaxKind.RightShiftAssignmentExpression,
            SyntaxKind.UnsignedRightShiftAssignmentExpression,
            SyntaxKind.CoalesceAssignmentExpression);

    /// <summary>
    /// 列出事件溯源聚合根在事件轉換方法外直接修改成員時可回報的診斷。
    /// </summary>
    /// <value>APDDD1009 預設為警告，僅適用於辨識為事件溯源聚合根的型別。</value>
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics =>
        ImmutableArray.Create(RuleDescriptors.EventSourcedAggregateDirectMutation);

    /// <summary>
    /// 為各種指派及前置、後置遞增遞減運算註冊檢查，略過工具產生的程式碼。
    /// </summary>
    /// <param name="context">Roslyn 提供的分析註冊環境，用來指定要檢查的宣告或操作。</param>
    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterSyntaxNodeAction(AnalyzeAssignment, AssignmentKinds);
        context.RegisterSyntaxNodeAction(
            AnalyzeIncrementOrDecrement,
            SyntaxKind.PreIncrementExpression,
            SyntaxKind.PreDecrementExpression,
            SyntaxKind.PostIncrementExpression,
            SyntaxKind.PostDecrementExpression);
    }

    /// <summary>
    /// 取得指派運算式左側的目標，供後續判斷是否直接更動聚合根的狀態。
    /// </summary>
    private static void AnalyzeAssignment(SyntaxNodeAnalysisContext context)
    {
        var assignment = (AssignmentExpressionSyntax)context.Node;
        AnalyzeMutation(context, assignment.Left);
    }

    /// <summary>
    /// 取出遞增或遞減運算實際改寫的運算元，交由同一套成員寫入檢查處理。
    /// </summary>
    private static void AnalyzeIncrementOrDecrement(SyntaxNodeAnalysisContext context)
    {
        var expression = (ExpressionSyntax)context.Node;
        var operand = expression switch
        {
            PrefixUnaryExpressionSyntax prefix => prefix.Operand,
            PostfixUnaryExpressionSyntax postfix => postfix.Operand,
            _ => null
        };

        if (operand is not null)
        {
            AnalyzeMutation(context, operand);
        }
    }

    /// <summary>
    /// 確認寫入目標屬於目前的聚合根實例。合法的事件轉換可直接修改狀態，其中的匿名函式與區域函式仍各自受檢查。
    /// </summary>
    private static void AnalyzeMutation(SyntaxNodeAnalysisContext context, ExpressionSyntax target)
    {
        var declaration = target.FirstAncestorOrSelf<MethodDeclarationSyntax>();
        if (declaration is null)
        {
            return;
        }

        var aggregateSymbol = context.ContainingSymbol?.ContainingType;
        var classifier = RoleClassifier.For(context.Compilation, context.Options);
        if (aggregateSymbol is null || !classifier.Is(aggregateSymbol, "event-sourced-aggregate"))
        {
            return;
        }

        // A lambda/local function is a separate execution boundary even when declared inside When.
        var separateExecution = target.Ancestors().TakeWhile(node => node != declaration)
            .Any(node => node is AnonymousFunctionExpressionSyntax or LocalFunctionStatementSyntax);
        if (!separateExecution && context.ContainingSymbol is IMethodSymbol method && IsTransition(method, classifier)) return;

        var operation = context.SemanticModel.GetOperation(target, context.CancellationToken);
        var member = operation switch
        {
            IFieldReferenceOperation field => (ISymbol)field.Field,
            IPropertyReferenceOperation property => property.Property,
            _ => null
        };
        var receiver = operation switch
        {
            IFieldReferenceOperation field => field.Instance,
            IPropertyReferenceOperation property => property.Instance,
            _ => null
        };
        if (member is null || receiver is not IInstanceReferenceOperation { ReferenceKind: InstanceReferenceKind.ContainingTypeInstance }
            || member.ContainingType is null
            || !IsAggregateMember(aggregateSymbol, member.ContainingType))
        {
            return;
        }

        DiagnosticReporting.Report(context,
            RuleDescriptors.EventSourcedAggregateDirectMutation,
            target.GetLocation(),
            aggregateSymbol.Name,
            member.Name);
    }

    /// <summary>核對 When 的方法簽章及覆寫關係。只有內建或明確指定的事件溯源契約所宣告的轉換方法及其覆寫符合條件。</summary>
    private static bool IsTransition(IMethodSymbol method, RoleClassifier classifier)
    {
        if (method.MethodKind != MethodKind.Ordinary || method.IsStatic || method.Name != "When"
            || !method.ReturnsVoid || method.Parameters.Length != 1
            || method.Parameters[0].RefKind != RefKind.None) return false;
        for (var current = method; current is not null; current = current.OverriddenMethod)
        {
            if (!(current.IsAbstract || current.IsVirtual || current.IsOverride)) continue;
            var owner = current.ContainingType;
            if (classifier.IsDirectContract(owner, "event-sourced-aggregate")
                && classifier.Match(owner, "event-sourced-aggregate") is { Matched: true, Confidence: "high" })
                return true;
        }
        return false;
    }

    /// <summary>
    /// 沿著聚合根的基底類別往上比對，確認受寫入的成員是否由該聚合根或其基底類別宣告。
    /// </summary>
    private static bool IsAggregateMember(INamedTypeSymbol aggregate, INamedTypeSymbol declaringType)
    {
        for (var current = aggregate; current is not null; current = current.BaseType)
        {
            if (SymbolEqualityComparer.Default.Equals(current, declaringType))
            {
                return true;
            }
        }

        return false;
    }
}
