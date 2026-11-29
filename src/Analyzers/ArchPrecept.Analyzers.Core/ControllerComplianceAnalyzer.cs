using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace ArchPrecept.Analyzers.Core;

/// <summary>
/// 檢查已辨識的 Controller 是否具備 API 屬性，以及相依性、持久化存取與直接建立應用程式型別的邊界。
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class ControllerComplianceAnalyzer : DiagnosticAnalyzer
{
    /// <summary>建立分析器實例；規則與角色設定由每次編譯提供，不保存 consumer 執行期狀態。</summary>
    public ControllerComplianceAnalyzer() { }

    /// <summary>
    /// 取得此分析器支援的 Diagnostic 描述項目。
    /// </summary>
    /// <value>此分析器可回報的描述項；是否啟用及有效嚴重性由本次設定決定。</value>
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics =>
        ImmutableArray.Create(
            RuleDescriptors.ControllerApiAttribute,
            RuleDescriptors.ControllerPersistenceAccess,
            RuleDescriptors.ControllerDirectConstruction,
            RuleDescriptors.ControllerForbiddenDependency);

    /// <summary>
    /// 初始化分析器並註冊 Controller 類別宣告的語法節點分析。
    /// </summary>
    /// <param name="context">Roslyn 提供的註冊環境；由編譯器管理分析與取消生命週期。</param>
    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterSyntaxNodeAction(AnalyzeController, SyntaxKind.ClassDeclaration, SyntaxKind.RecordDeclaration);
    }

    /// <summary>
    /// 對已辨識的具體 Controller 執行 HTTP 採用慣例與交付入口邊界檢查。
    /// </summary>
    private static void AnalyzeController(SyntaxNodeAnalysisContext context)
    {
        var declaration = (TypeDeclarationSyntax)context.Node;
        var controllerSymbol = context.SemanticModel.GetDeclaredSymbol(declaration, context.CancellationToken);
        var classifier = RoleClassifier.For(context.Compilation, context.Options);
        if (controllerSymbol is not { TypeKind: TypeKind.Class, IsAbstract: false } || !classifier.Is(controllerSymbol, "controller"))
        {
            return;
        }

        AnalyzeApiControllerAttribute(context, declaration, controllerSymbol);
        DeliveryBoundaryChecks.AnalyzePersistenceAccess(context, declaration, classifier, RuleDescriptors.ControllerPersistenceAccess);
        DeliveryBoundaryChecks.AnalyzeDirectConstruction(context, declaration, classifier, RuleDescriptors.ControllerDirectConstruction);
        DeliveryBoundaryChecks.AnalyzeInjectedDependencies(context, declaration, controllerSymbol, classifier,
            RuleDescriptors.ControllerForbiddenDependency, classifier.AllowsPureQuery(controllerSymbol));
    }

    /// <summary>
    /// 確認具體 Controller 是否宣告 <c>ApiControllerAttribute</c>。
    /// </summary>
    private static void AnalyzeApiControllerAttribute(
        SyntaxNodeAnalysisContext context,
        TypeDeclarationSyntax declaration,
        INamedTypeSymbol controllerSymbol)
    {
        var hasApiControllerAttribute = RoleClassifier.TypeClosure(controllerSymbol).OfType<INamedTypeSymbol>()
            .Where(type => type.TypeKind == TypeKind.Class)
            .SelectMany(type => type.GetAttributes())
            .Concat(controllerSymbol.ContainingAssembly.GetAttributes())
            .Any(attribute => attribute.AttributeClass is { } attributeType && RoleClassifier.TypeClosure(attributeType)
                .Any(candidate => KnownSymbols.IsPlatform(candidate, context.Compilation,
                    "Microsoft.AspNetCore.Mvc.ApiControllerAttribute", "Microsoft.AspNetCore.Mvc.Core")));

        if (hasApiControllerAttribute)
        {
            return;
        }

        DiagnosticReporting.Report(context,
            RuleDescriptors.ControllerApiAttribute,
            declaration.Identifier.GetLocation(),
            controllerSymbol.Name);
    }
}
