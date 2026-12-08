using System.Linq;
using Microsoft.CodeAnalysis;

namespace ArchPrecept.Analyzers.Core;

internal static class CollectionTypeFacts
{
    /// <summary>判斷宣告型別是否提供已知集合寫入能力。</summary>
    internal static bool ExposesMutableCollection(ITypeSymbol type) => type is IArrayTypeSymbol
        || type.SpecialType == SpecialType.System_Array
        || (type is INamedTypeSymbol named && ExposesMutableCollection(named))
        || (type is ITypeParameterSymbol parameter && RoleClassifier.TypeClosure(parameter).OfType<ITypeParameterSymbol>()
            .SelectMany(candidate => candidate.ConstraintTypes).OfType<INamedTypeSymbol>().Any(ExposesMutableCollection));

    /// <summary>沿型別基底及介面尋找已知集合契約，保留唯讀實作的語意。</summary>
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

    /// <summary>限制已知集合型別來自可辨識的已簽署平台組件。</summary>
    private static bool IsCollectionAssembly(IAssemblySymbol? assembly) => assembly is not null
        && !assembly.Identity.PublicKeyToken.IsEmpty
        && assembly.Identity.Name is "System.Runtime" or "System.Private.CoreLib" or "mscorlib" or "netstandard"
            or "System" or "System.Core" or "System.Collections" or "System.Collections.NonGeneric" or "System.Collections.Concurrent"
            or "System.Collections.Immutable" or "System.ObjectModel";

    /// <summary>辨識其他已知的唯讀集合實作。</summary>
    private static bool IsAdditionalReadOnlyContainer(INamedTypeSymbol type) => type.ContainingNamespace.ToDisplayString() switch
    {
        "System.Collections.Frozen" => type.Name is "FrozenDictionary" or "FrozenSet",
        "System.Collections.ObjectModel" => type.Name is "ReadOnlySet" or "ReadOnlyObservableCollection",
        _ => false
    };

    /// <summary>辨識非泛型集合與並行集合的常見寫入契約及實作。</summary>
    private static bool IsAdditionalMutableContainer(INamedTypeSymbol type) => type.ContainingNamespace.ToDisplayString() switch
    {
        "System.Collections" => type.Name is "IList" or "IDictionary" or "ArrayList" or "Hashtable" or "SortedList"
            or "Queue" or "Stack" or "BitArray" or "CollectionBase" or "DictionaryBase",
        "System.Collections.Concurrent" => type.Name is "ConcurrentDictionary" or "ConcurrentQueue" or "ConcurrentStack"
            or "ConcurrentBag" or "BlockingCollection" or "IProducerConsumerCollection",
        _ => false
    };

    /// <summary>只將已知 BCL collection 的型別引數解讀成元素，不猜測任意 generic wrapper。</summary>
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

    /// <summary>辨識允許寫入操作的已知泛型集合契約與實作。</summary>
    internal static bool IsMutableContainer(INamedTypeSymbol type) => type.Name is
        "List" or "Dictionary" or "HashSet" or "SortedSet" or "SortedDictionary" or "SortedList" or "Queue" or "Stack" or "LinkedList"
        or "ICollection" or "IList" or "IDictionary" or "ISet" or "Collection" or "ObservableCollection";
}
