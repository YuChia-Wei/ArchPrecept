using Microsoft.CodeAnalysis;
using Xunit;

namespace ArchPrecept.Analyzers.Core.Tests;

public sealed class OfficialContractDefaultsTests
{
    private const string Contracts = """
        namespace ArchPrecept.Contracts.Domain;
        public interface IDomainEntity<out T> { T Id { get; } }
        public interface IAggregateRoot<out T> : IDomainEntity<T> { int Version { get; } }
        public interface IValueObject { }
        """;
    private static readonly MetadataReference Domain =
        AnalyzerTestHelper.ReferenceAssembly(Contracts, "ArchPrecept.Contracts.Domain");

    [Fact]
    public async Task No_configuration_checks_the_aggregate_and_writes_to_it_without_enabling_plain_types()
    {
        const string source = """
            using ArchPrecept.Contracts.Domain;
            using System;
            using System.Collections.Generic;
            public interface IOrder : IAggregateRoot<int> { }
            public class Order : IOrder
            {
                public int Id => 1;
                public int Version => 0;
                public int State { get; set; }
                public List<int> Items { get; } = new();
                public DateTime Stamp => DateTime.UtcNow;
                public Order(TimeProvider clock) { }
                public void Observe(TimeProvider clock) { }
                public System.Threading.Tasks.Task Save() => System.Threading.Tasks.Task.CompletedTask;
            }
            public class Plain
            {
                public int State { get; set; }
                public DateTime Stamp => DateTime.UtcNow;
                public void Change(Order order, TimeProvider clock)
                {
                    order.State++;
                    var other = new Order(clock) { State = 1 };
                    var plain = new Plain { State = 2 };
                    plain.State++;
                }
            }
            """;
        var surface = await AnalyzerTestHelper.GetDiagnosticsAsync(new EntityEncapsulationAnalyzer(), source, references: [Domain]);
        var writes = await AnalyzerTestHelper.GetDiagnosticsAsync(new EntityWriteAnalyzer(), source, references: [Domain]);
        var purity = await AnalyzerTestHelper.GetDiagnosticsAsync(new EntityPurityAnalyzer(), source, references: [Domain]);
        Assert.Equal(new[] { "APDDD1025", "APDDD1026" }, surface.Select(d => d.Id).Order());
        Assert.Equal(new[] { "APDDD1027", "APDDD1028" }, writes.Select(d => d.Id).Order());
        Assert.Equal(new[] { "APDDD1029", "APDDD1030", "APDDD1031", "APDDD1032" }, purity.Select(d => d.Id).Order());
        Assert.All(surface.Concat(writes).Concat(purity), d => Assert.Equal("Order", d.Properties["type"]));
    }

    [Fact]
    public async Task A_mapped_base_does_not_hide_inherited_state_or_enable_its_unrelated_descendants()
    {
        const string source = """
            using ArchPrecept.Contracts.Domain;
            public class Local { public int State { get; set; } }
            public class Plain : Local { }
            public class Parcel : Local, IDomainEntity<int> { public int Id => 1; }
            public class LocalValue { public int Amount { get; set; } }
            public class Item : IDomainEntity<int> { public int Id => 2; }
            public class Price : LocalValue, IValueObject { public Item Product { get; } }
            """;
        const string config = """
            <ArchPrecept version="1" profiles="delivery" namingConventions="false">
              <Role name="entity" metadataName="Local" assembly="AnalyzerTests" />
              <Role name="value-object" metadataName="LocalValue" assembly="AnalyzerTests" />
            </ArchPrecept>
            """;
        var surface = await AnalyzerTestHelper.GetDiagnosticsAsync(new EntityEncapsulationAnalyzer(), source, config, references: [Domain]);
        var setter = Assert.Single(surface);
        Assert.Equal("APDDD1025", setter.Id);
        Assert.Equal("Parcel", setter.Properties["type"]);
        var value = await AnalyzerTestHelper.GetDiagnosticsAsync(new ValueObjectAnalyzer(), source, config, references: [Domain]);
        Assert.Equal(new[] { "APDDD1018", "APDDD1019" }, value.Select(d => d.Id).Order());
        Assert.All(value, d => Assert.Equal("Price", d.Properties["type"]));
    }

    [Fact]
    public async Task Selecting_an_unrelated_profile_keeps_only_the_official_targets_of_legacy_rules()
    {
        const string config = """<ArchPrecept version="1" profiles="delivery" />""";
        var application = AnalyzerTestHelper.ReferenceAssembly(
            "namespace ArchPrecept.Contracts.Application { public interface IQueryRepository { } }",
            "ArchPrecept.Contracts.Application");
        var repositories = await AnalyzerTestHelper.GetDiagnosticsAsync(new RepositoryQueryMethodAnalyzer(), """
            public interface IStock : ArchPrecept.Contracts.Application.IQueryRepository { void Delete(); }
            public interface IQueryRepository { void Delete(); }
            """, config, references: [application]);
        Assert.Equal("IStock", Assert.Single(repositories).Properties["type"]);
        var dependencies = await AnalyzerTestHelper.GetDiagnosticsAsync(new AggregateInfrastructureDependencyAnalyzer(), """
            public class DataDbContext { }
            public record Parcel(int Id) : ArchPrecept.Contracts.Domain.IDomainEntity<int>
            {
                public void Load(DataDbContext db) { }
            }
            public class OrderAggregate { public void Load(DataDbContext db) { } }
            """, config, references: [Domain]);
        Assert.Equal("Parcel", Assert.Single(dependencies).Properties["type"]);
    }

    [Theory]
    [InlineData("", true)]
    [InlineData("""<Rule id="APDDD1031" enabled="false" />""", false)]
    [InlineData("""<Rule id="APDDD1031" severity="none" />""", false)]
    public async Task Scope_and_method_evidence_follow_the_same_contract_and_overrides(string rule, bool enabled)
    {
        const string source = """
            using ArchPrecept.Contracts.Domain;
            public interface ILocal { }
            public record Parcel(int Id) : IDomainEntity<int>, ILocal
            {
                public void Observe(System.TimeProvider clock) { }
            }
            public class Local : ILocal { public void Observe(System.TimeProvider other) { } }
            """;
        var config = $$"""
            <ArchPrecept version="1" profiles="core" namingConventions="false">
              <Role name="entity" metadataName="ILocal" assembly="AnalyzerTests" />
              <Expected type="Parcel" role="entity" />
              <Expected type="Local" role="entity" />
              {{rule}}
            </ArchPrecept>
            """;
        var scope = await AnalyzerTestHelper.GetDiagnosticsAsync(new ConfigurationCoverageAnalyzer(), source, config, references: [Domain]);
        string? State(string type) => Assert.Single(scope, d => d.Properties.GetValueOrDefault("type") == type
            && d.Properties.GetValueOrDefault("diagnosticId") == "APDDD1031").Properties["status"];
        Assert.Equal(enabled ? "applicable" : "disabled", State("Parcel"));
        Assert.Equal("disabled", State("Local"));
        var checks = await AnalyzerTestHelper.GetDiagnosticsAsync(new EntityPurityAnalyzer(), source, config, references: [Domain]);
        if (!enabled)
        {
            Assert.Empty(checks);
            return;
        }
        Assert.Equal(new[] { "APDDD0002", "APDDD1031" }, checks.Select(d => d.Id).Order());
        Assert.All(checks, d => Assert.Equal("Parcel", d.Properties["type"]));
        Assert.Equal("evaluated", checks.Single(d => d.Id == "APDDD0002").Properties["status"]);
    }

    [Fact]
    public async Task A_mapped_lookalike_in_another_assembly_requires_opt_in()
    {
        var other = AnalyzerTestHelper.ReferenceAssembly(Contracts, "Other");
        const string source = """
            public record Parcel(int Id) : ArchPrecept.Contracts.Domain.IDomainEntity<int>
            {
                public System.DateTime Stamp => System.DateTime.UtcNow;
            }
            """;
        const string config = """
            <ArchPrecept version="1" profiles="legacy">
              <Role name="entity" metadataName="ArchPrecept.Contracts.Domain.IDomainEntity`1" assembly="Other" />
            </ArchPrecept>
            """;
        Assert.Empty(await AnalyzerTestHelper.GetDiagnosticsAsync(new EntityPurityAnalyzer(), source, config, references: [other]));
        var optedIn = await AnalyzerTestHelper.GetDiagnosticsAsync(new EntityPurityAnalyzer(), source,
            config.Replace("legacy", "ddd"), references: [other]);
        Assert.Equal("APDDD1029", Assert.Single(optedIn).Id);
    }
}
