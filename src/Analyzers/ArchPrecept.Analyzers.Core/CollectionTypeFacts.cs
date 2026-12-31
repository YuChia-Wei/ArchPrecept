using System.Linq;
using Microsoft.CodeAnalysis;

namespace ArchPrecept.Analyzers.Core;

/// <summary>辨識平台集合的宣告型別，區分可變集合、唯讀檢視與不可變集合。這些判斷不涵蓋元素本身的可變性。</summary>
internal static class CollectionTypeFacts
{
    /// <summary>從陣列、具名型別或泛型參數的條件約束，判斷呼叫端能否透過宣告型別修改集合內容。</summary>
    internal static bool ExposesMutableCollection(ITypeSymbol type) => type is IArrayTypeSymbol
        || type.SpecialType == SpecialType.System_Array
        || (type is INamedTypeSymbol named && ExposesMutableCollection(named))
        || (type is ITypeParameterSymbol parameter && RoleClassifier.TypeClosure(parameter).OfType<ITypeParameterSymbol>()
            .SelectMany(candidate => candidate.ConstraintTypes).OfType<INamedTypeSymbol>().Any(ExposesMutableCollection));

    /// <summary>先查型別及其基底類別，再比對實作的介面。已知唯讀包裝即使實作可變介面，也按唯讀型別處理。</summary>
    private static bool ExposesMutableCollection(INamedTypeSymbol type)
    {
        for (var current = type; current is not null; current = current.BaseType)
        {
            if (!IsCollectionAssembly(current.ContainingAssembly)) continue;
            // Known read-only wrappers and immutable implementations can implement mutable interfaces explicitly.
            if (IsKnownContainer(current)) return IsMutableContainer(current);
            if (IsAdditionalReadOnlyContainer(current)) return false;
            if (IsAdditionalMutableContainer(current)) return true;
        }

        return type.AllInterfaces.Any(contract => IsCollectionAssembly(contract.ContainingAssembly)
            && ((IsKnownContainer(contract) && IsMutableContainer(contract)) || IsAdditionalMutableContainer(contract)));
    }

    /// <summary>比對平台集合組件的名稱，並確認公開金鑰權杖非空，降低將專案中的同名型別當成平台集合的機會。</summary>
    private static bool IsCollectionAssembly(IAssemblySymbol? assembly) => assembly is not null
        && !assembly.Identity.PublicKeyToken.IsEmpty
        && assembly.Identity.Name is "System.Runtime" or "System.Private.CoreLib" or "mscorlib" or "netstandard"
            or "System" or "System.Core" or "System.Collections" or "System.Collections.NonGeneric" or "System.Collections.Concurrent"
            or "System.Collections.Immutable" or "System.ObjectModel";

    /// <summary>辨識凍結集合和其他已知的唯讀包裝，避免僅因它們實作可變介面就回報違規。</summary>
    private static bool IsAdditionalReadOnlyContainer(INamedTypeSymbol type) => type.ContainingNamespace.ToDisplayString() switch
    {
        "System.Collections.Frozen" => type.Name is "FrozenDictionary" or "FrozenSet",
        "System.Collections.ObjectModel" => type.Name is "ReadOnlySet" or "ReadOnlyObservableCollection",
        _ => false
    };

    /// <summary>補充辨識非泛型可變集合及支援並行操作的可變集合。</summary>
    private static bool IsAdditionalMutableContainer(INamedTypeSymbol type) => type.ContainingNamespace.ToDisplayString() switch
    {
        "System.Collections" => type.Name is "IList" or "IDictionary" or "ArrayList" or "Hashtable" or "SortedList"
            or "Queue" or "Stack" or "BitArray" or "CollectionBase" or "DictionaryBase",
        "System.Collections.Concurrent" => type.Name is "ConcurrentDictionary" or "ConcurrentQueue" or "ConcurrentStack"
            or "ConcurrentBag" or "BlockingCollection" or "IProducerConsumerCollection",
        _ => false
    };

    /// <summary>依組件、命名空間與型別名稱辨識已知泛型容器，供分析器檢查集合是否可修改，或繼續檢查元素、索引鍵與值。</summary>
    internal static bool IsKnownContainer(INamedTypeSymbol type)
    {
        if (type.TypeArguments.Length == 0) return false;
        var assembly = type.ContainingAssembly.Identity.Name;
        if (assembly is not ("System.Runtime" or "System.Collections" or "System.Private.CoreLib" or "mscorlib" or "System.Collections.Immutable" or "System.ObjectModel")) return false;
        var ns = type.ContainingNamespace.ToDisplayString();
        return ns == "System.Collections.Generic" && type.Name is
            "List" or "Dictionary" or "HashSet" or "SortedSet" or "SortedDictionary" or "SortedList" or "Queue" or "Stack" or "LinkedList"
            or "IEnumerable" or "ICollection" or "IList" or "IDictionary" or "ISet" or "IReadOnlyCollection" or "IReadOnlyList" or "IReadOnlyDictionary" or "IReadOnlySet"
            || ns == "System.Collections.Immutable" && type.Name is "ImmutableArray" or "ImmutableList" or "ImmutableHashSet" or "ImmutableDictionary" or "ImmutableSortedDictionary" or "ImmutableSortedSet" or "ImmutableQueue" or "ImmutableStack" or "IImmutableList" or "IImmutableSet" or "IImmutableDictionary" or "IImmutableQueue" or "IImmutableStack"
            || ns == "System.Collections.ObjectModel" && type.Name is "Collection" or "ObservableCollection" or "ReadOnlyCollection" or "ReadOnlyDictionary";
    }

    /// <summary>依已辨識的容器名稱，判斷其介面或實作是否允許新增、移除或取代元素。</summary>
    internal static bool IsMutableContainer(INamedTypeSymbol type) => type.Name is
        "List" or "Dictionary" or "HashSet" or "SortedSet" or "SortedDictionary" or "SortedList" or "Queue" or "Stack" or "LinkedList"
        or "ICollection" or "IList" or "IDictionary" or "ISet" or "Collection" or "ObservableCollection";
}
