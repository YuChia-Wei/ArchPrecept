using Microsoft.CodeAnalysis;

namespace ArchPrecept.Analyzers.Core;

/// <summary>讓實體的封裝、狀態寫入與相依性檢查採用相同的角色辨識條件。</summary>
internal static class EntityRuleFacts
{
    /// <summary>只接受有內建契約或明確角色設定支持的實體與聚合根，略過僅符合命名慣例的型別。</summary>
    internal static bool IsEntity(RoleClassifier classifier, ITypeSymbol? type) =>
        classifier.Match(type, "entity") is { Matched: true, Confidence: "high" };
}
