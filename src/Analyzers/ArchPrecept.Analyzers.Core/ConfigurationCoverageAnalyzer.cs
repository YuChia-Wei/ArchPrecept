using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Globalization;
using System.Linq;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;

namespace ArchPrecept.Analyzers.Core;

/// <summary>回報設定錯誤、組件中辨識到的角色，以及各個指定型別能否套用規則。適用範圍不能用來推斷檢查已經執行。</summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class ConfigurationCoverageAnalyzer : DiagnosticAnalyzer
{
    /// <summary>建立檢查設定與評估範圍的分析器，實際設定由每次編譯提供。</summary>
    public ConfigurationCoverageAnalyzer() { }

    /// <summary>設定檔無效或指定的契約無法解析時回報的錯誤。不能藉由調整嚴重性略過。</summary>
    internal static readonly DiagnosticDescriptor InvalidConfiguration = new("APDDD0001", "Invalid ArchPrecept configuration",
        "ArchPrecept configuration: {0}", "Configuration", DiagnosticSeverity.Error, true,
        helpLinkUri: DocumentationLinks.For("docs/diagnostics/APDDD0001.md"),
        customTags: new[] { WellKnownDiagnosticTags.NotConfigurable, WellKnownDiagnosticTags.CompilationEnd });
    /// <summary>記錄組件、型別或成員的適用範圍及未評估原因，供使用者和報告工具核對分析結果。</summary>
    internal static readonly DiagnosticDescriptor Coverage = new("APDDD0002", "ArchPrecept evaluation scope",
        "{0}: {1} ({2})", "Coverage", DiagnosticSeverity.Info, true,
        helpLinkUri: DocumentationLinks.For("docs/diagnostics/APDDD0002.md"));

    /// <summary>列出設定錯誤 APDDD0001 與評估範圍 APDDD0002 的診斷描述。</summary>
    /// <value>APDDD0001 為不可設定的錯誤。APDDD0002 預設為資訊，嚴重性可透過 Roslyn 設定。</value>
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => ImmutableArray.Create(InvalidConfiguration, Coverage);

    /// <summary>註冊整次編譯的檢查，讓沒有手寫型別的組件也能回報設定問題及排除原因。</summary>
    /// <param name="context">Roslyn 提供的分析註冊環境，用來註冊整次編譯的設定檢查。</param>
    public override void Initialize(AnalysisContext context)
    {
        // Report exclusions at generated declarations; this analyzer does not run product rules.
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.Analyze | GeneratedCodeAnalysisFlags.ReportDiagnostics);
        context.EnableConcurrentExecution();
        context.RegisterCompilationAction(Analyze);
    }

    /// <summary>先回報設定錯誤，再依收到的設定檔與 Expected 宣告，分別判斷組件、型別及規則的適用狀態。</summary>
    private static void Analyze(CompilationAnalysisContext context)
    {
        var classifier = RoleClassifier.For(context.Compilation, context.Options);
        var config = classifier.Configuration;
        foreach (var error in config.Errors)
            context.ReportDiagnostic(Diagnostic.Create(InvalidConfiguration, Location.None, error));
        if (config.HasConfigurationFile)
            context.ReportDiagnostic(AssemblyStatus(context, classifier));
        foreach (var expected in config.Expected)
        {
            var type = context.Compilation.GetTypeByMetadataName(expected.Key);
            var location = type?.Locations.FirstOrDefault(candidate => candidate.IsInSource) ?? Location.None;
            var match = classifier.Match(type, expected.Value);
            var rules = RuleCatalog.Ids.Where(id => RuleCatalog.GetRoles(id).Contains(expected.Value)).OrderBy(id => id).ToArray();
            if (config.Errors.Count != 0 || type is null || !match.Matched)
            {
                context.ReportDiagnostic(Status(location, expected.Key, expected.Value, "", "not-evaluated",
                    config.Errors.Count != 0 ? "invalid configuration" : type is null ? "type is missing or ambiguous" : "role is not recognized", match));
                continue;
            }
            if (rules.Length == 0)
                context.ReportDiagnostic(Status(location, expected.Key, expected.Value, "", "not-applicable", "no rule targets this role", match));
            foreach (var id in rules)
            {
                var state = "applicable";
                var reason = "role and declaration are eligible (execution requires separate evidence)";
                var checksCallSite = id is "APDDD1027" or "APDDD1028";
                if (!classifier.IsEnabled(id, type) || IsSuppressed(context, type, id, checksCallSite))
                { state = "disabled"; reason = "profile, rule override or compiler severity disables this rule"; }
                else if (id == RuleDescriptors.EntityInitializer.Id && config.IsTestProject)
                { state = "not-applicable"; reason = "entity object initializers are allowed in test projects"; }
                else if (!checksCallSite && (!type.Locations.Any(candidate => candidate.IsInSource) || IsGenerated(type)))
                { state = "not-evaluated"; reason = "metadata-only or generated declaration is excluded"; }
                else if (id is "APDDD1018" or "APDDD1019" && match.Confidence != "high")
                { state = "not-evaluated"; reason = "ValueObject rules require an explicit or built-in contract, not a naming convention"; }
                else if (expected.Value is "entity" or "aggregate" && RuleCatalog.GetProfiles(id).Contains("ddd")
                    && !EntityRuleFacts.IsEntity(classifier, type))
                { state = "not-evaluated"; reason = "entity rules require an explicit or built-in entity or aggregate contract"; }
                else if (!Supports(type, id))
                { state = "not-applicable"; reason = "this rule does not analyze this declaration kind or abstract shape"; }
                else if (id == RuleDescriptors.EntityClockParameter.Id
                    && !type.GetMembers().OfType<IMethodSymbol>().Any(EntityPurityAnalyzer.HasClockParameterTargets))
                { state = "not-applicable"; reason = "no declared ordinary or explicit interface method parameters"; }
                else if (checksCallSite)
                { reason = "eligible entity target; each non-generated call site uses its own compiler settings"; }
                else if (id is "APDDD1020" or "APDDD1021" && match.Confidence != "high")
                { state = "not-evaluated"; reason = "outbound adapter rules require an explicit or built-in contract"; }
                context.ReportDiagnostic(Status(location, expected.Key, expected.Value, id, state, reason, match));
            }
        }
    }

    /// <summary>建立沒有來源位置的組件摘要，區分設定無效、沒有辨識到角色及已辨識到角色三種情況。</summary>
    private static Diagnostic AssemblyStatus(CompilationAnalysisContext context, RoleClassifier classifier)
    {
        var config = classifier.Configuration;
        var valid = config.Errors.Count == 0;
        var assembly = context.Compilation.Assembly.Identity.Name;
        var roles = valid ? SummarizeRoles(context, classifier) : "";
        var status = !valid ? "not-evaluated" : roles.Length == 0 ? "no-recognized-roles" : "configured";
        var reason = !valid ? "invalid configuration; see APDDD0001"
            : roles.Length == 0 ? "configuration loaded; no recognized roles in source types"
            : "configuration loaded; role counts do not attest rule execution or conformance";
        var properties = ImmutableDictionary<string, string?>.Empty.Add("scopeKind", "assembly")
            .Add("assembly", assembly).Add("layer", valid ? config.Layer ?? "" : "")
            .Add("profiles", valid ? string.Join(",", config.Profiles.OrderBy(profile => profile, StringComparer.Ordinal)) : "")
            .Add("roles", roles).Add("status", status).Add("reason", reason);
        return Diagnostic.Create(Coverage, Location.None, properties, assembly, status, reason);
    }

    /// <summary>統計目前組件中手寫型別的角色，包含巢狀型別。同一個部分型別的每個角色只計一次。</summary>
    private static string SummarizeRoles(CompilationAnalysisContext context, RoleClassifier classifier)
    {
        var counts = new SortedDictionary<string, int>(StringComparer.Ordinal);
        var generatedTrees = new Dictionary<SyntaxTree, bool>();
        var pending = new Stack<INamespaceOrTypeSymbol>();
        pending.Push(context.Compilation.SourceModule.GlobalNamespace);
        while (pending.Count > 0)
        {
            context.CancellationToken.ThrowIfCancellationRequested();
            var current = pending.Pop();
            foreach (var member in current.GetTypeMembers()) pending.Push(member);
            if (current is INamespaceSymbol ns)
            {
                foreach (var member in ns.GetNamespaceMembers()) pending.Push(member);
            }
            else if (current is INamedTypeSymbol type && !type.IsImplicitlyDeclared && type.DeclaringSyntaxReferences.Length != 0
                && !IsGenerated(type, generatedTrees, context.CancellationToken))
            {
                foreach (var role in classifier.MatchedRoles(type))
                {
                    counts.TryGetValue(role, out var count);
                    counts[role] = count + 1;
                }
            }
        }
        return string.Join(",", counts.Select(entry => entry.Key + ":" + entry.Value.ToString(CultureInfo.InvariantCulture)));
    }

    /// <summary>檢查整次編譯是否停用規則。宣告型規則另檢查所有手寫部分是否都停用，呼叫端規則則由操作所在檔案決定。</summary>
    private static bool IsSuppressed(CompilationAnalysisContext context, INamedTypeSymbol type, string id, bool checksCallSite)
    {
        if (context.Compilation.Options.SpecificDiagnosticOptions.TryGetValue(id, out var setting) && setting == ReportDiagnostic.Suppress)
            return true;
        if (checksCallSite) return false;
        var declarations = type.DeclaringSyntaxReferences.Where(reference =>
            !IsGeneratedDeclaration(type, reference, null, context.CancellationToken)).ToArray();
        return declarations.Length != 0 && declarations.All(reference => IsDisabledInTree(
            context.Compilation, context.Options, reference.SyntaxTree, id, context.CancellationToken));
    }

    /// <summary>檢查指定原始檔的編譯器選項或診斷嚴重性設定是否停用這條規則。</summary>
    internal static bool IsDisabledInTree(Compilation compilation, AnalyzerOptions options, SyntaxTree tree, string id,
        CancellationToken cancellationToken) =>
        (compilation.Options.SyntaxTreeOptionsProvider?.TryGetDiagnosticValue(tree, id, cancellationToken, out var effective) == true
            && effective == ReportDiagnostic.Suppress)
        || (options.AnalyzerConfigOptionsProvider.GetOptions(tree)
            .TryGetValue("dotnet_diagnostic." + id + ".severity", out var value) && value == "none");

    /// <summary>依介面、類別、結構及抽象宣告等條件，判斷這條規則能否檢查指定型別。</summary>
    private static bool Supports(INamedTypeSymbol type, string id)
    {
        if (id == "APDDD1015") return type.TypeKind == TypeKind.Interface || !type.IsAbstract;
        if (id == "APDDD1016") return type.TypeKind is TypeKind.Class or TypeKind.Struct;
        if (id == "APDDD1027") return type.TypeKind is TypeKind.Interface or TypeKind.Class or TypeKind.Struct;
        if (id is "APDDD1001" or "APDDD1018" or "APDDD1019") return true;
        if (id is "APDDD1020" or "APDDD1021") return OutboundAdapterAnalyzer.IsConcreteClass(type);
        if (id is "APDDD1004" or "APDDD1005" or "APDDD1006" or "APDDD1014" or "APDDD1022" or "APDDD1023" or "APDDD1024")
            return type.TypeKind == TypeKind.Class && !type.IsAbstract;
        return type.TypeKind is TypeKind.Class or TypeKind.Struct;
    }

    /// <summary>辨識由工具或編譯器產生的宣告，包含手寫型別內由工具產生的成員。</summary>
    internal static bool IsGenerated(ISymbol symbol) => IsGenerated(symbol, null, default);

    /// <summary>有原始碼時逐一檢查宣告，所有部分都屬於產生的程式碼才排除整個符號。沒有原始碼時改看標記屬性。</summary>
    private static bool IsGenerated(ISymbol symbol, Dictionary<SyntaxTree, bool>? generatedTrees, CancellationToken cancellationToken) =>
        symbol.DeclaringSyntaxReferences.Length == 0
            ? symbol.GetAttributes().Any(IsGenerationAttribute)
            : symbol.DeclaringSyntaxReferences.All(reference => IsGeneratedDeclaration(symbol, reference, generatedTrees, cancellationToken));

    /// <summary>檢查屬性是否為 GeneratedCodeAttribute 或 CompilerGeneratedAttribute。</summary>
    private static bool IsGenerationAttribute(AttributeData attribute) => attribute.AttributeClass?.ToDisplayString() is
        "System.CodeDom.Compiler.GeneratedCodeAttribute" or "System.Runtime.CompilerServices.CompilerGeneratedAttribute";

    /// <summary>依檔案及標記所在的實際宣告判斷某個部分是否由工具產生，保留同一型別中手寫的其他部分。</summary>
    private static bool IsGeneratedDeclaration(ISymbol symbol, SyntaxReference reference,
        Dictionary<SyntaxTree, bool>? generatedTrees, CancellationToken cancellationToken)
    {
        if (IsGeneratedTree(reference.SyntaxTree, generatedTrees, cancellationToken)) return true;
        for (ISymbol? owner = symbol; owner is not null; owner = owner.ContainingType)
        {
            foreach (var attribute in owner.GetAttributes().Where(IsGenerationAttribute))
            {
                if (attribute.ApplicationSyntaxReference is not { } site || site.SyntaxTree != reference.SyntaxTree) continue;
                if (owner.DeclaringSyntaxReferences.Length == 1 || owner.DeclaringSyntaxReferences.Any(part =>
                    part.SyntaxTree == reference.SyntaxTree && part.Span.Contains(site.Span) && part.Span.Contains(reference.Span)))
                    return true;
            }
        }
        return false;
    }

    /// <summary>辨識工具產生的檔案時使用的檔名尾碼，比對時不區分大小寫。</summary>
    private static readonly string[] GeneratedFileSuffixes = { ".g.cs", ".g.i.cs", ".generated.cs", ".designer.cs" };

    /// <summary>依檔名尾碼和檔頭註解辨識產生的檔案。統計組件角色時會重用同一棵語法樹的結果。</summary>
    private static bool IsGeneratedTree(SyntaxTree tree, Dictionary<SyntaxTree, bool>? generatedTrees, CancellationToken cancellationToken)
    {
        if (generatedTrees is not null && generatedTrees.TryGetValue(tree, out var known)) return known;

        var generated = GeneratedFileSuffixes.Any(suffix => tree.FilePath.EndsWith(suffix, StringComparison.OrdinalIgnoreCase));
        if (!generated)
        {
            generated = tree.GetRoot(cancellationToken).GetLeadingTrivia().Any(trivia =>
                (trivia.Kind() is SyntaxKind.SingleLineCommentTrivia or SyntaxKind.MultiLineCommentTrivia
                    or SyntaxKind.SingleLineDocumentationCommentTrivia or SyntaxKind.MultiLineDocumentationCommentTrivia) &&
                trivia.ToString().IndexOf("<auto-generated", StringComparison.OrdinalIgnoreCase) >= 0);
        }
        generatedTrees?.Add(tree, generated);
        return generated;
    }

    /// <summary>建立型別或成員的 APDDD0002 紀錄，附上診斷編號、適用狀態、原因及角色辨識依據。</summary>
    internal static Diagnostic Status(Location location, string type, string role, string id, string status, string reason, RoleMatch match,
        string scopeKind = "type")
    {
        var properties = ImmutableDictionary<string, string?>.Empty.Add("scopeKind", scopeKind).Add("type", type).Add("role", role)
            .Add("diagnosticId", id).Add("ruleId", RuleCatalog.Contains(id) ? RuleCatalog.Value(id, "id") : "")
            .Add("status", status).Add("reason", reason).Add("roleEvidence", match.Evidence).Add("confidence", match.Confidence);
        return Diagnostic.Create(Coverage, location, properties, type + (id.Length == 0 ? "" : " / " + id), status, reason);
    }
}
