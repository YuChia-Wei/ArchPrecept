using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace ArchPrecept.Analyzers.Core;

/// <summary>共用 HTTP 與非 HTTP 交付入口的 Use Case 邊界判定。</summary>
internal static class DeliveryBoundaryChecks
{
    /// <summary>偵測對 <c>DbContext</c> 或已辨識持久化契約的寫入方法的直接使用。</summary>
    internal static void AnalyzePersistenceAccess(SyntaxNodeAnalysisContext context, TypeDeclarationSyntax declaration,
        RoleClassifier classifier, DiagnosticDescriptor descriptor)
    {
        if (!classifier.Configuration.IsEnabled(descriptor.Id)) return;
        foreach (var typeSyntax in OwnedNodes(declaration).OfType<TypeSyntax>())
        {
            var type = context.SemanticModel.GetTypeInfo(typeSyntax, context.CancellationToken).Type;
            if (type is not null && classifier.Is(type, "db-context"))
                DiagnosticReporting.Report(context, descriptor, typeSyntax.GetLocation(), declaration.Identifier.ValueText, type.Name);
        }

        foreach (var invocation in OwnedNodes(declaration).OfType<InvocationExpressionSyntax>())
        {
            if (context.SemanticModel.GetSymbolInfo(invocation, context.CancellationToken).Symbol is IMethodSymbol method
                && PersistenceWriteFacts.IsWrite(method, classifier))
                DiagnosticReporting.Report(context, descriptor, invocation.GetLocation(), declaration.Identifier.ValueText, method.Name);
        }
    }

    /// <summary>偵測直接建立 Handler 或 Use Case，包含目標型別推斷的 <c>new()</c>。</summary>
    internal static void AnalyzeDirectConstruction(SyntaxNodeAnalysisContext context, TypeDeclarationSyntax declaration,
        RoleClassifier classifier, DiagnosticDescriptor descriptor)
    {
        if (!classifier.Configuration.IsEnabled(descriptor.Id)) return;
        foreach (var creation in OwnedNodes(declaration).OfType<BaseObjectCreationExpressionSyntax>())
        {
            var type = context.SemanticModel.GetTypeInfo(creation, context.CancellationToken).Type;
            if (type is null || !(classifier.Is(type, "handler") || classifier.Is(type, "use-case"))) continue;
            var location = creation is ObjectCreationExpressionSyntax explicitCreation
                ? explicitCreation.Type.GetLocation()
                : creation.GetLocation();
            DiagnosticReporting.Report(context, descriptor, location, declaration.Identifier.ValueText, type.Name);
        }
    }

    /// <summary>檢查本次來源宣告的建構式相依，避免從其他 partial 宣告重複回報。</summary>
    internal static void AnalyzeInjectedDependencies(SyntaxNodeAnalysisContext context, TypeDeclarationSyntax declaration,
        INamedTypeSymbol entryPoint, RoleClassifier classifier, DiagnosticDescriptor descriptor, bool allowPureQuery = false)
    {
        if (!classifier.Configuration.IsEnabled(descriptor.Id)) return;
        foreach (var parameter in entryPoint.InstanceConstructors.SelectMany(constructor => constructor.Parameters))
        {
            var location = parameter.Locations.FirstOrDefault(candidate => candidate.SourceTree == declaration.SyntaxTree
                && declaration.Span.Contains(candidate.SourceSpan));
            if (location is not null && IsForbiddenDependency(parameter.Type, classifier, allowPureQuery))
                DiagnosticReporting.Report(context, descriptor, location, entryPoint.Name, parameter.Type.Name);
        }
    }

    /// <summary>辨識繞過 Use Case 的直接相依，僅讓已明選的 HTTP 入口使用純查詢例外。</summary>
    private static bool IsForbiddenDependency(ITypeSymbol type, RoleClassifier classifier, bool allowPureQuery) =>
        classifier.Is(type, "handler") || classifier.Is(type, "bus")
        || classifier.Is(type, "domain-event-dispatcher") || classifier.Is(type, "domain-service")
        || ((classifier.Is(type, "repository") || classifier.Is(type, "query-service"))
            && !(allowPureQuery && RepositoryPortView.IsQueryOnly(type, classifier)));

    /// <summary>只走訪本宣告擁有的節點，巢狀型別由自身角色決定是否分析。</summary>
    private static IEnumerable<SyntaxNode> OwnedNodes(TypeDeclarationSyntax declaration) =>
        declaration.DescendantNodes(node => node == declaration || node is not BaseTypeDeclarationSyntax);
}
