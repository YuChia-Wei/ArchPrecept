using System;
using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace ArchPrecept.Analyzers.Core;

/// <summary>統一處理產品規則的啟用條件、嚴重性與角色證據，讓不同分析器回報的診斷都能追溯到受檢型別。</summary>
internal static class DiagnosticReporting
{
    /// <summary>在造成違規的操作位置回報診斷，以包含該操作的型別判斷規則是否適用。</summary>
    internal static void Report(OperationAnalysisContext context, DiagnosticDescriptor descriptor, Location location, params object[] arguments)
    {
        var diagnostic = Create(RoleClassifier.For(context.Compilation, context.Options), descriptor, location,
            context.ContainingSymbol.ContainingType, arguments);
        if (diagnostic is not null) context.ReportDiagnostic(diagnostic);
    }

    /// <summary>在呼叫端標示違規位置，並以操作所指向的目標型別判斷適用規則及角色。</summary>
    internal static void ReportForType(OperationAnalysisContext context, DiagnosticDescriptor descriptor, Location location,
        ITypeSymbol subject, params object[] arguments)
    {
        var diagnostic = Create(RoleClassifier.For(context.Compilation, context.Options), descriptor, location, subject, arguments);
        if (diagnostic is not null) context.ReportDiagnostic(diagnostic);
    }
    /// <summary>回報型別或成員宣告的診斷，依規則目錄尋找第一個符合的角色。</summary>
    internal static void Report(SymbolAnalysisContext context, DiagnosticDescriptor descriptor, Location location, params object[] arguments)
    {
        Report(context, descriptor, location, null, arguments);
    }

    /// <summary>回報符號診斷。若檢查時已辨識出特定角色，沿用該次比對的證據。</summary>
    internal static void Report(SymbolAnalysisContext context, DiagnosticDescriptor descriptor, Location location, RoleMatch? evidence, params object[] arguments)
    {
        var subject = context.Symbol as INamedTypeSymbol ?? context.Symbol.ContainingType;
        var diagnostic = Create(RoleClassifier.For(context.Compilation, context.Options), descriptor, location, subject, arguments, evidence);
        if (diagnostic is not null) context.ReportDiagnostic(diagnostic);
    }

    /// <summary>從語法節點往外尋找最近的型別宣告，讓診斷記錄實際包含違規程式碼的型別。</summary>
    internal static void Report(SyntaxNodeAnalysisContext context, DiagnosticDescriptor descriptor, Location location, params object[] arguments)
    {
        var declaration = context.Node.AncestorsAndSelf().OfType<BaseTypeDeclarationSyntax>().FirstOrDefault();
        var subject = declaration is null ? context.ContainingSymbol?.ContainingType
            : context.SemanticModel.GetDeclaredSymbol(declaration, context.CancellationToken) as INamedTypeSymbol;
        var diagnostic = Create(RoleClassifier.For(context.Compilation, context.Options), descriptor, location, subject, arguments);
        if (diagnostic is not null) context.ReportDiagnostic(diagnostic);
    }

    /// <summary>略過未啟用的規則，為其餘違規附上規則編號、受檢型別及角色依據。編譯器仍會套用最後的嚴重性設定。</summary>
    private static Diagnostic? Create(RoleClassifier classifier, DiagnosticDescriptor descriptor, Location location,
        ITypeSymbol? subject, object[] arguments, RoleMatch? roleEvidence = null)
    {
        var config = classifier.Configuration;
        if (!classifier.IsEnabled(descriptor.Id, subject)) return null;
        var evidence = roleEvidence ?? RuleCatalog.GetRoles(descriptor.Id).Select(role => classifier.Match(subject, role))
            .FirstOrDefault(match => match.Matched) ?? RoleMatch.None;
        var properties = ImmutableDictionary<string, string?>.Empty
            .Add("ruleId", RuleCatalog.Value(descriptor.Id, "id"))
            .Add("diagnosticId", descriptor.Id).Add("status", "failed")
            .Add("role", evidence.Role).Add("roleEvidence", evidence.Evidence).Add("confidence", evidence.Confidence)
            .Add("contract", evidence.Contract).Add("type", subject?.ToDisplayString());
        var severity = config.Severity(descriptor.Id);
        if (severity is not null)
        {
            var selected = severity == "error" ? DiagnosticSeverity.Error
                : severity == "warning" ? DiagnosticSeverity.Warning
                : severity == "suggestion" ? DiagnosticSeverity.Info : DiagnosticSeverity.Hidden;
            descriptor = new DiagnosticDescriptor(descriptor.Id, descriptor.Title, descriptor.MessageFormat,
                descriptor.Category, selected, true, descriptor.Description, descriptor.HelpLinkUri, descriptor.CustomTags.ToArray());
        }
        return Diagnostic.Create(descriptor, location, properties, arguments);
    }
}
