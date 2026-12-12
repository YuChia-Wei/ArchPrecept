using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using Xunit;

namespace ArchPrecept.Analyzers.Core.Tests;

public sealed class ConfigurationCoverageAnalyzerTests
{
    [Theory]
    [InlineData("<ArchPrecept version=\"2\" />")]
    [InlineData("<ArchPrecept version=\"1\" profiles=\"typo\" />")]
    [InlineData("<ArchPrecept version=\"1\" namingConventions=\"maybe\" />")]
    [InlineData("<ArchPrecept version=\"1\" ignored=\"no\" />")]
    [InlineData("<ArchPrecept version=\"1\"><Rule id=\"APDDD9999\" /></ArchPrecept>")]
    [InlineData("<ArchPrecept version=\"1\"><Rule id=\"APDDD1001\" severity=\"fatal\" /></ArchPrecept>")]
    [InlineData("<ArchPrecept version=\"1\"><Role name=\"entity\" metadataName=\"Missing\" assembly=\"AnalyzerTests\" /></ArchPrecept>")]
    [InlineData("<ArchPrecept version=\"1\"><Role name=\"typo\" metadataName=\"Subject\" assembly=\"AnalyzerTests\" /></ArchPrecept>")]
    [InlineData("<ArchPrecept version=\"1\"><Convention role=\"entity\" /></ArchPrecept>")]
    [InlineData("<ArchPrecept version=\"1\"><Rule id=\"APDDD1001\"/><Rule id=\"APDDD1001\"/></ArchPrecept>")]
    [InlineData("""<ArchPrecept version="1"><Expected type="Subject" role="repository"/><Expected type="Subject" role="entity"/></ArchPrecept>""")]
    [InlineData("""<ArchPrecept version="1"><Convention role="repository" suffix="Store"/><Convention role="repository" suffix="Port"/></ArchPrecept>""")]
    [InlineData("<!DOCTYPE x [<!ENTITY a SYSTEM 'file:///not-read'>]><ArchPrecept version=\"1\">&a;</ArchPrecept>")]
    public async Task Invalid_configuration_is_an_actionable_error(string config)
    {
        var diagnostics = await AnalyzerTestHelper.GetDiagnosticsAsync(new ConfigurationCoverageAnalyzer(), "class Subject {}", config);
        Assert.All(diagnostics.Where(diagnostic => diagnostic.Id == "APDDD0001"),
            diagnostic => Assert.Equal(DiagnosticSeverity.Error, diagnostic.Severity));
        AssertInvalidAssemblyScope(diagnostics);
    }

    [Theory]
    [InlineData("repository", "IStock", "AnalyzerTests", "Duplicate entry")]
    [InlineData("repository", "IOrders", "WrongAssembly", "cannot uniquely resolve")]
    [InlineData("repository", "Missing", "AnalyzerTests", "cannot uniquely resolve")]
    [InlineData("aggregate-repository", "IOrders", "AnalyzerTests", "arity 2")]
    public async Task An_invalid_contract_invalidates_the_whole_role_set(string role, string second, string assembly, string reason)
    {
        var first = role == "repository" ? "IStock" : "IWrite`2";
        var diagnostics = await AnalyzerTestHelper.GetDiagnosticsAsync(new ConfigurationCoverageAnalyzer(),
            "interface IStock {} interface IOrders {} interface IWrite<T,TId> {}", projectConfig: $$"""
            <ArchPrecept version="1">
              <Role name="{{role}}" metadataName="{{first}}" assembly="AnalyzerTests" />
              <Role name="{{role}}" metadataName="{{second}}" assembly="{{assembly}}" />
            </ArchPrecept>
            """);
        Assert.Contains(reason, Assert.Single(diagnostics, d => d.Id == "APDDD0001").GetMessage());
        AssertInvalidAssemblyScope(diagnostics);
    }

    [Fact]
    public async Task Project_replaces_only_the_declared_role_set_and_counts_each_source_type_once()
    {
        var diagnostics = await AnalyzerTestHelper.GetDiagnosticsAsync(new ConfigurationCoverageAnalyzer(), """
            interface IPrevious {} interface IStock {} interface IOrders {}
            class Both : IStock, IOrders {} class Model {} namespace Other { interface IOrders {} }
            """, """
            <ArchPrecept version="1" namingConventions="false">
              <Role name="repository" metadataName="IPrevious" assembly="AnalyzerTests" />
              <Role name="entity" metadataName="Model" assembly="AnalyzerTests" />
            </ArchPrecept>
            """, """
            <ArchPrecept version="1" profiles="adapters">
              <Role name="repository" metadataName="IStock" assembly="AnalyzerTests" />
              <Role name="repository" metadataName="IOrders" assembly="AnalyzerTests" />
              <Expected type="Both" role="repository" />
              <Expected type="IPrevious" role="repository" />
              <Expected type="Other.IOrders" role="repository" />
            </ArchPrecept>
            """);
        Assert.Equal("entity:1,repository:3", Assert.Single(diagnostics, d => d.Properties["scopeKind"] == "assembly").Properties["roles"]);
        var types = diagnostics.Where(d => d.Properties["scopeKind"] == "type").ToArray();
        var adapter = Assert.Single(types, d => d.Properties["diagnosticId"] == "APDDD1020");
        Assert.Equal("Both", adapter.Properties["type"]);
        Assert.Equal("applicable", adapter.Properties["status"]);
        foreach (var type in new[] { "IPrevious", "Other.IOrders" })
            Assert.Contains(types, d => d.Properties["type"] == type && d.Properties["status"] == "not-evaluated");
    }

    [Fact]
    public async Task Duplicate_configuration_files_fail_instead_of_using_incidental_order()
    {
        var compilation = AnalyzerTestHelper.CreateCompilation("class Subject {}");
        var options = new AnalyzerOptions(ImmutableArray.Create<AdditionalText>(
            new AnalyzerTestHelper.TextFile("a/archprecept.repository.xml", "<ArchPrecept version=\"1\" />"),
            new AnalyzerTestHelper.TextFile("b/archprecept.repository.xml", "<ArchPrecept version=\"1\" />")));
        var diagnostics = await compilation.WithAnalyzers(ImmutableArray.Create<DiagnosticAnalyzer>(new ConfigurationCoverageAnalyzer()), options).GetAnalyzerDiagnosticsAsync();
        Assert.Contains("expected one AdditionalFile", Assert.Single(diagnostics, d => d.Id == "APDDD0001").GetMessage());
        AssertInvalidAssemblyScope(diagnostics);
    }

    [Theory]
    [InlineData("domain")]
    [InlineData("application")]
    [InlineData("infrastructure")]
    [InlineData("persistence")]
    [InlineData("delivery")]
    [InlineData("composition-root")]
    public async Task Project_layer_is_reported_for_a_configured_assembly_without_roles(string layer)
    {
        var diagnostics = await AnalyzerTestHelper.GetDiagnosticsAsync(new ConfigurationCoverageAnalyzer(),
            "class ConnectionFactory {}", projectConfig: $"<ArchPrecept version=\"1\" layer=\"{layer}\" />");
        var scope = Assert.Single(diagnostics);
        Assert.Equal("APDDD0002", scope.Id);
        Assert.Equal(DiagnosticSeverity.Info, scope.Severity);
        Assert.Equal(Location.None, scope.Location);
        Assert.Equal("assembly", scope.Properties["scopeKind"]);
        Assert.Equal("AnalyzerTests", scope.Properties["assembly"]);
        Assert.Equal(layer, scope.Properties["layer"]);
        Assert.Equal("legacy", scope.Properties["profiles"]);
        Assert.Equal("", scope.Properties["roles"]);
        Assert.Equal("no-recognized-roles", scope.Properties["status"]);
    }

    [Theory]
    [InlineData("")]
    [InlineData("unknown")]
    [InlineData(" Infrastructure ")]
    public async Task Invalid_project_layer_does_not_expose_a_partial_scope(string layer)
    {
        var diagnostics = await AnalyzerTestHelper.GetDiagnosticsAsync(new ConfigurationCoverageAnalyzer(), "class ConnectionFactory {}",
            repositoryConfig: "<ArchPrecept version=\"1\" profiles=\"core\" />",
            projectConfig: $"<ArchPrecept version=\"1\" profiles=\"ddd\" layer=\"{layer}\" />");
        Assert.Contains("layer", Assert.Single(diagnostics, d => d.Id == "APDDD0001").GetMessage());
        AssertInvalidAssemblyScope(diagnostics);
    }

    [Fact]
    public async Task Repository_layer_is_invalid_even_when_a_project_layer_is_provided()
    {
        var diagnostics = await AnalyzerTestHelper.GetDiagnosticsAsync(new ConfigurationCoverageAnalyzer(), "class ConnectionFactory {}",
            "<ArchPrecept version=\"1\" layer=\"infrastructure\" />", "<ArchPrecept version=\"1\" layer=\"application\" />");
        Assert.Contains("layer is only allowed in archprecept.project.xml", Assert.Single(diagnostics, d => d.Id == "APDDD0001").GetMessage());
        AssertInvalidAssemblyScope(diagnostics);
    }

    [Fact]
    public async Task Repository_only_configuration_reports_scope_without_a_layer_at_warning_severity()
    {
        var diagnostics = await AnalyzerTestHelper.GetDiagnosticsAsync(new ConfigurationCoverageAnalyzer(), "class ConnectionFactory {}",
            "<ArchPrecept version=\"1\" profiles=\"core\" />",
            severities: ImmutableDictionary<string, ReportDiagnostic>.Empty.Add("APDDD0002", ReportDiagnostic.Warn));
        var scope = Assert.Single(diagnostics);
        Assert.Equal(DiagnosticSeverity.Warning, scope.Severity);
        Assert.Equal("core", scope.Properties["profiles"]);
        Assert.Equal("", scope.Properties["layer"]);
        Assert.Equal("no-recognized-roles", scope.Properties["status"]);
    }

    [Fact]
    public async Task Scope_summarizes_only_local_source_roles_using_effective_configuration()
    {
        var metadata = AnalyzerTestHelper.ReferenceAssembly("public class ExternalMapper {} public interface IOperation {}", "External");
        var compilation = AnalyzerTestHelper.CreateCompilation("""
            namespace Feature;
            partial class SampleMapper { class NestedMapper {} }
            partial class SampleMapper {}
            class ReadOperation : IOperation {}
            """, references: new[] { metadata }, assemblyName: "Feature.Assembly")
            .AddSyntaxTrees(CSharpSyntaxTree.ParseText("class GeneratedMapper {}", path: "Generated.g.cs"));
        var options = AnalyzerTestHelper.Options("<ArchPrecept version=\"1\" profiles=\"ddd\" namingConventions=\"true\" />", """
            <ArchPrecept version="1" profiles="framework,core" layer="application">
              <Role name="use-case" metadataName="IOperation" assembly="External" />
            </ArchPrecept>
            """);
        var diagnostics = await compilation.WithAnalyzers(ImmutableArray.Create<DiagnosticAnalyzer>(new ConfigurationCoverageAnalyzer()), options)
            .GetAnalyzerDiagnosticsAsync();
        var scope = Assert.Single(diagnostics);
        Assert.Equal("Feature.Assembly", scope.Properties["assembly"]);
        Assert.Equal("application", scope.Properties["layer"]);
        Assert.Equal("core,framework", scope.Properties["profiles"]);
        Assert.Equal("mapper:2,use-case:1", scope.Properties["roles"]);
        Assert.Equal("configured", scope.Properties["status"]);
    }

    [Fact]
    public async Task Project_overrides_repository_then_rule_then_compiler_severity()
    {
        const string source = "class SampleMapper {}";
        const string repository = "<ArchPrecept version=\"1\" profiles=\"framework\"><Rule id=\"APDDD1007\" severity=\"error\" /></ArchPrecept>";
        const string project = "<ArchPrecept version=\"1\" profiles=\"core\"><Rule id=\"APDDD1007\" enabled=\"true\" severity=\"warning\" /></ArchPrecept>";
        var diagnostics = await AnalyzerTestHelper.GetDiagnosticsAsync(new MapperComplianceAnalyzer(), source, repository, project);
        Assert.Equal(DiagnosticSeverity.Warning, Assert.Single(diagnostics).Severity);
        diagnostics = await AnalyzerTestHelper.GetDiagnosticsAsync(new MapperComplianceAnalyzer(), source, repository, project,
            severities: ImmutableDictionary<string, ReportDiagnostic>.Empty.Add("APDDD1007", ReportDiagnostic.Error));
        Assert.Equal(DiagnosticSeverity.Error, Assert.Single(diagnostics).Severity);
        diagnostics = await AnalyzerTestHelper.GetDiagnosticsAsync(new MapperComplianceAnalyzer(), source, repository,
            "<ArchPrecept version=\"1\"><Rule id=\"APDDD1007\" enabled=\"false\" /></ArchPrecept>");
        Assert.Empty(diagnostics);
    }

    [Theory]
    [InlineData("core", 0)]
    [InlineData("framework", 1)]
    [InlineData("legacy", 1)]
    public async Task Convention_rule_requires_its_selected_profile(string profile, int expected)
    {
        var diagnostics = await AnalyzerTestHelper.GetDiagnosticsAsync(new MapperComplianceAnalyzer(), "class SampleMapper {}",
            $"<ArchPrecept version=\"1\" profiles=\"{profile}\" />");
        Assert.Equal(expected, diagnostics.Length);
    }

    [Theory]
    [InlineData("class SampleMapper {}", "SampleMapper", "framework", "Test.cs", "applicable")]
    [InlineData("class SampleMapper {}", "SampleMapper", "core", "Test.cs", "disabled")]
    [InlineData("interface SampleMapper {}", "SampleMapper", "framework", "Test.cs", "not-applicable")]
    [InlineData("class SampleMapper {}", "SampleMapper", "framework", "Test.g.cs", "not-evaluated")]
    [InlineData("class SampleMapper {}", "Missing", "framework", "Test.cs", "not-evaluated")]
    [InlineData("class Helper {}", "Helper", "framework", "Test.cs", "not-evaluated")]
    public async Task Declared_scope_distinguishes_missing_disabled_generated_and_applicable(string source, string type, string profile, string path, string state)
    {
        var diagnostics = await AnalyzerTestHelper.GetDiagnosticsAsync(new ConfigurationCoverageAnalyzer(), source,
            $"<ArchPrecept version=\"1\" profiles=\"{profile}\"><Expected type=\"{type}\" role=\"mapper\" /></ArchPrecept>", path: path);
        var diagnostic = Assert.Single(diagnostics, item => item.Properties["scopeKind"] == "type"
            && item.Properties["diagnosticId"] is "APDDD1007" or "");
        Assert.Equal(state, diagnostic.Properties["status"]);
        Assert.Equal("APDDD0002", diagnostic.Id);
    }

    [Fact]
    public async Task Constructor_parameters_and_parameterless_methods_do_not_supply_clock_parameter_targets()
    {
        var diagnostics = await AnalyzerTestHelper.GetDiagnosticsAsync(new ConfigurationCoverageAnalyzer(),
            "class Offer { public Offer(int id) {} public void Reset() {} }", """
            <ArchPrecept version="1" profiles="ddd">
              <Role name="entity" metadataName="Offer" assembly="AnalyzerTests" />
              <Expected type="Offer" role="entity" />
            </ArchPrecept>
            """);
        var scope = Assert.Single(diagnostics, d => d.Properties["scopeKind"] == "type"
            && d.Properties["diagnosticId"] == "APDDD1031");
        Assert.Equal("not-applicable", scope.Properties["status"]);
        Assert.Contains("parameters", scope.Properties["reason"]);
    }

    [Fact]
    public async Task Entity_naming_convention_alone_does_not_make_encapsulation_checks_applicable()
    {
        var diagnostics = await AnalyzerTestHelper.GetDiagnosticsAsync(new ConfigurationCoverageAnalyzer(), "class OrderEntity {}",
            """<ArchPrecept version="1" profiles="ddd" namingConventions="true"><Expected type="OrderEntity" role="entity" /></ArchPrecept>""");
        var scope = Assert.Single(diagnostics, d => d.Properties["scopeKind"] == "type"
            && d.Properties["diagnosticId"] == "APDDD1025");
        Assert.Equal("not-evaluated", scope.Properties["status"]);
    }

    [Fact]
    public async Task External_entity_contract_can_be_a_write_target_in_this_compilation()
    {
        var domain = AnalyzerTestHelper.ReferenceAssembly("public interface IEntity { int State { get; set; } }", "Domain");
        var diagnostics = await AnalyzerTestHelper.GetDiagnosticsAsync(new ConfigurationCoverageAnalyzer(),
            "class Editor { void Set(IEntity entity) => entity.State = 1; }",
            """<ArchPrecept version="1" profiles="ddd"><Role name="entity" metadataName="IEntity" assembly="Domain" /><Expected type="IEntity" role="entity" /></ArchPrecept>""",
            references: new[] { domain });
        var write = Assert.Single(diagnostics, d => d.Properties["scopeKind"] == "type"
            && d.Properties["diagnosticId"] == "APDDD1027");
        Assert.Equal("applicable", write.Properties["status"]);
    }

    [Fact]
    public async Task Helpers_without_declared_scope_are_not_coverage_gaps()
    {
        Assert.Empty(await AnalyzerTestHelper.GetDiagnosticsAsync(new ConfigurationCoverageAnalyzer(), "class Helper {} class SampleMapper {}"));
    }

    private static void AssertInvalidAssemblyScope(ImmutableArray<Diagnostic> diagnostics)
    {
        Assert.Contains(diagnostics, diagnostic => diagnostic.Id == "APDDD0001");
        var scope = Assert.Single(diagnostics, diagnostic => diagnostic.Id == "APDDD0002");
        Assert.Equal("assembly", scope.Properties["scopeKind"]);
        Assert.Equal("not-evaluated", scope.Properties["status"]);
        Assert.Contains("invalid configuration", scope.Properties["reason"]);
        Assert.Equal("", scope.Properties["layer"]);
        Assert.Equal("", scope.Properties["profiles"]);
        Assert.Equal("", scope.Properties["roles"]);
    }
}
