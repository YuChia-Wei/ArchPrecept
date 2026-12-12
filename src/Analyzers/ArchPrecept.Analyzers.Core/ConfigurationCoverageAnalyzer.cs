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

/// <summary>回報無效設定、組件評估範圍及採用者明確宣告型別的適用狀態。</summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class ConfigurationCoverageAnalyzer : DiagnosticAnalyzer
{
    /// <summary>建立分析器實例；規則與角色設定由每次編譯提供，不保存 consumer 執行期狀態。</summary>
    public ConfigurationCoverageAnalyzer() { }

    internal static readonly DiagnosticDescriptor InvalidConfiguration = new("APDDD0001", "Invalid ArchPrecept configuration",
        "ArchPrecept configuration: {0}", "Configuration", DiagnosticSeverity.Error, true,
        helpLinkUri: DocumentationLinks.For("docs/diagnostics/APDDD0001.md"),
        customTags: new[] { WellKnownDiagnosticTags.NotConfigurable, WellKnownDiagnosticTags.CompilationEnd });
    internal static readonly DiagnosticDescriptor Coverage = new("APDDD0002", "ArchPrecept evaluation scope",
        "{0}: {1} ({2})", "Coverage", DiagnosticSeverity.Info, true,
        helpLinkUri: DocumentationLinks.For("docs/diagnostics/APDDD0002.md"));

    /// <summary>取得設定與覆蓋狀態診斷。</summary>
    /// <value>APDDD0001 為不可設定的錯誤。APDDD0002 預設為資訊，嚴重性可透過 Roslyn 設定。</value>
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => ImmutableArray.Create(InvalidConfiguration, Coverage);

    /// <summary>註冊編譯結束回報，不因沒有來源符號而遺漏無效設定。</summary>
    /// <param name="context">Roslyn 提供的註冊環境；由編譯器管理分析與取消生命週期。</param>
    public override void Initialize(AnalysisContext context)
    {
        // Report exclusions at generated declarations; this analyzer does not run product rules.
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.Analyze | GeneratedCodeAnalysisFlags.ReportDiagnostics);
        context.EnableConcurrentExecution();
        context.RegisterCompilationAction(Analyze);
    }

    /// <summary>分別回報設定錯誤與已宣告的各規則適用狀態。</summary>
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
                if (!config.IsEnabled(id) || config.Severity(id) == "none" || IsSuppressed(context, type, id, checksCallSite))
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

    /// <summary>摘要只包含設定有效時，本次來源組件辨識到的角色。</summary>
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

    /// <summary>統計本組件非生成的具名型別及其角色，每個 partial 型別只計一次。</summary>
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

    /// <summary>檢查標準 Roslyn 對檔案或 compilation 的停用設定。</summary>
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

    /// <summary>判斷受檢宣告所在檔案的規則設定，避免另一個 partial 片段的設定掩蓋停用狀態。</summary>
    internal static bool IsDisabledInTree(Compilation compilation, AnalyzerOptions options, SyntaxTree tree, string id,
        CancellationToken cancellationToken) =>
        (compilation.Options.SyntaxTreeOptionsProvider?.TryGetDiagnosticValue(tree, id, cancellationToken, out var effective) == true
            && effective == ReportDiagnostic.Suppress)
        || (options.AnalyzerConfigOptionsProvider.GetOptions(tree)
            .TryGetValue("dotnet_diagnostic." + id + ".severity", out var value) && value == "none");

    /// <summary>明確列出各檢查支援的宣告形狀，避免 interface 或 abstract 被當成完整執行。</summary>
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

    /// <summary>辨識工具產生的型別或成員，包含手寫 partial 型別中的產生成員。</summary>
    internal static bool IsGenerated(ISymbol symbol) => IsGenerated(symbol, null, default);

    /// <summary>以型別屬性及全部宣告來源判斷生成碼，容許混合手寫與生成的 partial 型別。</summary>
    private static bool IsGenerated(ISymbol symbol, Dictionary<SyntaxTree, bool>? generatedTrees, CancellationToken cancellationToken) =>
        symbol.DeclaringSyntaxReferences.Length == 0
            ? symbol.GetAttributes().Any(IsGenerationAttribute)
            : symbol.DeclaringSyntaxReferences.All(reference => IsGeneratedDeclaration(symbol, reference, generatedTrees, cancellationToken));

    /// <summary>辨識標示工具或編譯器產生程式碼的屬性。</summary>
    private static bool IsGenerationAttribute(AttributeData attribute) => attribute.AttributeClass?.ToDisplayString() is
        "System.CodeDom.Compiler.GeneratedCodeAttribute" or "System.Runtime.CompilerServices.CompilerGeneratedAttribute";

    /// <summary>依檔頭、檔名及屬性所屬的實際宣告判斷單一 partial 片段。</summary>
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

    private static readonly string[] GeneratedFileSuffixes = { ".g.cs", ".g.i.cs", ".generated.cs", ".designer.cs" };

    /// <summary>辨識生成檔名及檔頭，組件巡覽時重用同一語法樹的判定。</summary>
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

    /// <summary>建立含機器可讀狀態與角色證據的覆蓋診斷。</summary>
    internal static Diagnostic Status(Location location, string type, string role, string id, string status, string reason, RoleMatch match,
        string scopeKind = "type")
    {
        var properties = ImmutableDictionary<string, string?>.Empty.Add("scopeKind", scopeKind).Add("type", type).Add("role", role)
            .Add("diagnosticId", id).Add("ruleId", RuleCatalog.Contains(id) ? RuleCatalog.Value(id, "id") : "")
            .Add("status", status).Add("reason", reason).Add("roleEvidence", match.Evidence).Add("confidence", match.Confidence);
        return Diagnostic.Create(Coverage, location, properties, type + (id.Length == 0 ? "" : " / " + id), status, reason);
    }
}
