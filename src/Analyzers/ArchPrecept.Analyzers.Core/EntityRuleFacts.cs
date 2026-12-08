using Microsoft.CodeAnalysis;

namespace ArchPrecept.Analyzers.Core;

internal static class EntityRuleFacts
{
    /// <summary>以中央分類器確認實體或聚合的精確角色證據。</summary>
    internal static bool IsEntity(RoleClassifier classifier, ITypeSymbol? type) =>
        classifier.Match(type, "entity") is { Matched: true, Confidence: "high" };
}
