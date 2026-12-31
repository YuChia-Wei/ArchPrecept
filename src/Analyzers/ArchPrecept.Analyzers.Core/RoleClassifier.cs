using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Runtime.CompilerServices;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace ArchPrecept.Analyzers.Core;

/// <summary>在同一次編譯中辨識型別扮演的架構角色，記錄判斷依據，並決定哪些規則適用於該型別。</summary>
internal sealed class RoleClassifier
{
    /// <summary>讓同一次編譯中使用相同分析器選項的檢查共用分類器。快取不會要求已結束的編譯一直留在記憶體。</summary>
    private static readonly ConditionalWeakTable<Compilation, ConcurrentDictionary<AnalyzerOptions, RoleClassifier>> States = new();
    /// <summary>提供本次分析的組件與參考型別，供契約解析和型別身分比對使用。</summary>
    private readonly Compilation compilation;
    /// <summary>依型別符號及角色保存比對結果，讓不同規則可以重用相同的判斷。</summary>
    private readonly ConcurrentDictionary<ISymbol, ConcurrentDictionary<string, RoleMatch>> matches = new(SymbolEqualityComparer.Default);
    /// <summary>各角色經設定檔明確指定且已解析的契約型別定義。</summary>
    private readonly Dictionary<string, HashSet<ISymbol>> configured = new(StringComparer.Ordinal);
    /// <summary>本次編譯可解析的 ArchPrecept 契約和平台型別，依角色整理。</summary>
    private readonly Dictionary<string, ImmutableArray<INamedTypeSymbol>> builtIn = new(StringComparer.Ordinal);
    /// <summary>不需先符合官方契約就已選用的診斷編號。各條規則仍須檢查目標角色及宣告條件。</summary>
    private readonly HashSet<string> enabledRules = new(StringComparer.Ordinal);
    /// <summary>記錄各條規則可以透過哪些官方契約啟用，避免把一個型別的預設檢查套用到整個組件。</summary>
    private readonly Dictionary<string, HashSet<ISymbol>> contractRules = new(StringComparer.Ordinal);
    /// <summary>已解析且明確選用純查詢例外的控制器。建構子接收的查詢型別仍須另外檢查。</summary>
    private readonly HashSet<ISymbol> pureQueryControllers = new(SymbolEqualityComparer.Default);
    /// <summary>目前編譯合併後的分析器設定，包含契約解析時發現的錯誤。</summary>
    internal AnalyzerConfiguration Configuration { get; }

    /// <summary>依編譯實例和分析器選項共用分類器，讓不同檢查能重用同一組設定與角色比對結果。</summary>
    internal static RoleClassifier For(Compilation compilation, AnalyzerOptions options) =>
        States.GetValue(compilation, _ => new ConcurrentDictionary<AnalyzerOptions, RoleClassifier>())
            .GetOrAdd(options, _ => new RoleClassifier(compilation, options));

    /// <summary>解析自訂契約、官方契約、平台型別與純查詢例外。完成設定驗證後才決定一般規則與官方契約的啟用範圍。</summary>
    private RoleClassifier(Compilation compilation, AnalyzerOptions options)
    {
        this.compilation = compilation;
        Configuration = AnalyzerConfiguration.Load(options);
        foreach (var mapping in Configuration.Mappings)
        {
            var contracts = new HashSet<ISymbol>(SymbolEqualityComparer.Default);
            foreach (var contract in mapping.Value)
            {
                var symbol = Resolve(contract.MetadataName, contract.AssemblyName, false);
                if (symbol is null)
                    Configuration.Errors.Add($"Role '{mapping.Key}': cannot uniquely resolve {contract.MetadataName} in assembly {contract.AssemblyName}.");
                else if (mapping.Key is "aggregate-repository" or "compatibility-repository" && symbol.Arity != 2)
                    Configuration.Errors.Add($"Role '{mapping.Key}' requires a contract with aggregate and ID type parameters (arity 2): {contract.MetadataName} in assembly {contract.AssemblyName}.");
                else if (!contracts.Add(symbol.OriginalDefinition))
                    Configuration.Errors.Add($"Duplicate contract for role '{mapping.Key}': {contract.MetadataName} in assembly {contract.AssemblyName}.");
            }
            configured.Add(mapping.Key, contracts);
        }
        AddBuiltIn("aggregate", "ArchPrecept.Contracts.Domain", "IAggregateRoot`1", "AggregateRoot`1");
        AddBuiltIn("entity", "ArchPrecept.Contracts.Domain", "IDomainEntity`1", "DomainEntity`1");
        AddBuiltIn("value-object", "ArchPrecept.Contracts.Domain", "IValueObject", "ValueObject");
        AddBuiltIn("aggregate-repository", "ArchPrecept.Contracts.Application", "IAggregateRepository`2");
        AddBuiltIn("compatibility-repository", "ArchPrecept.Contracts.Application", "IDomainRepository`2");
        AddBuiltIn("query-repository", "ArchPrecept.Contracts.Application", "IQueryRepository");
        AddBuiltIn("domain-event-dispatcher", "ArchPrecept.Contracts.Application", "IDomainEventDispatcher");
        AddBuiltIn("integration-event-publisher", "ArchPrecept.Contracts.Application.Messaging", "IIntegrationEventPublisher");
        AddBuiltIn("event-sourced-aggregate", "ArchPrecept.Contracts.Domain.EventSourcing", "EsAggregateRoot`1");
        AddPlatform("controller", "Microsoft.AspNetCore.Mvc.ControllerBase", "Microsoft.AspNetCore.Mvc.Core");
        AddPlatform("db-context", "Microsoft.EntityFrameworkCore.DbContext", "Microsoft.EntityFrameworkCore");
        AddPlatform("db-set", "Microsoft.EntityFrameworkCore.DbSet`1", "Microsoft.EntityFrameworkCore");
        AddPlatform("bus", "Wolverine.IMessageBus", "Wolverine");
        AddPlatform("bus", "MediatR.IMediator", "MediatR");
        AddPlatform("service-locator", "CommonServiceLocator.IServiceLocator", "CommonServiceLocator");
        foreach (var selection in Configuration.PureQueries.Values)
        {
            var selectedType = Resolve(selection.MetadataName, selection.AssemblyName, false);
            if (selectedType is null || selectedType.TypeKind != TypeKind.Class
                || !Classify(selectedType, "controller").Matched)
                Configuration.Errors.Add($"PureQuery: cannot resolve a controller {selection.MetadataName} in assembly {selection.AssemblyName}.");
            else if (selection.Enabled) pureQueryControllers.Add(selectedType);
        }
        // Resolve policy after validating all mappings and exceptions. Invalid settings disable both paths.
        foreach (var id in RuleCatalog.Ids)
        {
            if (Configuration.IsEnabled(id)) enabledRules.Add(id);
            else if (!Configuration.IsEnabled(id, officialContract: true)) contractRules.Remove(id);
        }
    }

    /// <summary>在目前組件與參考組件中依名稱尋找唯一的型別。解析產品契約時，另核對組件主版本、文化特性及公開金鑰權杖。</summary>
    private INamedTypeSymbol? Resolve(string metadataName, string assemblyName, bool product)
    {
        var assemblies = compilation.SourceModule.ReferencedAssemblySymbols.Concat(new[] { compilation.Assembly });
        var candidates = assemblies.Where(assembly => assembly.Identity.Name == assemblyName
                && (!product || (assembly.Identity.Version.Major == 0 && string.IsNullOrEmpty(assembly.Identity.CultureName)
                    && assembly.Identity.PublicKeyToken.IsEmpty)))
            .Select(assembly => assembly.GetTypeByMetadataName(metadataName)).Where(symbol => symbol is not null).ToArray();
        return candidates.Length == 1 ? candidates[0] : null;
    }

    /// <summary>登錄可解析的 ArchPrecept 契約，並將角色對應的規則限定在使用這些契約的型別上自動啟用。</summary>
    private void AddBuiltIn(string role, string assembly, params string[] names)
    {
        builtIn[role] = names.Select(name => Resolve(assembly + "." + name, assembly, true))
            .Where(symbol => symbol is not null).Cast<INamedTypeSymbol>().ToImmutableArray();
        if (builtIn[role].IsEmpty) return;
        // Only official contracts contribute defaults. Platform types are evidence for other checks.
        foreach (var id in RuleCatalog.Ids.Where(id => RuleCatalog.GetRoles(id).Contains(role)))
        {
            if (!contractRules.TryGetValue(id, out var contracts))
            {
                contracts = new HashSet<ISymbol>(SymbolEqualityComparer.Default);
                contractRules.Add(id, contracts);
            }
            contracts.UnionWith(builtIn[role]);
        }
    }

    /// <summary>判斷這次編譯是否可能需要執行某條規則。仍須另行確認該規則是否適用於受檢型別。</summary>
    internal bool MayAnalyze(string id) => enabledRules.Contains(id) || contractRules.ContainsKey(id);

    /// <summary>檢查規則是否已普遍啟用，或受檢型別及其繼承關係是否符合該規則的官方契約。</summary>
    internal bool IsEnabled(string id, ITypeSymbol? subject) =>
        enabledRules.Contains(id) || (subject is not null && contractRules.TryGetValue(id, out var contracts)
            && TypeClosure(subject).Any(candidate => contracts.Contains(candidate.OriginalDefinition)));

    /// <summary>加入可辨識的平台型別，供角色比對使用。僅參考平台組件不會自動啟用產品規則。</summary>
    private void AddPlatform(string role, string metadataName, string assembly)
    {
        var symbol = Resolve(metadataName, assembly, false);
        if (symbol is null) return;
        builtIn.TryGetValue(role, out var current);
        builtIn[role] = (current.IsDefault ? ImmutableArray<INamedTypeSymbol>.Empty : current).Add(symbol);
    }

    /// <summary>依型別及角色快取辨識結果。型別不存在、編譯器無法解析型別或分析器設定有誤時，回傳未匹配的結果。</summary>
    internal RoleMatch Match(ITypeSymbol? type, string role)
    {
        if (type is null || type.TypeKind == TypeKind.Error || Configuration.Errors.Count != 0) return RoleMatch.None;
        return matches.GetOrAdd(type, _ => new ConcurrentDictionary<string, RoleMatch>(StringComparer.Ordinal))
            .GetOrAdd(role, _ => Classify(type, role));
    }

    /// <summary>判斷型別是否符合指定角色。需要知道辨識依據與可信程度時，請使用 Match。</summary>
    internal bool Is(ITypeSymbol? type, string role) => Match(type, role).Matched;

    /// <summary>確認設定有效，且呼叫端已為這個控制器型別明確啟用純查詢例外。</summary>
    internal bool AllowsPureQuery(INamedTypeSymbol controller) =>
        Configuration.Errors.Count == 0 && pureQueryControllers.Contains(controller);

    /// <summary>共用一次型別走訪結果，列出該型別符合的所有角色，供組件摘要逐一計數。</summary>
    internal IEnumerable<string> MatchedRoles(INamedTypeSymbol type)
    {
        var chain = TypeClosure(type).ToArray();
        foreach (var role in AnalyzerConfiguration.Roles)
            if (Classify(type, role, chain).Matched)
                yield return role;
    }

    /// <summary>整理型別本身、基底類別、介面與泛型條件約束，再判斷是否符合指定角色。</summary>
    private RoleMatch Classify(ITypeSymbol type, string role) => Classify(type, role, TypeClosure(type).ToArray());

    /// <summary>比對明確設定、內建契約、可推導的角色與命名條件，回傳首個匹配的依據。傳輸型別優先核對平台組件與命名空間。</summary>
    private RoleMatch Classify(ITypeSymbol type, string role, ITypeSymbol[] chain)
    {
        if (role == "transport" && chain.Any(candidate =>
                (InNamespace(candidate, "Microsoft.AspNetCore") && candidate.ContainingAssembly?.Identity.Name.StartsWith("Microsoft.AspNetCore.", StringComparison.Ordinal) == true)
                || (InNamespace(candidate, "Wolverine") && candidate.ContainingAssembly?.Identity.Name == "Wolverine")
                || (InNamespace(candidate, "MediatR") && candidate.ContainingAssembly?.Identity.Name == "MediatR")
                || (InNamespace(candidate, "Grpc.Core") && candidate.ContainingAssembly?.Identity.Name == "Grpc.Core.Api"
                    && !SymbolEqualityComparer.Default.Equals(candidate.ContainingAssembly, compilation.Assembly))))
            return new RoleMatch(role, "built-in-contract", "high", "platform assembly/namespace");
        if (configured.TryGetValue(role, out var definitions))
        {
            var match = chain.FirstOrDefault(candidate => definitions.Contains(candidate.OriginalDefinition));
            if (match is not null) return new RoleMatch(role, "configured-contract", "high", match.ToDisplayString());
        }
        if (builtIn.TryGetValue(role, out var contracts))
        {
            var match = chain.FirstOrDefault(candidate => contracts.Any(contract => SameDefinition(candidate, contract)));
            if (match is not null)
                return new RoleMatch(role, SameDefinition(type, match) ? "built-in-contract" : "inherited-contract", "high", match.ToDisplayString());
        }
        if (role == "grpc-service")
        {
            var match = chain.FirstOrDefault(candidate => candidate.TypeKind == TypeKind.Class && !SameDefinition(candidate, type)
                && candidate.GetAttributes().Any(attribute => attribute.AttributeClass is { Name: "BindServiceMethodAttribute" } attributeType
                    && KnownSymbols.IsPlatform(attributeType, compilation, "Grpc.Core.BindServiceMethodAttribute", "Grpc.Core.Api")));
            if (match is not null) return new RoleMatch(role, "inherited-contract", "high", match.ToDisplayString());
        }
        if (role == "background-service")
        {
            var match = chain.FirstOrDefault(candidate => candidate.Name == "BackgroundService"
                && KnownSymbols.IsPlatform(candidate, compilation, "Microsoft.Extensions.Hosting.BackgroundService",
                    "Microsoft.Extensions.Hosting.Abstractions"));
            if (match is not null)
                return new RoleMatch(role, SameDefinition(type, match) ? "built-in-contract" : "inherited-contract", "high", match.ToDisplayString());
        }
        // Repository is the union of its precise subroles; it has no required runtime marker.
        if (role == "repository")
        {
            foreach (var subrole in new[] { "aggregate-repository", "compatibility-repository", "query-repository", "generic-repository" })
            {
                var match = Classify(type, subrole, chain);
                if (match.Matched) return new RoleMatch(role, match.Evidence, match.Confidence, match.Contract);
            }
        }
        if (role == "entity")
        {
            var aggregate = Classify(type, "aggregate", chain);
            if (aggregate.Matched) return new RoleMatch(role, aggregate.Evidence, aggregate.Confidence, aggregate.Contract);
        }
        if (role == "handler")
        {
            var dispatch = Classify(type, "dispatch-handler", chain);
            if (dispatch.Matched) return new RoleMatch(role, dispatch.Evidence, dispatch.Confidence, dispatch.Contract);
        }
        if (Configuration.Conventions.TryGetValue(role, out var convention))
        {
            if (chain.Any(candidate => ConventionMatches(candidate, convention)))
                return new RoleMatch(role, "naming-convention", "low", "configured suffix/namespace");
            return RoleMatch.None;
        }
        // VO and Entity references in VO rules require explicit evidence even in legacy mode.
        if (Configuration.NamingConventions && chain.Any(candidate => LegacyMatches(candidate, role)))
            return new RoleMatch(role, "naming-convention", "low", "legacy name convention");
        return RoleMatch.None;
    }

    /// <summary>只比對型別本身是否為已登錄的契約或符合預設命名慣例，避免把繼承契約的實作當作契約宣告。</summary>
    internal bool IsDirectContract(INamedTypeSymbol type, string role)
    {
        if (configured.TryGetValue(role, out var definitions) && definitions.Contains(type.OriginalDefinition)) return true;
        if (builtIn.TryGetValue(role, out var contracts) && contracts.Any(contract => SameDefinition(type, contract))) return true;
        return Configuration.NamingConventions && LegacyMatches(type, role);
    }

    /// <summary>比較兩個型別的原始定義，讓使用不同泛型引數的同一契約仍能被辨識。</summary>
    private static bool SameDefinition(ITypeSymbol left, ITypeSymbol right) =>
        SymbolEqualityComparer.Default.Equals(left.OriginalDefinition, right.OriginalDefinition);

    /// <summary>從指定型別走訪基底類別、實作的介面及泛型參數的條件約束。每個型別符號只走訪一次。</summary>
    internal static IEnumerable<ITypeSymbol> TypeClosure(ITypeSymbol type)
    {
        var pending = new Stack<ITypeSymbol>();
        var visited = new HashSet<ITypeSymbol>(SymbolEqualityComparer.Default);
        pending.Push(type);
        while (pending.Count != 0)
        {
            var current = pending.Pop();
            if (!visited.Add(current)) continue;
            yield return current;
            if (current is ITypeParameterSymbol parameter)
                foreach (var constraint in parameter.ConstraintTypes) pending.Push(constraint);
            if (current is INamedTypeSymbol named)
            {
                if (named.BaseType is not null) pending.Push(named.BaseType);
                foreach (var contract in named.Interfaces) pending.Push(contract);
            }
        }
    }

    /// <summary>比對設定中指定的名稱尾碼及命名空間，略過沒有設定的條件。</summary>
    private static bool ConventionMatches(ITypeSymbol type, NamingConvention convention) =>
        (convention.Suffix is null || type.Name.EndsWith(convention.Suffix, StringComparison.Ordinal))
        && (convention.Namespace is null || InNamespace(type, convention.Namespace));

    /// <summary>判斷型別是否位於指定命名空間或其子命名空間，避免只看字串開頭而誤認名稱相近的命名空間。</summary>
    internal static bool InNamespace(ITypeSymbol type, string prefix)
    {
        var ns = type.ContainingNamespace?.ToDisplayString() ?? string.Empty;
        return ns == prefix || ns.StartsWith(prefix + ".", StringComparison.Ordinal);
    }

    /// <summary>依預設的型別名稱、尾碼及泛型參數個數推測角色。這類結果只有名稱依據，可信程度較低。</summary>
    private static bool LegacyMatches(ITypeSymbol type, string role)
    {
        var name = type.Name;
        var arity = (type as INamedTypeSymbol)?.Arity ?? 0;
        return role switch
        {
            "aggregate" => name is "IAggregateRoot" or "AggregateRoot" or "EsAggregateRoot"
                || name.EndsWith("Aggregate", StringComparison.Ordinal) || name.EndsWith("AggregateRoot", StringComparison.Ordinal),
            "entity" => name is "IDomainEntity" or "DomainEntity" || name.EndsWith("Entity", StringComparison.Ordinal),
            "aggregate-repository" => name == "IAggregateRepository" && arity == 2,
            "compatibility-repository" => name == "IDomainRepository" && arity == 2,
            "query-repository" => name == "IQueryRepository" || name.EndsWith("QueryRepository", StringComparison.Ordinal),
            "generic-repository" => arity > 0 && name is "IRepository" or "IGenericRepository" or "IWritableRepository" or "ICrudRepository",
            "repository" => name.EndsWith("Repository", StringComparison.Ordinal),
            "use-case" => name.EndsWith("UseCase", StringComparison.Ordinal),
            "handler" => name.EndsWith("Handler", StringComparison.Ordinal),
            "dispatch-handler" => name.EndsWith("CommandHandler", StringComparison.Ordinal) || name.EndsWith("QueryHandler", StringComparison.Ordinal),
            "controller" => name.EndsWith("Controller", StringComparison.Ordinal),
            "mapper" => name.EndsWith("Mapper", StringComparison.Ordinal),
            "projection" => name == "IProjection",
            "event-sourced-aggregate" => name == "EsAggregateRoot",
            "command" => name == "ICommand",
            "query" => name == "IQuery",
            "domain-service" => name.EndsWith("DomainService", StringComparison.Ordinal),
            "bus" => name is "IMessageBus" or "IMediator" or "IDispatcher" || name.EndsWith("Dispatcher", StringComparison.Ordinal),
            "transport" => false,
            "db-context" => name.EndsWith("DbContext", StringComparison.Ordinal),
            "db-set" => name == "DbSet",
            _ => false
        };
    }

    /// <summary>檢查使用案例是否依賴其他使用案例、傳輸框架或訊息匯流排。即使同時實作合法的應用程式介面，也會檢查混入的其他契約。</summary>
    internal bool IsForbiddenUseCaseDependency(ITypeSymbol type)
    {
        if (Is(type, "use-case") || Is(type, "transport")) return true;
        var local = IsLocalApplicationPort(type);
        if (!local) return Is(type, "bus");
        // Check each other contract separately: a valid local port cannot launder a bus mix-in.
        foreach (var candidate in TypeClosure(type))
        {
            if (Match(candidate, "bus") is { Matched: true, Evidence: "configured-contract" }) return true;
            if (Is(candidate, "transport") || Is(candidate, "use-case")) return true;
            if (!IsLocalApplicationPort(candidate) && Is(candidate, "bus")) return true;
        }
        return false;
    }

    /// <summary>確認型別有明確契約可辨識為領域事件分派、整合事件發布或寄件匣介面。只有名稱相符時不採用這項例外。</summary>
    private bool IsLocalApplicationPort(ITypeSymbol type) =>
        new[] { "domain-event-dispatcher", "integration-event-publisher", "outbox-port" }
            .Any(role => Match(type, role) is { Matched: true, Confidence: "high" });
}

/// <summary>記錄型別符合的角色、辨識依據、可信程度及對應契約，供診斷與評估報告說明判斷原因。</summary>
internal sealed class RoleMatch
{
    /// <summary>表示沒有取得指定角色的判斷依據，供無法辨識型別或角色時共用。</summary>
    internal static readonly RoleMatch None = new("", "none", "none", "");
    /// <summary>這次比對所確認的角色。例如聚合根也能被辨識為實體。</summary>
    internal string Role { get; }
    /// <summary>記錄角色來自明確設定、內建契約、繼承關係或命名慣例，供報告區分判斷來源。</summary>
    internal string Evidence { get; }
    /// <summary>區分有型別契約支持的高可信度結果與僅依名稱推測的低可信度結果。</summary>
    internal string Confidence { get; }
    /// <summary>記錄符合的契約型別，或在只依名稱判斷時說明使用了哪種命名慣例。</summary>
    internal string Contract { get; }
    /// <summary>是否找到角色依據。僅依命名慣例推測也會回傳 true，需要明確契約的檢查還須核對可信度。</summary>
    internal bool Matched => Evidence != "none";
    /// <summary>將本次角色比對的結果與依據保存在一起，讓呼叫端能區分契約證據與名稱推測。</summary>
    internal RoleMatch(string role, string evidence, string confidence, string contract)
    { Role = role; Evidence = evidence; Confidence = confidence; Contract = contract; }
}
