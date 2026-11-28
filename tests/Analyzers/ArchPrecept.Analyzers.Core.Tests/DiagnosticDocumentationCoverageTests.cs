using System.Text.RegularExpressions;
using Xunit;

namespace ArchPrecept.Analyzers.Core.Tests;

public sealed class DiagnosticDocumentationCoverageTests
{
    private static readonly string[] RequiredSections =
    [
        "## 目的與預設嚴重性",
        "## 適用範圍與觸發條件",
        "## 違規範例",
        "## 合規範例",
        "## 修正指引",
        "## 已知限制與例外",
        "## 設定與 Suppression",
        "## 對應實作與測試"
    ];

    [Fact]
    public void Every_analyzer_diagnostic_has_a_complete_zh_tw_manual()
    {
        var repositoryRoot = FindRepositoryRoot();
        var descriptors = typeof(RepositoryQueryMethodAnalyzer).Assembly.GetTypes()
            .Where(type => !type.IsAbstract && typeof(Microsoft.CodeAnalysis.Diagnostics.DiagnosticAnalyzer).IsAssignableFrom(type))
            .Select(type => (Microsoft.CodeAnalysis.Diagnostics.DiagnosticAnalyzer)Activator.CreateInstance(type)!)
            .SelectMany(analyzer => analyzer.SupportedDiagnostics).GroupBy(descriptor => descriptor.Id)
            .Select(group => group.First()).ToArray();
        var diagnosticIds = descriptors.Select(descriptor => descriptor.Id)
            .Order()
            .ToArray();

        Assert.Equal(RuleCatalog.Ids.Concat(new[] { "APDDD0001", "APDDD0002" }).Order(), diagnosticIds);
        Assert.Equal(diagnosticIds.Length, diagnosticIds.Distinct(StringComparer.Ordinal).Count());

        var documentationDirectory = Path.Combine(repositoryRoot, "docs", "diagnostics");
        var indexPath = Path.Combine(documentationDirectory, "README.md");
        Assert.True(File.Exists(indexPath), "找不到分析器 Diagnostic 說明書索引 docs/diagnostics/README.md。");

        var index = File.ReadAllText(indexPath);
        AssertMetadataField(index, "document_id", "DOC-DIAGNOSTICS");
        Assert.Matches("(?m)^document_version: \"?[0-9]+\\.[0-9]+\"?", index);
        AssertMetadataField(index, "status", "draft");
        AssertMetadataField(index, "lang", "zh-TW");
        AssertMetadataField(index, "canonical_path", "docs/diagnostics/README.md");

        var documentedIds = Directory.EnumerateFiles(documentationDirectory, "APDDD*.md", SearchOption.TopDirectoryOnly)
            .Select(Path.GetFileNameWithoutExtension)
            .Order()
            .ToArray();
        Assert.Equal(diagnosticIds, documentedIds);

        foreach (var diagnosticId in diagnosticIds)
        {
            var documentPath = Path.Combine(documentationDirectory, $"{diagnosticId}.md");
            Assert.True(File.Exists(documentPath), $"找不到 {diagnosticId} 的說明書：{documentPath}");

            var document = File.ReadAllText(documentPath);
            AssertMetadataField(document, "diagnostic_id", diagnosticId);
            Assert.Matches("(?m)^document_version: \"?[0-9]+\\.[0-9]+\"?", document);
            AssertMetadataField(document, "status", "draft");
            AssertMetadataField(document, "lang", "zh-TW");
            AssertMetadataField(document, "canonical_path", $"docs/diagnostics/{diagnosticId}.md");

            foreach (var section in RequiredSections)
            {
                Assert.Contains(section, document, StringComparison.Ordinal);
            }

            Assert.Contains($"[{diagnosticId}]({diagnosticId}.md)", index, StringComparison.Ordinal);
            Assert.Matches("^[a-f0-9]{40}$", DocumentationLinks.SourceRevision);
            Assert.Equal($"https://github.com/YuChia-Wei/ArchPrecept/blob/{DocumentationLinks.SourceRevision}/docs/diagnostics/{diagnosticId}.md",
                descriptors.Single(descriptor => descriptor.Id == diagnosticId).HelpLinkUri);
        }
    }

    private static void AssertMetadataField(string document, string field, string value)
    {
        var pattern = $"(?m)^{Regex.Escape(field)}:\\s*\\\"?{Regex.Escape(value)}\\\"?\\s*$";
        Assert.Matches(pattern, document);
    }

    internal static string FindRepositoryRoot([System.Runtime.CompilerServices.CallerFilePath] string sourcePath = "")
    {
        foreach (var startPath in new[] { Path.GetDirectoryName(sourcePath)!, AppContext.BaseDirectory, Directory.GetCurrentDirectory() })
        {
            for (var directory = new DirectoryInfo(startPath); directory is not null; directory = directory.Parent)
            {
                if (File.Exists(Path.Combine(directory.FullName, "ArchPrecept.slnx")))
                {
                    return directory.FullName;
                }
            }
        }

        throw new DirectoryNotFoundException("找不到 ArchPrecept.slnx，因此無法判定說明書根目錄。");
    }
}
