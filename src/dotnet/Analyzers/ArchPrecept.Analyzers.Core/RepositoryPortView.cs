using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;

namespace ArchPrecept.Analyzers.Core;

/// <summary>整理從指定儲存庫型別能使用的公開成員，供儲存庫規則與控制器的純查詢例外檢查共用。</summary>
internal static class RepositoryPortView
{
    /// <summary>可能改寫資料的方法名稱開頭，供查詢儲存庫和控制器純查詢例外共用。</summary>
    private static readonly string[] WritePrefixes =
        { "Save", "Add", "Create", "Insert", "Update", "Delete", "Remove", "Upsert", "Persist", "Purge" };

    /// <summary>列出型別與繼承來源明確宣告的公開一般方法，保留泛型引數的實際替換結果，並排除重複符號。</summary>
    internal static ImmutableArray<IMethodSymbol> GetEffectiveMethods(INamedTypeSymbol type)
    {
        var result = ImmutableArray.CreateBuilder<IMethodSymbol>();
        var seen = new HashSet<ISymbol>(SymbolEqualityComparer.Default);
        var owners = type.TypeKind == TypeKind.Interface
            ? new[] { type }.Concat(type.AllInterfaces)
            : BaseTypes(type);
        foreach (var owner in owners)
        foreach (var method in owner.GetMembers().OfType<IMethodSymbol>())
        {
            if (method.MethodKind != MethodKind.Ordinary || method.IsImplicitlyDeclared
                || method.DeclaredAccessibility != Accessibility.Public) continue;
            if (seen.Add(method)) result.Add(method);
        }
        return result.ToImmutable();
    }

    /// <summary>從指定型別逐層列出基底類別，到達 System.Object 前停止。</summary>
    private static IEnumerable<INamedTypeSymbol> BaseTypes(INamedTypeSymbol type)
    {
        for (var current = type; current is not null && current.SpecialType != SpecialType.System_Object; current = current.BaseType)
            yield return current;
    }

    /// <summary>找出型別本身或繼承關係中的聚合根儲存庫與相容契約，保留每一組聚合根與識別碼型別。</summary>
    internal static ImmutableArray<INamedTypeSymbol> AggregateContracts(INamedTypeSymbol type, RoleClassifier classifier) =>
        RoleClassifier.TypeClosure(type).OfType<INamedTypeSymbol>()
            .Where(candidate => candidate.TypeArguments.Length == 2
                && (classifier.IsDirectContract(candidate, "aggregate-repository")
                    || classifier.IsDirectContract(candidate, "compatibility-repository"))).ToImmutableArray();

    /// <summary>依呼叫端持有的查詢介面或具體型別，檢查公開成員有沒有同時提供寫入或其他服務能力。方法內部的副作用不在判斷範圍內。</summary>
    internal static bool IsQueryOnly(ITypeSymbol type, RoleClassifier classifier)
    {
        if (type is not INamedTypeSymbol named || type.TypeKind == TypeKind.Error
            || classifier.Configuration.Errors.Count != 0 || !(classifier.Is(type, "query-repository") || classifier.Is(type, "query-service"))
            || classifier.Is(type, "aggregate-repository") || classifier.Is(type, "compatibility-repository")
            || classifier.Is(type, "generic-repository") || classifier.Is(type, "integration-event-publisher")
            || classifier.Is(type, "outbox-port")) return false;
        if (RoleClassifier.TypeClosure(type).Any(candidate => candidate.TypeKind == TypeKind.Error)) return false;
        // A writable property/event also exposes a mutation even without a write-named method.
        var owners = named.TypeKind == TypeKind.Interface ? new[] { named }.Concat(named.AllInterfaces) : BaseTypes(named);
        if (owners.SelectMany(owner => owner.GetMembers()).Any(member =>
            member is IPropertySymbol property && property.DeclaredAccessibility == Accessibility.Public
                && (property.SetMethod is not null && property.SetMethod.DeclaredAccessibility == Accessibility.Public
                    || property.IsStatic || property.ReturnsByRef || property.ReturnsByRefReadonly
                    || HasUnresolvedType(property.Type) || ContainsMutableDomainType(property.Type, classifier)
                    || ReturnsCapability(property.Type, classifier)
                    || property.Parameters.Any(parameter => HasUnresolvedType(parameter.Type)))
            || member is IFieldSymbol field && field.DeclaredAccessibility == Accessibility.Public
                && (!field.IsReadOnly && !field.IsConst || HasUnresolvedType(field.Type) || ContainsMutableDomainType(field.Type, classifier)
                    || ReturnsCapability(field.Type, classifier))
            || member is IEventSymbol && member.DeclaredAccessibility == Accessibility.Public)) return false;
        return GetEffectiveMethods(named).All(method => !method.IsStatic && !method.ReturnsByRef && !method.ReturnsByRefReadonly
            && !HasUnresolvedType(method.ReturnType) && method.Parameters.All(parameter => parameter.RefKind == RefKind.None && !HasUnresolvedType(parameter.Type))
            && !IsWriteMethod(method.Name) && !ContainsMutableDomainType(method.ReturnType, classifier)
            && !ReturnsCapability(method.ReturnType, classifier));
    }

    /// <summary>沿陣列元素及泛型引數檢查回傳型別，判斷查詢結果是否讓呼叫端取得儲存庫、服務、處理器或訊息傳遞等能力。</summary>
    private static bool ReturnsCapability(ITypeSymbol type, RoleClassifier classifier) =>
        classifier.Is(type, "repository") || classifier.Is(type, "domain-service")
        || classifier.Is(type, "bus") || classifier.Is(type, "transport") || classifier.Is(type, "use-case")
        || classifier.Is(type, "handler") || classifier.Is(type, "domain-event-dispatcher")
        || classifier.Is(type, "integration-event-publisher") || classifier.Is(type, "outbox-port")
        || type is IArrayTypeSymbol array && ReturnsCapability(array.ElementType, classifier)
        || type is INamedTypeSymbol named && named.TypeArguments.Any(argument => ReturnsCapability(argument, classifier));

    /// <summary>確認儲存庫的識別碼型別符合每個已辨識的聚合根契約。無法取得契約的識別碼型別時，略過這項比對。</summary>
    internal static bool HasCompatibleIdentity(ITypeSymbol aggregate, ITypeSymbol id, RoleClassifier classifier)
    {
        var identities = RoleClassifier.TypeClosure(aggregate).OfType<INamedTypeSymbol>()
            .Where(candidate => candidate.TypeArguments.Length == 1 && classifier.IsDirectContract(candidate, "aggregate"))
            .Select(candidate => candidate.TypeArguments[0]).ToArray();
        return identities.Length == 0 || identities.All(identity => SymbolEqualityComparer.Default.Equals(identity, id));
    }

    /// <summary>以區分大小寫的前綴比對找出可能寫入資料的方法，無須執行方法本體。</summary>
    internal static bool IsWriteMethod(string name) => WritePrefixes.Any(prefix => name.StartsWith(prefix, StringComparison.Ordinal));

    /// <summary>檢查宣告的回傳型別是否直接或經由陣列及泛型引數帶出實體或聚合根。</summary>
    internal static bool ContainsMutableDomainType(ITypeSymbol type, RoleClassifier classifier) =>
        ContainsMutableDomainType(type, classifier, new HashSet<ITypeSymbol>(SymbolEqualityComparer.Default));

    /// <summary>逐層檢查型別、陣列元素與泛型引數，略過已走訪的符號。一般物件的屬性與欄位不會展開。</summary>
    private static bool ContainsMutableDomainType(ITypeSymbol type, RoleClassifier classifier, HashSet<ITypeSymbol> visited)
    {
        if (!visited.Add(type)) return false;
        if (classifier.Is(type, "aggregate") || classifier.Is(type, "entity")) return true;
        if (type is IArrayTypeSymbol array) return ContainsMutableDomainType(array.ElementType, classifier, visited);
        return type is INamedTypeSymbol named && named.TypeArguments.Any(argument => ContainsMutableDomainType(argument, classifier, visited));
    }

    /// <summary>檢查型別、陣列元素或泛型引數是否包含編譯器無法解析的型別，以免誤判為純查詢。</summary>
    private static bool HasUnresolvedType(ITypeSymbol type) => type.TypeKind == TypeKind.Error
        || type is IArrayTypeSymbol array && HasUnresolvedType(array.ElementType)
        || type is INamedTypeSymbol named && named.TypeArguments.Any(HasUnresolvedType);

    /// <summary>依一組聚合根與識別碼型別核對 FindByIdAsync 或 SaveAsync 的完整簽章，允許第二個參數為 CancellationToken。</summary>
    internal static bool IsAggregateMethod(IMethodSymbol method, ITypeSymbol aggregate, ITypeSymbol id, Compilation compilation)
    {
        if (method.IsStatic || method.Arity != 0 || method.ReturnsByRef || method.ReturnsByRefReadonly
            || method.Parameters.Length < 1 || method.Parameters.Length > 2
            || method.Parameters.Any(parameter => parameter.RefKind != RefKind.None || parameter.IsParams)) return false;
        if (method.Parameters.Length == 2 && !IsBcl(method.Parameters[1].Type, "System.Threading.CancellationToken", compilation)) return false;
        if (method.Name == "FindByIdAsync")
            return SymbolEqualityComparer.Default.Equals(method.Parameters[0].Type, id)
                && method.ReturnType is INamedTypeSymbol task && IsBcl(task.OriginalDefinition, "System.Threading.Tasks.Task`1", compilation)
                && SymbolEqualityComparer.Default.Equals(task.TypeArguments[0], aggregate);
        return method.Name == "SaveAsync" && SymbolEqualityComparer.Default.Equals(method.Parameters[0].Type, aggregate)
            && IsBcl(method.ReturnType, "System.Threading.Tasks.Task", compilation);
    }

    /// <summary>先從核心組件查找指定的 .NET 型別，再視需要從整次編譯解析。型別符號須一致，且來源組件須有公開金鑰權杖。</summary>
    private static bool IsBcl(ITypeSymbol type, string metadataName, Compilation compilation)
    {
        var core = compilation.GetSpecialType(SpecialType.System_Object).ContainingAssembly;
        var expected = core.GetTypeByMetadataName(metadataName);
        if (expected is null)
            expected = compilation.GetTypeByMetadataName(metadataName);
        return expected is not null && expected.ContainingAssembly.Identity.PublicKeyToken.Length != 0
            && SymbolEqualityComparer.Default.Equals(type, expected);
    }
}
