using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace ArchPrecept.Analyzers.Core;

/// <summary>供 HTTP 控制器、gRPC 服務與背景服務共用，檢查入口如何存取資料、建立應用程式物件及接收相依物件。</summary>
internal static class DeliveryBoundaryChecks
{
    /// <summary>分別檢查入口對資料庫內容物件的型別參考和已知持久化寫入方法的呼叫。兩者可以在同一段程式碼中各自回報。</summary>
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

    /// <summary>找出直接建立處理常式或使用案例的運算式，包含由目標型別推斷要建立哪一個物件的 new 寫法。</summary>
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

    /// <summary>檢查執行個體建構子的參數型別，只在參數所屬的宣告片段回報，避免部分類別重複收到同一筆診斷。</summary>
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

    /// <summary>判斷注入的型別是否讓入口直接操作處理常式、訊息匯流排、領域服務、領域事件分派器或資料存取服務。純查詢例外只放行符合條件的查詢相依。</summary>
    private static bool IsForbiddenDependency(ITypeSymbol type, RoleClassifier classifier, bool allowPureQuery) =>
        classifier.Is(type, "handler") || classifier.Is(type, "bus")
        || classifier.Is(type, "domain-event-dispatcher") || classifier.Is(type, "domain-service")
        || ((classifier.Is(type, "repository") || classifier.Is(type, "query-service"))
            && !(allowPureQuery && RepositoryPortView.IsQueryOnly(type, classifier)));

    /// <summary>列出目前入口宣告中的語法節點，停在巢狀型別的邊界，避免把內層型別的操作歸給外層入口。</summary>
    private static IEnumerable<SyntaxNode> OwnedNodes(TypeDeclarationSyntax declaration) =>
        declaration.DescendantNodes(node => node == declaration || node is not BaseTypeDeclarationSyntax);
}
