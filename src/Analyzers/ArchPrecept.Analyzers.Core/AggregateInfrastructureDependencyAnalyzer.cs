using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace ArchPrecept.Analyzers.Core;

/// <summary>
/// 找出實體或聚合根中可辨識為資料庫內容物件的型別參考，例如 Entity Framework Core 的 DbContext。
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class AggregateInfrastructureDependencyAnalyzer : DiagnosticAnalyzer
{
    /// <summary>建立領域模型的資料存取相依性分析器。每次編譯各自解析實體、聚合根及資料庫型別。</summary>
    public AggregateInfrastructureDependencyAnalyzer() { }

    /// <summary>
    /// 列出實體或聚合根直接引用 DbContext 時可回報的診斷。
    /// </summary>
    /// <value>APDDD1003 預設為警告，依受檢型別的契約、規則組和個別規則設定啟用。</value>
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics =>
        ImmutableArray.Create(RuleDescriptors.AggregateInfrastructureDependency);

    /// <summary>
    /// 為類別、結構及其記錄型別註冊可並行執行的檢查，略過工具產生的程式碼。
    /// </summary>
    /// <param name="context">Roslyn 提供的分析註冊環境，用來指定要檢查的宣告或操作。</param>
    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterSyntaxNodeAction(AnalyzeClass, SyntaxKind.ClassDeclaration, SyntaxKind.RecordDeclaration, SyntaxKind.StructDeclaration, SyntaxKind.RecordStructDeclaration);
    }

    /// <summary>
    /// 檢查受分析型別內可解析的型別語法，逐處指出資料庫相依。巢狀型別會依自己的角色另行判斷。
    /// </summary>
    private static void AnalyzeClass(SyntaxNodeAnalysisContext context)
    {
        var classDeclaration = (TypeDeclarationSyntax)context.Node;
        var classSymbol = context.SemanticModel.GetDeclaredSymbol(classDeclaration, context.CancellationToken);

        if (classSymbol is null || !(RoleClassifier.For(context.Compilation, context.Options).Is(classSymbol, "aggregate") || RoleClassifier.For(context.Compilation, context.Options).Is(classSymbol, "entity")))
        {
            return;
        }

        foreach (var typeSyntax in classDeclaration.DescendantNodes(node => node == classDeclaration || node is not TypeDeclarationSyntax).OfType<TypeSyntax>())
        {
            var type = context.SemanticModel.GetTypeInfo(typeSyntax, context.CancellationToken).Type;
            if (type is null || !RoleClassifier.For(context.Compilation, context.Options).Is(type, "db-context"))
            {
                continue;
            }

            DiagnosticReporting.Report(context,
                RuleDescriptors.AggregateInfrastructureDependency,
                typeSyntax.GetLocation(),
                classSymbol.Name,
                type.Name);
        }
    }

}
