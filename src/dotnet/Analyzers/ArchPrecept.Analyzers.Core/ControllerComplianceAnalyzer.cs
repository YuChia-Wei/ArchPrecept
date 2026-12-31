using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace ArchPrecept.Analyzers.Core;

/// <summary>
/// 檢查 HTTP 控制器是否套用 ApiControllerAttribute、直接存取資料庫、自行建立使用案例或處理常式，以及透過建構子引入不允許的相依物件。
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class ControllerComplianceAnalyzer : DiagnosticAnalyzer
{
    /// <summary>建立控制器分析器。每次編譯依角色設定及使用的框架型別辨識受檢控制器。</summary>
    public ControllerComplianceAnalyzer() { }

    /// <summary>
    /// 列出控制器的 API 屬性、資料存取、物件建立與建構子相依四項檢查可回報的診斷。
    /// </summary>
    /// <value>APDDD1004 檢查 API 屬性，APDDD1005 和 APDDD1006 檢查資料存取與物件建立，APDDD1014 檢查建構子參數。</value>
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics =>
        ImmutableArray.Create(
            RuleDescriptors.ControllerApiAttribute,
            RuleDescriptors.ControllerPersistenceAccess,
            RuleDescriptors.ControllerDirectConstruction,
            RuleDescriptors.ControllerForbiddenDependency);

    /// <summary>
    /// 為類別和記錄類別註冊可並行執行的宣告檢查，略過工具產生的程式碼。
    /// </summary>
    /// <param name="context">Roslyn 提供的分析註冊環境，用來指定要檢查的宣告或操作。</param>
    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterSyntaxNodeAction(AnalyzeController, SyntaxKind.ClassDeclaration, SyntaxKind.RecordDeclaration);
    }

    /// <summary>
    /// 對已辨識的非抽象控制器執行各項檢查。建構子相依檢查另會確認此控制器是否明確啟用純查詢例外。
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
    /// 核對控制器、基底類別或所在組件是否套用 ASP.NET Core 的 ApiControllerAttribute 或其衍生屬性，排除無關的同名屬性。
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
