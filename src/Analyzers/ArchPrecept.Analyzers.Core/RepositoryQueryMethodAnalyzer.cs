using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace ArchPrecept.Analyzers.Core;

/// <summary>檢查聚合根儲存庫是否只提供載入及儲存操作，並找出查詢儲存庫公開的寫入方法或領域實體。</summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class RepositoryQueryMethodAnalyzer : DiagnosticAnalyzer
{
    /// <summary>建立分析器，供編譯器檢查儲存庫介面及其實作。</summary>
    public RepositoryQueryMethodAnalyzer() { }

    /// <summary>取得儲存庫契約違規的診斷描述（APDDD1001）。</summary>
    /// <value>APDDD1001 預設為錯誤。相同編號的診斷會依存取契約和成員簽章提供不同的違規原因。</value>
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => ImmutableArray.Create(RuleDescriptors.RepositoryQueryMethod);

    /// <summary>註冊具名型別檢查，從宣告及繼承的成員判斷呼叫端能使用哪些方法。</summary>
    /// <param name="context">Roslyn 提供的分析註冊環境，用來指定要檢查的宣告或操作。</param>
    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterSymbolAction(AnalyzeNamedType, SymbolKind.NamedType);
    }

    /// <summary>逐一核對儲存庫角色、泛型引數與介面成員。若同一類別分別實作讀寫介面，會依各自的契約檢查，再處理額外的公開方法。</summary>
    private static void AnalyzeNamedType(SymbolAnalysisContext context)
    {
        var type = (INamedTypeSymbol)context.Symbol;
        if (type.TypeKind is not (TypeKind.Interface or TypeKind.Class or TypeKind.Struct)) return;
        var classifier = RoleClassifier.For(context.Compilation, context.Options);
        if (classifier.Configuration.Errors.Count != 0) return;
        if (type.TypeKind == TypeKind.Interface && classifier.IsDirectContract(type, "generic-repository"))
        {
            Report(context, type, type, $"public generic writable repository '{type.Name}' is prohibited");
            return;
        }
        var contracts = RepositoryPortView.AggregateContracts(type, classifier);
        var query = classifier.Is(type, "query-repository");
        if (contracts.IsEmpty && !query) return;
        if (classifier.IsDirectContract(type, "compatibility-repository")
            && !type.AllInterfaces.Any(candidate => classifier.IsDirectContract(candidate, "aggregate-repository")))
            Report(context, type, type, "compatibility repository contract must inherit an aggregate repository contract");
        foreach (var aggregate in contracts.Select(contract => contract.TypeArguments[0]).Distinct<ITypeSymbol>(SymbolEqualityComparer.Default))
            if (!classifier.Is(aggregate, "aggregate"))
                Report(context, type, type, $"aggregate repository type '{aggregate.ToDisplayString()}' is not an Aggregate Root");
        foreach (var contract in contracts)
            if (!RepositoryPortView.HasCompatibleIdentity(contract.TypeArguments[0], contract.TypeArguments[1], classifier))
                Report(context, type, type, $"repository ID '{contract.TypeArguments[1].ToDisplayString()}' does not match its Aggregate identity contract");

        if (type.TypeKind == TypeKind.Interface)
        {
            foreach (var method in RepositoryPortView.GetEffectiveMethods(type))
            {
                if (!contracts.IsEmpty) CheckAggregate(context, type, method, contracts);
                if (query) CheckQuery(context, type, method, classifier);
            }
            return;
        }

        // Each interface view owns its restrictions. A shared adapter may implement separate write/read ports.
        var mapped = new HashSet<ISymbol>(SymbolEqualityComparer.Default);
        var checkedAggregate = new HashSet<ISymbol>(SymbolEqualityComparer.Default);
        var checkedQuery = new HashSet<ISymbol>(SymbolEqualityComparer.Default);
        foreach (var port in type.AllInterfaces)
        {
            var portContracts = RepositoryPortView.AggregateContracts(port, classifier);
            var queryPort = classifier.Is(port, "query-repository");
            if (portContracts.IsEmpty && !queryPort) continue;
            foreach (var method in RepositoryPortView.GetEffectiveMethods(port))
            {
                var implementation = type.FindImplementationForInterfaceMember(method);
                if (implementation is null) continue; // Compiler owns an unimplemented interface member.
                mapped.Add(implementation);
                // The port itself is analyzed when source-owned; external contracts need evidence at this adapter.
                if (!method.Locations.Any(location => location.IsInSource))
                {
                    if (!portContracts.IsEmpty && checkedAggregate.Add(method)) CheckAggregate(context, type, method, portContracts);
                    if (queryPort && checkedQuery.Add(method)) CheckQuery(context, type, method, classifier);
                }
            }
        }
        foreach (var method in RepositoryPortView.GetEffectiveMethods(type))
        {
            if (mapped.Contains(method)) continue;
            if (!contracts.IsEmpty) CheckAggregate(context, type, method, contracts);
            else if (query) CheckQuery(context, type, method, classifier);
        }
    }

    /// <summary>依宣告方法的儲存庫契約配對聚合根與識別碼，檢查方法名稱、參數及非同步回傳型別。</summary>
    private static void CheckAggregate(SymbolAnalysisContext context, INamedTypeSymbol type, IMethodSymbol method,
        ImmutableArray<INamedTypeSymbol> contracts)
    {
        // A member inherited from an Aggregate port is bound to that port, including its type substitution.
        var ownerContracts = RepositoryPortView.AggregateContracts(method.ContainingType, RoleClassifier.For(context.Compilation, context.Options));
        var candidates = ownerContracts.IsEmpty ? contracts : ownerContracts;
        if (candidates.Any(contract => RepositoryPortView.IsAggregateMethod(method, contract.TypeArguments[0], contract.TypeArguments[1], context.Compilation))) return;
        var reason = method.Name is "FindByIdAsync" or "SaveAsync"
            ? "does not match the approved asynchronous signature"
            : "is outside the FindByIdAsync/SaveAsync contract";
        Report(context, type, method, $"aggregate repository member '{method.Name}' {reason}");
    }

    /// <summary>先檢查查詢方法是否以寫入動詞開頭，再確認回傳型別中是否包含領域實體或聚合根。</summary>
    private static void CheckQuery(SymbolAnalysisContext context, INamedTypeSymbol type, IMethodSymbol method, RoleClassifier classifier)
    {
        if (RepositoryPortView.IsWriteMethod(method.Name))
            Report(context, type, method, $"query repository member '{method.Name}' exposes a persistence write");
        else if (RepositoryPortView.ContainsMutableDomainType(method.ReturnType, classifier))
            Report(context, type, method, $"query repository member '{method.Name}' returns an Aggregate Root or Domain Entity");
    }

    /// <summary>直接宣告的方法在成員位置回報。違規來自繼承或外部契約時，改在公開該方法的受檢型別上回報。</summary>
    private static void Report(SymbolAnalysisContext context, INamedTypeSymbol analyzedType, ISymbol member, string reason)
    {
        var location = SymbolEqualityComparer.Default.Equals(member.ContainingType, analyzedType)
            ? member.Locations.FirstOrDefault(candidate => candidate.IsInSource) : null;
        location ??= analyzedType.Locations.FirstOrDefault(candidate => candidate.IsInSource);
        if (location is not null) DiagnosticReporting.Report(context, RuleDescriptors.RepositoryQueryMethod, location, reason);
    }
}
