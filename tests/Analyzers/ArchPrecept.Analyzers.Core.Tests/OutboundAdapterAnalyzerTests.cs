using Microsoft.CodeAnalysis;
using Xunit;

namespace ArchPrecept.Analyzers.Core.Tests;

public sealed class OutboundAdapterAnalyzerTests
{
    private const string CustomMappings = """
          <Role name="outbox-port" metadataName="IAdapterPort" assembly="AnalyzerTests" />
          <Role name="db-context" metadataName="StoreSession" assembly="AnalyzerTests" />
          <Role name="db-set" metadataName="StoreRows`1" assembly="AnalyzerTests" />
        """;

    [Fact]
    public async Task Custom_adapter_reports_each_public_exposure_with_exact_port_evidence()
    {
        const string source = """
            public class StoreSession { }
            public sealed class SpecificSession : StoreSession { }
            public class StoreRows<T> { }
            public interface IAdapterPort
            {
                StoreSession Required();
                StoreSession Explicit();
            }
            public class OpenRepository(StoreSession session) : IAdapterPort
            {
                public SpecificSession Current { get; } = new();
                public readonly StoreRows<int> Rows = new();
                public StoreSession GetStorage() => session;
                public void SetStorage(StoreSession storage) { }
                public StoreSession Required() => session;
                StoreSession IAdapterPort.Explicit() => session;
                public void Required(StoreSession other) { }
                protected StoreSession Hidden => session;
            }
            """;
        var diagnostics = await AnalyzerTestHelper.GetDiagnosticsAsync(new OutboundAdapterAnalyzer(), source,
            Config("adapters", CustomMappings));

        var members = diagnostics.Select(diagnostic => diagnostic.Location.SourceTree!.GetText().ToString(diagnostic.Location.SourceSpan));
        Assert.Equal(new[] { "Current", "GetStorage", "Required", "Rows", "SetStorage" }, members.Order());
        Assert.All(diagnostics, diagnostic =>
        {
            Assert.Equal("APDDD1020", diagnostic.Id);
            Assert.Equal(DiagnosticSeverity.Warning, diagnostic.Severity);
            Assert.Equal("outbox-port", diagnostic.Properties["role"]);
            Assert.Equal("configured-contract", diagnostic.Properties["roleEvidence"]);
            Assert.Equal("IAdapterPort", diagnostic.Properties["contract"]);
        });
    }

    [Fact]
    public async Task Sealed_and_internal_adapters_can_inject_storage_and_keep_it_private()
    {
        const string source = """
            public class StoreSession { }
            public class StoreRows<T> { }
            public interface IAdapterPort { }
            public sealed class ClosedAdapter(StoreSession session) : IAdapterPort
            {
                private StoreSession State { get; } = session;
                public int Count { get; }
                public System.Threading.Tasks.Task<StoreSession> Wrapped() => System.Threading.Tasks.Task.FromResult(State);
            }
            internal class InternalAdapter : IAdapterPort
            {
                public InternalAdapter(StoreSession storage) { }
            }
            internal class InternalHost
            {
                public class NestedAdapter : IAdapterPort { }
            }
            public abstract class AbstractAdapter : IAdapterPort
            {
                public StoreSession Helper() => new();
            }
            public readonly struct ValueAdapter : IAdapterPort
            {
                public StoreSession Helper() => new();
            }
            public static class Registration
            {
                public static void AddAdapters(this StoreSession storage) { }
            }
            public class OnlyNamedRepository
            {
                public StoreSession LooksLikeALeak => new();
            }
            public sealed class SameNamedAdapter : IAdapterPort
            {
                public Unrelated.DbContext SameName => new();
            }
            namespace Unrelated { public class DbContext { } }
            """;
        var diagnostics = await AnalyzerTestHelper.GetDiagnosticsAsync(new OutboundAdapterAnalyzer(), source,
            Config("adapters,framework", CustomMappings));
        Assert.Empty(diagnostics);
    }

    [Theory]
    [InlineData("legacy", "")]
    [InlineData("core", "")]
    [InlineData("adapters", "APDDD1020")]
    [InlineData("framework", "APDDD1021")]
    public async Task Each_rule_requires_its_selected_profile(string profile, string id)
    {
        const string source = """
            public class StoreSession { }
            public class StoreRows<T> { }
            public interface IAdapterPort { }
            public class OpenAdapter : IAdapterPort { public StoreSession Current => new(); }
            """;
        var diagnostics = await AnalyzerTestHelper.GetDiagnosticsAsync(new OutboundAdapterAnalyzer(), source, Config(profile, CustomMappings));
        if (id.Length == 0)
            Assert.Empty(diagnostics);
        else
        {
            var diagnostic = Assert.Single(diagnostics);
            Assert.Equal(id, diagnostic.Id);
            Assert.Equal(DiagnosticSeverity.Warning, diagnostic.Severity);
        }
    }

    [Theory]
    [InlineData("repository")]
    [InlineData("domain-event-dispatcher")]
    [InlineData("integration-event-publisher")]
    [InlineData("outbox-port")]
    public async Task Expected_distinguishes_concrete_adapters_from_ports_and_abstract_classes(string role)
    {
        const string source = """
            public interface IPort { }
            public abstract class AdapterBase : IPort { }
            public sealed class Adapter : AdapterBase { }
            """;
        var configuration = Config("adapters,framework", $"""
            <Role name="{role}" metadataName="IPort" assembly="AnalyzerTests" />
            <Expected type="IPort" role="{role}" />
            <Expected type="AdapterBase" role="{role}" />
            <Expected type="Adapter" role="{role}" />
            """);
        var diagnostics = await AnalyzerTestHelper.GetDiagnosticsAsync(new ConfigurationCoverageAnalyzer(), source, projectConfig: configuration);
        Assert.DoesNotContain(diagnostics, diagnostic => diagnostic.Id == "APDDD0001");
        var coverage = diagnostics.Where(diagnostic => diagnostic.Properties.TryGetValue("diagnosticId", out var id)
            && id is "APDDD1020" or "APDDD1021").ToLookup(diagnostic => diagnostic.Properties["type"]);
        foreach (var type in new[] { "Adapter", "AdapterBase", "IPort" })
        {
            Assert.Equal(new[] { "APDDD1020", "APDDD1021" }, coverage[type].Select(diagnostic => diagnostic.Properties["diagnosticId"]).Order());
            Assert.All(coverage[type], diagnostic =>
                Assert.Equal(type == "Adapter" ? "applicable" : "not-applicable", diagnostic.Properties["status"]));
        }
    }

    [Fact]
    public async Task Built_in_contracts_and_persistence_symbols_are_resolved_by_assembly_and_metadata_name()
    {
        const string source = """
            using ArchPrecept.Contracts.Application;
            using ArchPrecept.Contracts.Application.Messaging;
            using Microsoft.EntityFrameworkCore;
            public class AggregateAdapter(DbContext context) : IAggregateRepository<object, int>
            {
                public DbContext Context => context;
            }
            public class ReadAdapter : IQueryRepository { public DbSet<int> Rows = new(); }
            public class EventAdapter : IDomainEventDispatcher { public DbContext Context => new(); }
            public class IntegrationAdapter : IIntegrationEventPublisher { public DbContext Context => new(); }
            """;
        var references = new[]
        {
            AnalyzerTestHelper.ReferenceAssembly("""
                namespace ArchPrecept.Contracts.Application;
                public interface IAggregateRepository<TAggregate, TId> { }
                public interface IQueryRepository { }
                public interface IDomainEventDispatcher { }
                """, "ArchPrecept.Contracts.Application"),
            AnalyzerTestHelper.ReferenceAssembly("""
                namespace ArchPrecept.Contracts.Application.Messaging;
                public interface IIntegrationEventPublisher { }
                """, "ArchPrecept.Contracts.Application.Messaging"),
            AnalyzerTestHelper.ReferenceAssembly("""
                namespace Microsoft.EntityFrameworkCore;
                public class DbContext { }
                public class DbSet<T> { }
                """, "Microsoft.EntityFrameworkCore")
        };
        const string configuration = """
            <ArchPrecept version="1" profiles="adapters,framework" namingConventions="false">
              <Expected type="AggregateAdapter" role="aggregate-repository" />
              <Expected type="ReadAdapter" role="repository" />
              <Expected type="EventAdapter" role="domain-event-dispatcher" />
              <Expected type="IntegrationAdapter" role="integration-event-publisher" />
            </ArchPrecept>
            """;
        var diagnostics = await AnalyzerTestHelper.GetDiagnosticsAsync(new OutboundAdapterAnalyzer(), source,
            projectConfig: configuration, references: references);
        var coverage = await AnalyzerTestHelper.GetDiagnosticsAsync(new ConfigurationCoverageAnalyzer(), source,
            projectConfig: configuration, references: references);
        var byType = diagnostics.ToLookup(diagnostic => diagnostic.Properties["type"]);
        var coverageByType = coverage.Where(diagnostic => diagnostic.Properties.TryGetValue("diagnosticId", out var id)
            && id is "APDDD1020" or "APDDD1021").ToLookup(diagnostic => diagnostic.Properties["type"]);
        foreach (var type in new[] { "AggregateAdapter", "ReadAdapter", "EventAdapter", "IntegrationAdapter" })
        {
            Assert.Equal(new[] { "APDDD1020", "APDDD1021" }, byType[type].Select(diagnostic => diagnostic.Id).Order());
            Assert.All(byType[type], diagnostic => Assert.Equal("inherited-contract", diagnostic.Properties["roleEvidence"]));
            Assert.Equal(new[] { "APDDD1020", "APDDD1021" }, coverageByType[type].Select(diagnostic => diagnostic.Properties["diagnosticId"]).Order());
            Assert.All(coverageByType[type], diagnostic => Assert.Equal("applicable", diagnostic.Properties["status"]));
        }
    }

    private static string Config(string profiles, string entries) => $"""
        <ArchPrecept version="1" profiles="{profiles}">
        {entries}
        </ArchPrecept>
        """;
}
