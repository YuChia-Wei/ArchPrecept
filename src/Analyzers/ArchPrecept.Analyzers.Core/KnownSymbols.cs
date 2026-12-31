using System.Linq;
using Microsoft.CodeAnalysis;

namespace ArchPrecept.Analyzers.Core;

/// <summary>以編譯器實際參考的型別定義辨識平台功能，避免把專案裡的同名型別當成平台提供的實作。</summary>
internal static class KnownSymbols
{
    /// <summary>檢查型別的原始定義是否來自指定的 .NET 基礎類別庫組件，並排除專案自行宣告的同名型別。</summary>
    internal static bool IsBcl(ITypeSymbol? type, Compilation compilation, string metadataName)
    {
        if (type is null || type.TypeKind == TypeKind.Error) return false;
        return compilation.SourceModule.ReferencedAssemblySymbols
            .Where(assembly => assembly.Identity.Name is "System.Private.CoreLib" or "mscorlib"
                or "System.Runtime" or "System.ComponentModel" or "netstandard")
            .Where(assembly => !assembly.Identity.PublicKeyToken.IsEmpty)
            .Any(assembly => SymbolEqualityComparer.Default.Equals(type.OriginalDefinition,
                assembly.GetTypeByMetadataName(metadataName)));
    }

    /// <summary>在指定的參考組件中尋找唯一的型別定義並比對符號。組件名稱用於分類，無法驗證發行者身分。</summary>
    internal static bool IsPlatform(ITypeSymbol? type, Compilation compilation, string metadataName, string assemblyName)
    {
        if (type is null || type.TypeKind == TypeKind.Error) return false;
        var candidates = compilation.SourceModule.ReferencedAssemblySymbols
            .Where(assembly => assembly.Identity.Name == assemblyName)
            .Select(assembly => assembly.GetTypeByMetadataName(metadataName))
            .Where(symbol => symbol is not null).ToArray();
        return candidates.Length == 1 && SymbolEqualityComparer.Default.Equals(type.OriginalDefinition, candidates[0]);
    }
}
