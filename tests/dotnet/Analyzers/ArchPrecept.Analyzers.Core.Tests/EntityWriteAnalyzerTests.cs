using Microsoft.CodeAnalysis;
using Xunit;

namespace ArchPrecept.Analyzers.Core.Tests;

public sealed class EntityWriteAnalyzerTests
{
    private const string EntityConfig = """
        <ArchPrecept version="1" profiles="ddd" namingConventions="false">
          <Role name="entity" metadataName="IEntity" assembly="AnalyzerTests" />
          <Role name="aggregate" metadataName="IRoot" assembly="AnalyzerTests" />
        </ArchPrecept>
        """;

    [Fact]
    public async Task External_writes_follow_the_instance_being_modified()
    {
        var diagnostics = await AnalyzerTestHelper.GetDiagnosticsAsync(new EntityWriteAnalyzer(), """
            interface IEntity { }
            interface IRoot { }
            class Base { public int State { get; set; } }
            class Line : Base, IEntity
            {
                public int Count;
                public string Code { get; set; }
                public static int Total;
                public void Update(Line other) => other.State++;
                private class Editor { void Update(Line line) => line.Count--; }
            }
            class SpecialLine : Line { void UpdateBase(Line line) => line.State = 2; }
            class Order : IRoot
            {
                public int Version { get; set; }
                void Update(Line child) { child.State += 2; }
            }
            class Editor
            {
                void Update(Line line, Order root, Base dto)
                {
                    ++line.Count;
                    line.Code ??= "AB";
                    (root.Version, line.State) = (1, 2);
                    dto.State = line.State;
                    Line.Total++;
                }
                void Update<T>(T subject) where T : Base, IEntity => subject.State--;
            }
            """, EntityConfig);

        Assert.All(diagnostics, diagnostic => Assert.Equal("APDDD1027", diagnostic.Id));
        Assert.Equal(new[] { "child.State", "line.Code", "line.Count", "line.State", "root.Version", "subject.State" },
            diagnostics.Select(SourceSpan).Order(StringComparer.Ordinal));
        var aggregate = Assert.Single(diagnostics, diagnostic => SourceSpan(diagnostic) == "root.Version");
        Assert.Equal("Order", aggregate.Properties["type"]);
        Assert.Equal("configured-contract", aggregate.Properties["roleEvidence"]);
    }

    [Fact]
    public async Task Receiver_ownership_survives_a_reference_cast_or_concrete_entity_constraint()
    {
        var diagnostics = await AnalyzerTestHelper.GetDiagnosticsAsync(new EntityWriteAnalyzer(), """
            interface IEntity { int State { get; set; } }
            interface IRoot { }
            abstract class Document : IEntity { public int State { get; set; } }
            class Note : Document { }
            class Order : Document, IEntity
            {
                int IEntity.State { get => State; set => State = value; }
                public static explicit operator Note(Order value) => new Note();
                void Change<T, U>(T own, IEntity unknown, Note sibling) where T : U where U : Order
                {
                    ((IEntity)this).State = 1;
                    own.State++;
                    ((IEntity)own).State = 2;
                    unknown.State = 3;
                    ((IEntity)sibling).State = 4;
                    ((Note)this).State = 5;
                }
                void ChangeSibling<T>(T other) where T : Note => other.State++;
            }
            """, EntityConfig);

        Assert.All(diagnostics, diagnostic => Assert.Equal("APDDD1027", diagnostic.Id));
        Assert.Equal(new[] { "((IEntity)sibling).State", "((Note)this).State", "other.State", "unknown.State" },
            diagnostics.Select(SourceSpan).Order(StringComparer.Ordinal));
    }

    [Fact]
    public async Task Creation_reports_once_per_object_and_preserves_writes_to_existing_instances()
    {
        var diagnostics = await AnalyzerTestHelper.GetDiagnosticsAsync(new EntityWriteAnalyzer(), """
            interface IEntity { }
            interface IRoot { }
            class Order : IRoot
            {
                public int Count;
                public int Version { get; init; }
                public static Order Create() => new() { Count = 1, Version = 2 };
                class Factory { Order Create() => new Order { Count = 2 }; }
            }
            class SubOrder : Order { Order CreateBase() => new Order { Count = 2 }; }
            class Row { public Order Existing { get; } = new Order(); public int Count; }
            record RecordLine(int Id) : IEntity { public int State { get; init; } }
            class Editor
            {
                Order Create(Order existing) => new() { Count = existing.Count++, Version = 1 };
                Row SetExisting() => new() { Existing = { Count = 1 } };
                Row Copy(Order source) => new Row { Count = source.Count };
                Order Empty() => new Order { };
                RecordLine Copy(RecordLine source) => source with { State = 2 };
            }
            """, EntityConfig);

        Assert.Equal(new[] { "Count", "existing.Count" }, diagnostics.Where(diagnostic => diagnostic.Id == "APDDD1027")
            .Select(SourceSpan).Order(StringComparer.Ordinal));
        var creations = diagnostics.Where(diagnostic => diagnostic.Id == "APDDD1028").ToArray();
        Assert.Equal(2, creations.Length);
        Assert.Contains(creations, diagnostic => diagnostic.GetMessage().Contains("SubOrder", StringComparison.Ordinal));
        Assert.Contains(creations, diagnostic => diagnostic.GetMessage().Contains("Editor", StringComparison.Ordinal));
        Assert.All(creations, diagnostic => Assert.Equal("Order", diagnostic.Properties["type"]));
    }

    [Theory]
    [InlineData("persistence", false)]
    [InlineData("application", true)]
    public async Task Materialization_requires_precise_caller_evidence(string layer, bool reportsMapper)
    {
        var diagnostics = await AnalyzerTestHelper.GetDiagnosticsAsync(new EntityWriteAnalyzer(), """
            interface IEntity { }
            interface IStore { }
            class Order : IEntity { public int State { get; set; } }
            class Store : IStore
            {
                Order Load() => new() { State = 1 };
                void Overwrite(Order existing) => existing.State = 2;
            }
            static class RowMapper { static Order Read() => new() { State = 3 }; }
            class OtherMapper { Order Read() => new() { State = 4 }; }
            class OtherRepository { Order Read() => new() { State = 5 }; }
            """, """
            <ArchPrecept version="1" profiles="ddd">
              <Role name="entity" metadataName="IEntity" assembly="AnalyzerTests" />
              <Role name="repository" metadataName="IStore" assembly="AnalyzerTests" />
              <Role name="mapper" metadataName="RowMapper" assembly="AnalyzerTests" />
            </ArchPrecept>
            """, $"""<ArchPrecept version="1" layer="{layer}" />""");

        var creations = diagnostics.Where(diagnostic => diagnostic.Id == "APDDD1028").ToArray();
        Assert.Equal(reportsMapper ? 3 : 2, creations.Length);
        Assert.Contains(creations, diagnostic => diagnostic.GetMessage().Contains("OtherMapper", StringComparison.Ordinal));
        Assert.Contains(creations, diagnostic => diagnostic.GetMessage().Contains("OtherRepository", StringComparison.Ordinal));
        Assert.Equal(reportsMapper, creations.Any(diagnostic => diagnostic.GetMessage().Contains("RowMapper", StringComparison.Ordinal)));
        Assert.Equal("existing.State", SourceSpan(Assert.Single(diagnostics, diagnostic => diagnostic.Id == "APDDD1027")));
    }

    [Fact]
    public async Task Disabling_creation_rule_leaves_ordinary_external_writes_enabled()
    {
        var diagnostics = await AnalyzerTestHelper.GetDiagnosticsAsync(new EntityWriteAnalyzer(), """
            interface IEntity { }
            interface IRoot { }
            class Asset : IEntity { public int Value; }
            class Factory
            {
                Asset Create(Asset old) => new Asset { Value = ++old.Value };
            }
            """, EntityConfig, """<ArchPrecept version="1"><Rule id="APDDD1028" enabled="false" /></ArchPrecept>""");

        var diagnostic = Assert.Single(diagnostics);
        Assert.Equal("APDDD1027", diagnostic.Id);
        Assert.Equal("old.Value", SourceSpan(diagnostic));
    }

    private static string SourceSpan(Diagnostic diagnostic) =>
        diagnostic.Location.SourceTree!.GetText().ToString(diagnostic.Location.SourceSpan);
}
