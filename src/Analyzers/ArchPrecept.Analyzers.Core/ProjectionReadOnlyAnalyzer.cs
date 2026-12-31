using System;
using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace ArchPrecept.Analyzers.Core;

/// <summary>
/// 找出讀取端投影直接呼叫已知資料寫入方法的位置。僅有投影名稱無法證明發生了資料庫寫入。
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class ProjectionReadOnlyAnalyzer : DiagnosticAnalyzer
{
    /// <summary>建立讀取端投影分析器。每次編譯依設定辨識讀取角色與資料存取契約。</summary>
    public ProjectionReadOnlyAnalyzer() { }

    /// <summary>
    /// 列出讀取端投影呼叫持久化寫入方法時可回報的診斷。
    /// </summary>
    /// <value>APDDD1013 預設為警告，適用於辨識為讀取端投影的型別。</value>
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics =>
        ImmutableArray.Create(RuleDescriptors.ProjectionWriteOperation);

    /// <summary>
    /// 註冊方法呼叫檢查，允許並行執行並略過工具產生的程式碼。
    /// </summary>
    /// <param name="context">Roslyn 提供的分析註冊環境，用來指定要檢查的宣告或操作。</param>
    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterSyntaxNodeAction(AnalyzeInvocation, SyntaxKind.InvocationExpression);
    }

    /// <summary>
    /// 取得投影內的呼叫實際繫結到的方法，確認它對應已知的持久化寫入契約後才在呼叫處回報。
    /// </summary>
    private static void AnalyzeInvocation(SyntaxNodeAnalysisContext context)
    {
        var invocation = (InvocationExpressionSyntax)context.Node;
        var projectionType = context.ContainingSymbol?.ContainingType;
        if (projectionType is null || !RoleClassifier.For(context.Compilation, context.Options).Is(projectionType, "projection"))
        {
            return;
        }

        var method = context.SemanticModel.GetSymbolInfo(invocation, context.CancellationToken).Symbol as IMethodSymbol;
        if (method is null || !PersistenceWriteFacts.IsWrite(method, RoleClassifier.For(context.Compilation, context.Options)))
        {
            return;
        }

        DiagnosticReporting.Report(context,
            RuleDescriptors.ProjectionWriteOperation,
            invocation.GetLocation(),
            projectionType.Name,
            method.Name);
    }

}
