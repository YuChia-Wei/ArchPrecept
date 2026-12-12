using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Xunit;

namespace ArchPrecept.Analyzers.Core.Tests;

public sealed class EntityPurityAnalyzerTests
{
    private const string Config = """
        <ArchPrecept version="1" profiles="ddd">
          <Role name="entity" metadataName="IModel" assembly="AnalyzerTests" />
          <Role name="repository" metadataName="IArchive" assembly="AnalyzerTests" />
          <Role name="bus" metadataName="IPostOffice" assembly="AnalyzerTests" />
        </ArchPrecept>
        """;
    private const string Preamble = """
        using System;
        using System.Net.Http;
        using System.Threading.Tasks;
        public interface IModel {}
        public interface IArchive {}
        public interface IPostOffice {}
        """;

    [Theory]
    [InlineData("System.DateTimeOffset observation", false)]
    [InlineData("System.TimeProvider observation", true)]
    [InlineData("System.DateTimeOffset at, System.TimeProvider observation", true)]
    public async Task Clock_evidence_comes_from_checked_methods_independently_of_findings(string parameters, bool violation)
    {
        var diagnostics = await AnalyzerTestHelper.GetDiagnosticsAsync(new EntityPurityAnalyzer(), $$"""
            class Container<T>
            {
                public class Offer
                {
                    public Offer(int id) {}
                    public void Observe({{parameters}}) {}
                    public void Reset() {}
                }
            }
            """, """
            <ArchPrecept version="1" profiles="ddd" namingConventions="false">
              <Role name="aggregate" metadataName="Container`1+Offer" assembly="AnalyzerTests" />
              <Expected type="Container`1+Offer" role="aggregate" />
            </ArchPrecept>
            """);
        var evidence = Assert.Single(diagnostics, item => item.Id == "APDDD0002");
        Assert.Equal("member", evidence.Properties["scopeKind"]);
        Assert.Equal("evaluated", evidence.Properties["status"]);
        Assert.Equal("Container`1+Offer", evidence.Properties["type"]);
        Assert.Equal("APDDD1031", evidence.Properties["diagnosticId"]);
        Assert.Equal("Observe", At(evidence));
        Assert.Equal(violation ? new[] { "observation" } : Array.Empty<string>(), Locations(diagnostics, "APDDD1031"));
    }

    [Theory]
    [InlineData("""<Rule id="APDDD1031" enabled="false"/>""", "Test.cs", false)]
    [InlineData("""<Rule id="APDDD1031" severity="none"/>""", "Test.cs", false)]
    [InlineData("", "Test.g.cs", false)]
    [InlineData("", "Test.cs", true)]
    public async Task A_disabled_or_generated_clock_check_never_claims_execution(string rule, string path, bool suppress)
    {
        var diagnostics = await AnalyzerTestHelper.GetDiagnosticsAsync(new EntityPurityAnalyzer(),
            "class Offer { void Observe(System.TimeProvider clock) {} }", $$"""
            <ArchPrecept version="1" profiles="ddd">
              <Role name="entity" metadataName="Offer" assembly="AnalyzerTests" />
              <Expected type="Offer" role="entity" />
              {{rule}}
            </ArchPrecept>
            """, path: path, severities: suppress
                ? ImmutableDictionary<string, ReportDiagnostic>.Empty.Add("APDDD1031", ReportDiagnostic.Suppress) : null);
        Assert.Empty(diagnostics);
    }

    [Fact]
    public async Task A_checked_method_does_not_hide_an_unresolved_parameter_on_another_method()
    {
        var diagnostics = await AnalyzerTestHelper.GetDiagnosticsAsync(new EntityPurityAnalyzer(),
            "class Offer { void Observe(System.DateTimeOffset at) {} void Update(System.DateTimeOffset at, Missing clock) {} }", """
            <ArchPrecept version="1" profiles="ddd">
              <Role name="entity" metadataName="Offer" assembly="AnalyzerTests" />
              <Expected type="Offer" role="entity" />
            </ArchPrecept>
            """, verifyCompilation: false);
        var methods = diagnostics.Where(d => d.Id == "APDDD0002").ToDictionary(At);
        Assert.Equal("evaluated", methods["Observe"].Properties["status"]);
        Assert.Equal("not-evaluated", methods["Update"].Properties["status"]);
    }

    [Theory]
    [InlineData("DateTime.Now")]
    [InlineData("DateTime.UtcNow")]
    [InlineData("DateTime.Today")]
    [InlineData("DateTimeOffset.Now")]
    [InlineData("DateTimeOffset.UtcNow")]
    [InlineData("TimeProvider.System.GetLocalNow()")]
    [InlineData("TimeProvider.System.GetUtcNow()")]
    public async Task Reports_a_read_of_the_bound_platform_member(string expression)
    {
        var diagnostic = Assert.Single(await Analyze($"class Order : IModel {{ object Stamp => {expression}; }}"));
        Assert.Equal("APDDD1029", diagnostic.Id);
        Assert.Equal(expression, At(diagnostic));
        Assert.Equal("configured-contract", diagnostic.Properties["roleEvidence"]);
    }

    [Fact]
    public async Task Separates_overridden_time_reads_from_clock_injection_and_hidden_members()
    {
        var results = await Analyze("""
            class RealClock : TimeProvider { public override DateTimeOffset GetUtcNow() => default; }
            class HiddenClock : TimeProvider { public new DateTimeOffset GetUtcNow() => default; }
            class Order : IModel
            {
                private readonly RealClock field;
                private TimeProvider Clock { get; }
                public Order(RealClock input) { field = input; Clock = input; }
                public DateTimeOffset Mark(RealClock clock) => clock.GetUtcNow();
                public DateTimeOffset Compare(HiddenClock hidden) => hidden.GetUtcNow();
            }
            """);
        Assert.Equal(new[] { "clock.GetUtcNow()" }, Locations(results, "APDDD1029"));
        Assert.Equal(new[] { "Clock", "field", "input" }, Locations(results, "APDDD1030"));
        Assert.Equal(new[] { "clock", "hidden" }, Locations(results, "APDDD1031"));
        Assert.All(results.Where(d => d.Id == "APDDD1031"), d => Assert.Equal(DiagnosticSeverity.Info, d.Severity));
    }

    [Fact]
    public async Task Checks_primary_constructor_once_and_keeps_other_owners_out()
    {
        var results = await Analyze("""
            record Order(TimeProvider Input) : IModel
            {
                public class Receiver { public DateTime Stamp => DateTime.Now; }
            }
            class InvoiceEntity { private TimeProvider Clock => TimeProvider.System; }
            interface IOffer : IModel { Task Fetch(TimeProvider clock); }
            """);
        var diagnostic = Assert.Single(results);
        Assert.Equal("APDDD1030", diagnostic.Id);
        Assert.Equal("Input", At(diagnostic));
    }

    [Fact]
    public async Task Recognizes_builtin_entity_contract_without_naming_or_mapping()
    {
        var domain = AnalyzerTestHelper.ReferenceAssembly(
            "namespace ArchPrecept.Contracts.Domain { public interface IDomainEntity<T> { T Id { get; } } }",
            "ArchPrecept.Contracts.Domain");
        var source = """
            public record Parcel(int Id) : ArchPrecept.Contracts.Domain.IDomainEntity<int>
            {
                public System.DateTime Stamp => System.DateTime.UtcNow;
            }
            """;
        var result = Assert.Single(await AnalyzerTestHelper.GetDiagnosticsAsync(new EntityPurityAnalyzer(), source,
            """<ArchPrecept version="1" profiles="ddd" namingConventions="false"/>""", references: new[] { domain }));
        Assert.Equal("APDDD1029", result.Id);
        Assert.Equal("inherited-contract", result.Properties["roleEvidence"]);
    }

    [Fact]
    public async Task Individually_enabled_clock_rule_recognizes_a_builtin_aggregate_without_mapping()
    {
        var domain = AnalyzerTestHelper.ReferenceAssembly("""
            namespace ArchPrecept.Contracts.Domain;
            public interface IDomainEntity<out T> where T : notnull { T Id { get; } }
            public interface IAggregateRoot<out T> : IDomainEntity<T> where T : notnull { int Version { get; } }
            """, "ArchPrecept.Contracts.Domain");
        var diagnostics = await AnalyzerTestHelper.GetDiagnosticsAsync(new EntityPurityAnalyzer(), """
            public record Offer(int Id, int Version) : ArchPrecept.Contracts.Domain.IAggregateRoot<int>
            {
                public void Observe(System.TimeProvider clock) {}
            }
            public class Plain { public void Observe(System.TimeProvider other) {} }
            """, """
            <ArchPrecept version="1" profiles="core" namingConventions="false">
              <Rule id="APDDD1031" enabled="true" />
            </ArchPrecept>
            """, references: new[] { domain });
        var finding = Assert.Single(diagnostics);
        Assert.Equal("APDDD1031", finding.Id);
        Assert.Equal("clock", At(finding));
    }

    [Fact]
    public async Task Reports_declared_io_dependencies_and_async_method_shapes()
    {
        var results = await Analyze("""
            interface ILoad { Task Load(); }
            class WebGateway : HttpClient {}
            class Order : IModel, ILoad
            {
                private readonly IArchive archive;
                IPostOffice Bus { get; }
                public Order(IArchive input, IPostOffice post) { archive = input; Bus = post; }
                void Receive(WebGateway source) { var local = new HttpClient(); }
                async void Dispatch() { await Task.Yield(); }
                Task ILoad.Load() => Task.CompletedTask;
                Task<int> Size() => Task.FromResult(1);
                ValueTask Save() => default;
                ValueTask<int> Read() => default;
            }
            """);
        Assert.All(results, d => Assert.Equal("APDDD1032", d.Id));
        Assert.Equal(new[] { "Bus", "Dispatch", "Load", "Read", "Save", "Size", "archive", "input", "local", "post", "source" },
            Locations(results, "APDDD1032"));
    }

    [Theory]
    [InlineData("domain-event-dispatcher")]
    [InlineData("integration-event-publisher")]
    [InlineData("outbox-port")]
    public async Task Reports_the_mapped_event_port_on_an_entity(string role)
    {
        var diagnostics = await AnalyzerTestHelper.GetDiagnosticsAsync(new EntityPurityAnalyzer(), """
            interface IChannel {}
            interface ILocal {}
            class Order { void Send(IChannel channel, ILocal local) {} }
            """, $$"""
            <ArchPrecept version="1" profiles="ddd" namingConventions="false">
              <Role name="entity" metadataName="Order" assembly="AnalyzerTests" />
              <Role name="{{role}}" metadataName="IChannel" assembly="AnalyzerTests" />
            </ArchPrecept>
            """);
        Assert.Equal(new[] { "channel" }, Locations(diagnostics, "APDDD1032"));
    }

    [Fact]
    public async Task Distinguishes_a_foreign_reference_with_the_same_assembly_and_type_names_as_HttpClient()
    {
        var other = AnalyzerTestHelper.ReferenceAssembly("namespace System.Net.Http { public class HttpClient {} }", "System.Net.Http")
            .WithAliases(ImmutableArray.Create("foreign"));
        var source = "extern alias foreign; " + Preamble + """

            public class Order : IModel
            {
                void Observe(foreign::System.Net.Http.HttpClient other, global::System.Net.Http.HttpClient real) {}
            }
            """;
        var diagnostics = await AnalyzerTestHelper.GetDiagnosticsAsync(new EntityPurityAnalyzer(), source, Config,
            references: new[] { other });
        var diagnostic = Assert.Single(diagnostics);
        Assert.Equal("APDDD1032", diagnostic.Id);
        Assert.Equal("real", At(diagnostic));
    }

    [Fact]
    public async Task Leaves_DbContext_to_its_existing_rule_and_independently_reports_other_recognized_capabilities()
    {
        const string source = """
            public interface IModel {}
            public interface IArchive {}
            public class Store {}
            public class Rows : Store, IArchive {}
            public class ProxyDbContext : System.Net.Http.HttpClient {}
            public class Order : IModel { private Store data; private Rows archive; private ProxyDbContext proxy; }
            """;
        const string config = """
            <ArchPrecept version="1" profiles="core,ddd">
              <Role name="entity" metadataName="IModel" assembly="AnalyzerTests" />
              <Role name="repository" metadataName="IArchive" assembly="AnalyzerTests" />
              <Role name="db-context" metadataName="Store" assembly="AnalyzerTests" />
            </ArchPrecept>
            """;
        var io = await AnalyzerTestHelper.GetDiagnosticsAsync(new EntityPurityAnalyzer(), source, config);
        Assert.Equal(new[] { "archive", "proxy" }, Locations(io, "APDDD1032"));
        var db = await AnalyzerTestHelper.GetDiagnosticsAsync(new AggregateInfrastructureDependencyAnalyzer(), source, config);
        Assert.Contains(db, d => d.Id == "APDDD1003" && At(d) == "Store");
        Assert.Contains(db, d => d.Id == "APDDD1003" && At(d) == "Rows");
    }

    [Fact]
    public async Task Allows_explicit_time_values_and_ignores_unrelated_names_and_nameof()
    {
        Assert.Empty(await Analyze("""
            namespace Other
            {
                class DateTime { public static int Now => 0; }
                class TimeProvider { public int GetUtcNow() => 0; }
                class Task<T> {}
                interface IMessageBus {}
                class PriceRepository {}
                class HttpClient {}
                class Order : IModel
                {
                    TimeProvider Clock { get; }
                    Task<int> Use(PriceRepository r, IMessageBus bus, HttpClient c) => default;
                    int Mark(TimeProvider clock) => clock.GetUtcNow() + DateTime.Now;
                    System.DateTimeOffset Delay(System.DateTimeOffset supplied) => supplied.AddDays(1);
                    string Label => nameof(System.DateTime.UtcNow);
                    string DayLabel => nameof(System.DateTime.Today.Day);
                }
            }
            """));
    }

    private static Task<ImmutableArray<Diagnostic>> Analyze(string source) =>
        AnalyzerTestHelper.GetDiagnosticsAsync(new EntityPurityAnalyzer(), Preamble + Environment.NewLine + source, Config);

    private static string At(Diagnostic diagnostic) =>
        diagnostic.Location.SourceTree!.GetText().ToString(diagnostic.Location.SourceSpan);

    private static string[] Locations(IEnumerable<Diagnostic> diagnostics, string id) =>
        diagnostics.Where(d => d.Id == id).Select(At).Order(StringComparer.Ordinal).ToArray();
}
