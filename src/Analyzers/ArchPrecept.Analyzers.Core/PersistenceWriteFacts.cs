using System.Linq;
using Microsoft.CodeAnalysis;

namespace ArchPrecept.Analyzers.Core;

/// <summary>依方法宣告、覆寫關係和介面實作辨識已知的資料寫入操作，避免把一般記憶體集合的 Add 當成資料庫寫入。</summary>
internal static class PersistenceWriteFacts
{
    /// <summary>沿覆寫關係查找方法宣告，並確認目前方法是否實作了寫入契約的介面成員。</summary>
    internal static bool IsWrite(IMethodSymbol method, RoleClassifier classifier)
    {
        for (var current = method; current is not null; current = current.OverriddenMethod)
        {
            if (IsDeclaredWrite(current, classifier)) return true;
            foreach (var contract in current.ContainingType.AllInterfaces)
            foreach (var member in contract.GetMembers().OfType<IMethodSymbol>())
            {
                if (!IsDeclaredWrite(member, classifier)) continue;
                var implementation = current.ContainingType.FindImplementationForInterfaceMember(member);
                if (SymbolEqualityComparer.Default.Equals(implementation?.OriginalDefinition, current.OriginalDefinition)) return true;
            }
        }
        return false;
    }

    /// <summary>區分資料庫內容物件的儲存方法，以及內容物件或資料集的新增、修改與刪除方法，略過靜態方法。</summary>
    private static bool IsDeclaredWrite(IMethodSymbol method, RoleClassifier classifier)
    {
        if (method.IsStatic) return false;
        var name = method.Name;
        if (name is "SaveChanges" or "SaveChangesAsync")
            return IsDirectRole(method.ContainingType, "db-context", classifier);
        return name is "Add" or "AddAsync" or "Update" or "Remove"
            && (IsDirectRole(method.ContainingType, "db-context", classifier)
                || IsDirectRole(method.ContainingType, "db-set", classifier));
    }

    /// <summary>確認方法由已登錄的資料存取契約直接宣告，或由啟用的命名慣例辨識，避免把衍生類別新增的同名方法當作契約實作。</summary>
    private static bool IsDirectRole(INamedTypeSymbol type, string role, RoleClassifier classifier) =>
        classifier.IsDirectContract(type, role)
        || classifier.Match(type, role) is { Matched: true, Evidence: "naming-convention" };
}
