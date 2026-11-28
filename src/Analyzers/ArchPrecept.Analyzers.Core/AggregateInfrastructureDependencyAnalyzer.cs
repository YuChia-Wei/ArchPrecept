using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace ArchPrecept.Analyzers.Core;

/// <summary>
/// 檢查已辨識的聚合根與領域實體宣告中，對資料庫 Context 角色的直接型別參考。
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class AggregateInfrastructureDependencyAnalyzer : DiagnosticAnalyzer
{
    /// <summary>建立分析器實例；規則與角色設定由每次編譯提供，不保存 consumer 執行期狀態。</summary>
    public AggregateInfrastructureDependencyAnalyzer() { }

    /// <summary>
    /// 取得此分析器支援的 Diagnostic 描述項目。
    /// </summary>
    /// <value>此分析器可回報的描述項；是否啟用及有效嚴重性由本次設定決定。</value>
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics =>
        ImmutableArray.Create(RuleDescriptors.AggregateInfrastructureDependency);

    /// <summary>
    /// 註冊 class、struct、record class 與 record struct 宣告的語法節點分析。
    /// </summary>
    /// <param name="context">Roslyn 提供的註冊環境；由編譯器管理分析與取消生命週期。</param>
    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterSyntaxNodeAction(AnalyzeClass, SyntaxKind.ClassDeclaration, SyntaxKind.RecordDeclaration, SyntaxKind.StructDeclaration, SyntaxKind.RecordStructDeclaration);
    }

    /// <summary>
    /// 分析聚合根或領域實體的類別宣告，並回報對基礎設施型別的參考。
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
