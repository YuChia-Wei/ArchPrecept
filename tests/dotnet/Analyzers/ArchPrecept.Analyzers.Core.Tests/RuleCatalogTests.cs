using System.Xml.Linq;
using System.Xml.Schema;
using Xunit;

namespace ArchPrecept.Analyzers.Core.Tests;

public sealed class RuleCatalogTests
{
    [Fact]
    public void Dotnet_descriptors_match_shared_policy_and_dotnet_bindings()
    {
        var root = DiagnosticDocumentationCoverageTests.FindRepositoryRoot();
        var catalog = LoadValidated(root, "catalog.xml", "catalog.xsd");
        var bindings = LoadValidated(root, "dotnet/bindings.xml", "bindings.xsd");
        Assert.Equal("dotnet", (string?)bindings.Attribute("language"));
        var rules = catalog.Elements("Rule").ToDictionary(r => (string)r.Attribute("diagnostic")!);
        var supported = bindings.Elements("Binding").ToDictionary(b => (string)b.Attribute("diagnostic")!);
        Assert.Equal(supported.Keys.Order(), RuleCatalog.Ids.Order());
        foreach (var (id, binding) in supported)
        {
            Assert.True(rules.ContainsKey(id), $"Missing shared definition for {id}");
            var rule = rules[id];
            var descriptor = RuleCatalog.Descriptor(id);
            Assert.Equal("roslyn-analyzer", (string?)binding.Attribute("mechanism"));
            Assert.Equal((string)rule.Attribute("title")!, descriptor.Title.ToString());
            Assert.Equal((string)rule.Attribute("severity")!, descriptor.DefaultSeverity.ToString());
            Assert.Equal((string)binding.Attribute("message")!, descriptor.MessageFormat.ToString());
            Assert.Equal((string?)binding.Attribute("description") ?? (string)rule.Attribute("description")!, descriptor.Description.ToString());
            Assert.All(RuleCatalog.GetProfiles(id), profile => Assert.Contains(profile, AnalyzerConfiguration.ProfileNames));
            Assert.All(RuleCatalog.GetRoles(id), role => Assert.Contains(role, AnalyzerConfiguration.Roles));
            foreach (var key in new[] { "document", "source" })
                Assert.True(File.Exists(Path.Combine(root, (string)rule.Attribute(key)!)), $"{id} has broken {key} link");
            foreach (var key in new[] { "implementation", "tests" })
                Assert.True(File.Exists(Path.Combine(root, (string)binding.Attribute(key)!)), $"{id} has broken {key} link");
        }
    }

    private static XElement LoadValidated(string root, string file, string schema)
    {
        var document = XDocument.Load(Path.Combine(root, "rules", file));
        var schemas = new XmlSchemaSet();
        schemas.Add(null, Path.Combine(root, "rules", schema));
        document.Validate(schemas, null);
        return document.Root!;
    }

    [Theory]
    [InlineData("catalog.xml", "catalog.xsd", "Rule", "title")]
    [InlineData("dotnet/bindings.xml", "bindings.xsd", "Binding", "message")]
    public void Schema_rejects_reused_identifiers_and_missing_metadata(string file, string schema, string element, string attribute)
    {
        var root = DiagnosticDocumentationCoverageTests.FindRepositoryRoot();
        var schemas = new XmlSchemaSet();
        schemas.Add(null, Path.Combine(root, "rules", schema));
        var document = XDocument.Load(Path.Combine(root, "rules", file));
        var first = document.Root!.Elements(element).First();
        document.Root.Add(new XElement(first));
        first.Attribute(attribute)!.Remove();
        var errors = new List<string>();
        document.Validate(schemas, (_, args) => errors.Add(args.Message));
        Assert.True(errors.Count >= 2);
    }
}
