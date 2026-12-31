using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using Xunit;

namespace ArchPrecept.Analyzers.Core.Tests;

public sealed class EntityEncapsulationAnalyzerTests
{
    private const string Configuration = """
        <ArchPrecept version="1" profiles="ddd" namingConventions="false">
          <Role name="entity" metadataName="IEntity" assembly="AnalyzerTests" />
          <Role name="aggregate" metadataName="IAggregate" assembly="AnalyzerTests" />
        </ArchPrecept>
        """;

    private const string Prefix = """
        using System.Collections.Generic;
        using System.Collections.Immutable;
        using System.Collections.ObjectModel;
        public interface IEntity { }
        public interface IAggregate { }
        """;

    [Fact]
    public async Task Reports_ordinary_setters_accessible_to_callers_in_the_assembly()
    {
        var diagnostics = await Analyze("""
            public class Order : IEntity
            {
                public int Public { get; set; }
                internal int Internal { get; set; }
                public int InternalAccessor { get; internal set; }
                public int ProtectedInternal { get; protected internal set; }
                public int this[int index] { get => index; set { } }
                public int Initialized { get; init; }
                public int Private { get; private set; }
                public int Protected { get; protected set; }
                public int PrivateProtected { get; private protected set; }
                public static int Static { get; set; }
            }
            """);

        Assert.Equal(new[] { "Internal", "InternalAccessor", "ProtectedInternal", "Public", "this" },
            ReportedMembers(diagnostics, "APDDD1025"));
        Assert.All(diagnostics, diagnostic => Assert.Equal("configured-contract", diagnostic.Properties["roleEvidence"]));
    }

    [Fact]
    public async Task Reports_public_mutable_collection_fields_and_getters_even_when_the_reference_is_read_only()
    {
        var diagnostics = await Analyze("""
            public class CustomList : List<int> { }
            public interface ICustomList : IList<int> { }
            public record Order<T>(List<int> Positional) : IAggregate where T : ICollection<int>
            {
                public readonly int[] Array = [];
                public List<int> List { get; } = new();
                public IDictionary<int, int> Dictionary { get; init; } = new Dictionary<int, int>();
                public CustomList DerivedCollection { get; } = new();
                public ICustomList DerivedContract { get; } = null!;
                public T Constrained { get; } = default!;
                public System.Collections.Concurrent.ConcurrentQueue<int> Queue { get; } = new();
                public System.Collections.IList NonGeneric { get; } = new System.Collections.ArrayList();
            }
            """);

        Assert.Equal(new[] { "Array", "Constrained", "DerivedCollection", "DerivedContract", "Dictionary", "List", "NonGeneric", "Positional", "Queue" },
            ReportedMembers(diagnostics, "APDDD1026"));
        Assert.DoesNotContain(diagnostics, diagnostic => diagnostic.Id == "APDDD1025");
    }

    [Fact]
    public async Task Allows_private_backing_state_read_only_views_and_same_named_non_collections()
    {
        var diagnostics = await Analyze("""
            public class Order : IEntity
            {
                private readonly List<int> items = new();
                public IReadOnlyList<int> Items => items.AsReadOnly();
                public ReadOnlyCollection<int> View => items.AsReadOnly();
                public ImmutableList<int> Snapshot => ImmutableList<int>.Empty;
                public List<int> PrivateGetter { private get; init; } = new();
                internal List<int> InternalList { get; } = new();
                public static List<int> StaticList { get; } = new();
                public Other.List<int> SameName { get; } = new();
                public System.Collections.Generic.HashSet<int> SameNamespaceAndName { get; } = new();
            }
            namespace Other { public class List<T> { } }
            namespace System.Collections.Generic { public class HashSet<T> { } }
            """);

        Assert.Empty(diagnostics);
    }

    [Fact]
    public async Task Checks_inherited_surface_once_and_resolves_constructed_generic_members()
    {
        var diagnostics = await Analyze("""
            public class Base<T>
            {
                public int State { get; set; }
                public T Items { get; } = default!;
            }
            public class Order<T> : Base<T>, IEntity { }
            public class BatchOrder : Order<List<int>> { }
            public class FinalOrder : BatchOrder { }
            """);

        Assert.Equal(new[] { "State" }, ReportedMembers(diagnostics, "APDDD1025"));
        Assert.Equal(new[] { "BatchOrder" }, ReportedMembers(diagnostics, "APDDD1026"));
        Assert.Contains("Base.Items", Assert.Single(diagnostics.Where(diagnostic => diagnostic.Id == "APDDD1026")).GetMessage());
    }

    [Fact]
    public async Task Specialization_checks_only_handwritten_members_of_a_partial_base()
    {
        var compilation = AnalyzerTestHelper.CreateCompilation(Prefix + """

            public partial class Segment<T> : IEntity
            {
                public const string Example = "<auto-generated";
                public T Handwritten { get; } = default!;
            }
            public class Batch : Segment<List<int>> {}
            """).AddSyntaxTrees(CSharpSyntaxTree.ParseText(
                "[System.CodeDom.Compiler.GeneratedCode(\"Example\", \"1\")] public partial class Segment<T> { public T Generated { get; } = default!; }", path: "Segment.g.cs"));
        Assert.DoesNotContain(compilation.GetDiagnostics(), d => d.Severity == DiagnosticSeverity.Error);
        var diagnostics = await compilation.WithAnalyzers(
            ImmutableArray.Create<DiagnosticAnalyzer>(new EntityEncapsulationAnalyzer()),
            AnalyzerTestHelper.Options(Configuration)).GetAnalyzerDiagnosticsAsync();

        var diagnostic = Assert.Single(diagnostics);
        Assert.Equal("APDDD1026", diagnostic.Id);
        Assert.Contains("Segment.Handwritten", diagnostic.GetMessage());
    }

    [Fact]
    public async Task Reports_metadata_inherited_members_at_the_source_entity()
    {
        var reference = AnalyzerTestHelper.ReferenceAssembly("""
            public class ForeignBase
            {
                public int State { get; set; }
                public int ProtectedOnlyForConsumer { get; protected internal set; }
                public System.Collections.Generic.List<int> Items { get; } = new();
            }
            """, "Foreign");
        var diagnostics = await Analyze("public class Order : ForeignBase, IEntity { }", references: [reference]);

        Assert.Equal(new[] { "Order" }, ReportedMembers(diagnostics, "APDDD1025"));
        Assert.Equal(new[] { "Order" }, ReportedMembers(diagnostics, "APDDD1026"));
    }

    [Fact]
    public async Task Uses_built_in_aggregate_identity_and_excludes_naming_only_candidates()
    {
        var reference = AnalyzerTestHelper.ReferenceAssembly("""
            namespace ArchPrecept.Contracts.Domain { public interface IAggregateRoot<TId> { } }
            """, "ArchPrecept.Contracts.Domain");
        var diagnostics = await Analyze("""
            public class Order : ArchPrecept.Contracts.Domain.IAggregateRoot<int> { public int State { get; set; } }
            public class BillingAggregate { public int Ignored { get; set; } }
            public class StockEntity { public int Ignored { get; set; } }
            """, "<ArchPrecept version=\"1\" profiles=\"ddd\" />", references: [reference]);

        var diagnostic = Assert.Single(diagnostics);
        Assert.Equal("APDDD1025", diagnostic.Id);
        Assert.Equal("high", diagnostic.Properties["confidence"]);
        Assert.Equal("Order", diagnostic.Properties["type"]);
    }

    [Fact]
    public async Task Respects_opt_in_and_generated_code_exclusion()
    {
        const string source = "public class Order : IEntity { public List<int> Items { get; set; } = new(); }";
        var legacy = Configuration.Replace("profiles=\"ddd\"", "profiles=\"legacy\"");
        Assert.Empty(await Analyze(source, legacy));
        Assert.Empty(await Analyze(source, path: "Order.g.cs"));
    }

    private static string[] ReportedMembers(ImmutableArray<Diagnostic> diagnostics, string id) => diagnostics
        .Where(diagnostic => diagnostic.Id == id)
        .Select(diagnostic => diagnostic.Location.SourceTree!.GetText().ToString(diagnostic.Location.SourceSpan))
        .Order(StringComparer.Ordinal).ToArray();

    private static Task<ImmutableArray<Diagnostic>> Analyze(string source, string configuration = Configuration,
        string path = "Test.cs", IEnumerable<MetadataReference>? references = null) =>
        AnalyzerTestHelper.GetDiagnosticsAsync(new EntityEncapsulationAnalyzer(), Prefix + Environment.NewLine + source,
            configuration, path: path, references: references);
}
