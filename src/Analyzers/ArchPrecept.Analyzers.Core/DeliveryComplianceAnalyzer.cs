using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace ArchPrecept.Analyzers.Core;

/// <summary>檢查具體 gRPC 服務與背景服務的持久化、物件建構與建構式相依邊界。</summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class DeliveryComplianceAnalyzer : DiagnosticAnalyzer
{
    /// <summary>建立分析器實例；由消費者編譯提供角色和設定，無須載入宿主套件。</summary>
    public DeliveryComplianceAnalyzer() { }

    /// <summary>取得非 HTTP 交付入口的邊界診斷。</summary>
    /// <value>包含 APDDD1022、APDDD1023、APDDD1024，由 delivery Profile 或個別規則控制。</value>
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
        ImmutableArray.Create(RuleDescriptors.DeliveryPersistenceAccess, RuleDescriptors.DeliveryDirectConstruction,
            RuleDescriptors.DeliveryForbiddenDependency);

    /// <summary>在至少一條規則啟用時註冊具體型別宣告分析，略過生成程式碼。</summary>
    /// <param name="context">Roslyn 提供的分析器註冊環境。</param>
    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterCompilationStartAction(start =>
        {
            var classifier = RoleClassifier.For(start.Compilation, start.Options);
            if (SupportedDiagnostics.Any(descriptor => classifier.Configuration.IsEnabled(descriptor.Id)))
                start.RegisterSyntaxNodeAction(AnalyzeDelivery, SyntaxKind.ClassDeclaration, SyntaxKind.RecordDeclaration);
        });
    }

    /// <summary>只對已辨識的具體交付入口執行共用邊界規則。</summary>
    private static void AnalyzeDelivery(SyntaxNodeAnalysisContext context)
    {
        var declaration = (TypeDeclarationSyntax)context.Node;
        if (context.SemanticModel.GetDeclaredSymbol(declaration, context.CancellationToken)
            is not { TypeKind: TypeKind.Class, IsAbstract: false } entryPoint) return;

        var classifier = RoleClassifier.For(context.Compilation, context.Options);
        if (!classifier.Is(entryPoint, "grpc-service") && !classifier.Is(entryPoint, "background-service")) return;

        DeliveryBoundaryChecks.AnalyzePersistenceAccess(context, declaration, classifier, RuleDescriptors.DeliveryPersistenceAccess);
        DeliveryBoundaryChecks.AnalyzeDirectConstruction(context, declaration, classifier, RuleDescriptors.DeliveryDirectConstruction);
        DeliveryBoundaryChecks.AnalyzeInjectedDependencies(context, declaration, entryPoint, classifier,
            RuleDescriptors.DeliveryForbiddenDependency);
    }
}
