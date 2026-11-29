using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using Xunit;

namespace ArchPrecept.Analyzers.Core.Tests;

public sealed class DeliveryComplianceAnalyzerTests
{
    private const string GrpcApiSource = """
        namespace Grpc.Core
        {
            [System.AttributeUsage(System.AttributeTargets.Class, Inherited = true)]
            public sealed class BindServiceMethodAttribute(System.Type bindType, string methodName) : System.Attribute { }
            public abstract class ServerCallContext { }
        }
        namespace Grpc.CoreExtra { public class Context { } }
        """;
    private static readonly Lazy<MetadataReference> GrpcApi =
        new(() => AnalyzerTestHelper.ReferenceAssembly(GrpcApiSource, "Grpc.Core.Api"));
    private const string Delivery = """<ArchPrecept version="1" profiles="delivery" />""";
    private const string GrpcBase = """

        public static class Orders
        {
            [Grpc.Core.BindServiceMethod(typeof(Orders), "BindService")]
            public abstract class OrdersBase { }
        }

        """;
    private const string ViolatingGrpcService = """
        public class DbContext { public void SaveChanges() { } }
        public interface IMessageBus { }
        public class SendHandler { }
        public class SubmitUseCase { }
        public sealed class Entry(IMessageBus bus) : Orders.OrdersBase
        {
            private void Write(DbContext store) => store.SaveChanges();
            public SubmitUseCase Construct() => new();
            public SendHandler CreateHandler() => new SendHandler();
        }
        """;

    [Fact]
    public async Task Handwritten_grpc_descendant_reports_each_boundary_with_role_evidence()
    {
        var diagnostics = await Analyze(GrpcBase + ViolatingGrpcService, references: [GrpcApi.Value]);

        Assert.Contains(diagnostics, diagnostic => diagnostic.Id == "APDDD1022" && diagnostic.GetMessage().Contains("DbContext"));
        Assert.Contains(diagnostics, diagnostic => diagnostic.Id == "APDDD1022" && diagnostic.GetMessage().Contains("SaveChanges"));
        Assert.Contains(diagnostics, diagnostic => diagnostic.Id == "APDDD1023" && diagnostic.GetMessage().Contains("SubmitUseCase"));
        Assert.Contains(diagnostics, diagnostic => diagnostic.Id == "APDDD1023" && diagnostic.GetMessage().Contains("SendHandler"));
        Assert.Contains("IMessageBus", Assert.Single(diagnostics, diagnostic => diagnostic.Id == "APDDD1024").GetMessage());
        Assert.All(diagnostics, diagnostic =>
        {
            Assert.Equal("grpc-service", diagnostic.Properties["role"]);
            Assert.Equal("inherited-contract", diagnostic.Properties["roleEvidence"]);
            Assert.Equal(DiagnosticSeverity.Error, diagnostic.Severity);
        });
    }

    [Fact]
    public async Task Real_background_service_applies_the_same_boundary()
    {
        const string source = """
            using System.Threading;
            using System.Threading.Tasks;
            using Microsoft.Extensions.Hosting;
            public class DbContext { public void SaveChanges() { } }
            public class SendHandler { }
            public interface IOrderRepository { }
            public sealed class Worker(IOrderRepository repository) : BackgroundService
            {
                private void Write(DbContext store) => store.SaveChanges();
                protected override Task ExecuteAsync(CancellationToken cancellationToken)
                {
                    _ = new SendHandler();
                    return Task.CompletedTask;
                }
            }
            """;
        var diagnostics = await Analyze(source);

        Assert.Contains(diagnostics, diagnostic => diagnostic.Id == "APDDD1022");
        Assert.Single(diagnostics, diagnostic => diagnostic.Id == "APDDD1023");
        Assert.Single(diagnostics, diagnostic => diagnostic.Id == "APDDD1024");
        Assert.All(diagnostics, diagnostic => Assert.Equal("background-service", diagnostic.Properties["role"]));
    }

    [Theory]
    [InlineData("grpc-service")]
    [InlineData("background-service")]
    public async Task Custom_delivery_marker_and_application_roles_work_with_naming_conventions_disabled(string role)
    {
        var config = $$"""
            <ArchPrecept version="1" profiles="delivery" namingConventions="false">
              <Role name="{{role}}" metadataName="IEntry" assembly="AnalyzerTests" />
              <Role name="use-case" metadataName="IRun" assembly="AnalyzerTests" />
              <Role name="handler" metadataName="IReceiver" assembly="AnalyzerTests" />
              <Role name="repository" metadataName="IStorage" assembly="AnalyzerTests" />
              <Role name="bus" metadataName="IRoute" assembly="AnalyzerTests" />
              <Role name="domain-event-dispatcher" metadataName="ILocalEvents" assembly="AnalyzerTests" />
              <Role name="domain-service" metadataName="IRates" assembly="AnalyzerTests" />
              <Role name="db-context" metadataName="Store" assembly="AnalyzerTests" />
            </ArchPrecept>
            """;
        var diagnostics = await Analyze("""
            public interface IEntry { }
            public interface IRun { }
            public interface IReceiver { }
            public interface IStorage { }
            public interface IRoute { }
            public interface ILocalEvents { }
            public interface IRates { }
            public class Start : IRun { }
            public class Store { public void SaveChanges() { } }
            public class Report(IRun run, IReceiver receive, IStorage storage, IRoute route, ILocalEvents events, IRates rates) : IEntry
            {
                public Start Build() => new();
                public void Write(Store store) => store.SaveChanges();
            }
            """, config);

        Assert.Contains(diagnostics, diagnostic => diagnostic.Id == "APDDD1022" && diagnostic.GetMessage().Contains("SaveChanges"));
        Assert.Single(diagnostics, diagnostic => diagnostic.Id == "APDDD1023");
        Assert.Equal(5, diagnostics.Count(diagnostic => diagnostic.Id == "APDDD1024"));
        Assert.DoesNotContain(diagnostics, diagnostic => diagnostic.Id == "APDDD1024" && diagnostic.GetMessage().Contains("'IRun'"));
        Assert.All(diagnostics, diagnostic =>
        {
            Assert.Equal(role, diagnostic.Properties["role"]);
            Assert.Equal("configured-contract", diagnostic.Properties["roleEvidence"]);
        });
    }

    [Fact]
    public async Task Use_case_interface_and_unrelated_save_changes_method_are_allowed()
    {
        var diagnostics = await Analyze(GrpcBase + """
            public interface ISubmitUseCase { void Execute(); }
            public class Buffer { public void SaveChanges() { } }
            public sealed class Entry(ISubmitUseCase useCase) : Orders.OrdersBase
            {
                public void Submit()
                {
                    useCase.Execute();
                    new Buffer().SaveChanges();
                }
            }
            """, references: [GrpcApi.Value]);

        Assert.Empty(diagnostics);
    }

    [Fact]
    public async Task Delivery_rules_require_profile_or_explicit_rule_selection()
    {
        var source = GrpcBase + ViolatingGrpcService;
        Assert.Empty(await Analyze(source, config: null, references: [GrpcApi.Value]));
        var selected = await Analyze(source, """
            <ArchPrecept version="1" profiles="core"><Rule id="APDDD1024" enabled="true" /></ArchPrecept>
            """, references: [GrpcApi.Value]);
        Assert.Equal("APDDD1024", Assert.Single(selected).Id);
    }

    [Fact]
    public async Task Same_named_grpc_attribute_from_other_assembly_does_not_identify_service()
    {
        var lookalike = AnalyzerTestHelper.ReferenceAssembly(GrpcApiSource, "Consumer.Grpc");
        Assert.Empty(await Analyze(GrpcBase + ViolatingGrpcService, references: [lookalike]));
    }

    [Fact]
    public async Task Same_named_background_service_in_consumer_does_not_identify_entry_point()
    {
        Assert.Empty(await Analyze("""
            namespace Microsoft.Extensions.Hosting { public abstract class BackgroundService { } }
            public class SendHandler { }
            public class Worker : Microsoft.Extensions.Hosting.BackgroundService { public SendHandler Create() => new(); }
            """));
    }

    [Theory]
    [InlineData("Entry.cs", "", "applicable")]
    [InlineData("OrdersGrpc.cs", "// <auto-generated>\n", "not-evaluated")]
    [InlineData("Entry.g.cs", "", "not-evaluated")]
    public async Task Generated_entry_is_excluded_but_expected_reports_its_scope(string path, string header, string status)
    {
        const string config = """
            <ArchPrecept version="1" profiles="delivery"><Expected type="Entry" role="grpc-service" /></ArchPrecept>
            """;
        var references = new[] { GrpcApi.Value };
        var source = header + GrpcBase + ViolatingGrpcService;
        var diagnostics = await Analyze(source, config, references, path);
        Assert.Equal(status == "applicable", diagnostics.Length > 0);
        var coverage = await AnalyzerTestHelper.GetDiagnosticsAsync(new ConfigurationCoverageAnalyzer(), source, config,
            references: references, path: path);
        foreach (var id in new[] { "APDDD1022", "APDDD1023", "APDDD1024" })
        {
            var expected = Assert.Single(coverage, diagnostic => diagnostic.Properties.GetValueOrDefault("diagnosticId") == id);
            Assert.Equal(status, expected.Properties["status"]);
            Assert.Equal("grpc-service", expected.Properties["role"]);
        }
    }

    [Fact]
    public async Task Generated_base_leaves_handwritten_service_eligible_and_partial_constructor_is_reported_once()
    {
        var compilation = AnalyzerTestHelper.CreateCompilation("""
            public interface IMessageBus { }
            public abstract class SharedEntry : Orders.OrdersBase { }
            public sealed partial class Entry(IMessageBus bus) : SharedEntry { }
            public sealed partial class Entry { }
            """, references: [GrpcApi.Value])
            .AddSyntaxTrees(CSharpSyntaxTree.ParseText("// <auto-generated>\n" + GrpcBase, path: "OrdersGrpc.cs"));
        Assert.DoesNotContain(compilation.GetDiagnostics(), diagnostic => diagnostic.Severity == DiagnosticSeverity.Error);
        var diagnostics = await compilation.WithAnalyzers([new DeliveryComplianceAnalyzer()], AnalyzerTestHelper.Options(Delivery))
            .GetAnalyzerDiagnosticsAsync();

        var diagnostic = Assert.Single(diagnostics);
        Assert.Equal("APDDD1024", diagnostic.Id);
        Assert.Equal("Test.cs", diagnostic.Location.SourceTree?.FilePath);
    }

    [Theory]
    [InlineData("Grpc.Core.Api", "Grpc.Core.ServerCallContext", true)]
    [InlineData("Consumer.Grpc", "Grpc.Core.ServerCallContext", false)]
    [InlineData("Grpc.Core.Api", "Grpc.CoreExtra.Context", false)]
    public async Task Use_case_contract_and_dependency_reject_only_recognized_grpc_transport(string assembly, string type, bool transport)
    {
        var reference = assembly == "Grpc.Core.Api" ? GrpcApi.Value : AnalyzerTestHelper.ReferenceAssembly(GrpcApiSource, assembly);
        var diagnostics = await AnalyzerTestHelper.GetDiagnosticsAsync(new UseCaseServiceProviderInjectionAnalyzer(), $$"""
            using System.Threading;
            using System.Threading.Tasks;
            public sealed record SubmitInput({{type}} Context);
            public interface ISubmitUseCase { Task<{{type}}> ExecuteAsync(SubmitInput input, CancellationToken ct); }
            public sealed class SubmitUseCase({{type}} context) : ISubmitUseCase
            {
                public Task<{{type}}> ExecuteAsync(SubmitInput input, CancellationToken ct) => Task.FromResult(context);
            }
            """, references: [reference]);

        Assert.Equal(transport, diagnostics.Any(diagnostic => diagnostic.Id == "APDDD1015" && diagnostic.GetMessage().Contains("transport input")));
        Assert.Equal(transport, diagnostics.Any(diagnostic => diagnostic.Id == "APDDD1015" && diagnostic.GetMessage().Contains("framework output")));
        Assert.Equal(transport, diagnostics.Any(diagnostic => diagnostic.Id == "APDDD1016" && diagnostic.GetMessage().Contains("ServerCallContext")));
        if (!transport) Assert.Empty(diagnostics);
    }

    private static Task<System.Collections.Immutable.ImmutableArray<Diagnostic>> Analyze(string source, string? config = Delivery,
        IEnumerable<MetadataReference>? references = null, string path = "Test.cs") =>
        AnalyzerTestHelper.GetDiagnosticsAsync(new DeliveryComplianceAnalyzer(), source, config, references: references, path: path);
}
