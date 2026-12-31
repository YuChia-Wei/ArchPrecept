using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace ArchPrecept.Analyzers.Core;

/// <summary>檢查 gRPC 服務與背景服務是否直接存取資料庫、自行建立使用案例或處理常式，或從建構子取得不允許的相依物件。</summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class DeliveryComplianceAnalyzer : DiagnosticAnalyzer
{
    /// <summary>建立非 HTTP 入口分析器。每次編譯會分別判斷已啟用的規則和入口角色。</summary>
    public DeliveryComplianceAnalyzer() { }

    /// <summary>列出非 HTTP 入口的持久化存取、直接建立物件與建構子相依診斷。</summary>
    /// <value>包含 APDDD1022、APDDD1023、APDDD1024，可透過 delivery 規則組或個別規則啟用。</value>
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
        ImmutableArray.Create(RuleDescriptors.DeliveryPersistenceAccess, RuleDescriptors.DeliveryDirectConstruction,
            RuleDescriptors.DeliveryForbiddenDependency);

    /// <summary>在編譯開始時檢查規則設定。至少一條入口規則啟用時才註冊類別與記錄類別的宣告檢查。</summary>
    /// <param name="context">Roslyn 提供的分析註冊環境，用來指定要檢查的宣告或操作。</param>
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

    /// <summary>只檢查已辨識為 gRPC 或背景服務的具體類別。與控制器共用入口檢查，但不套用控制器的純查詢例外。</summary>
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
