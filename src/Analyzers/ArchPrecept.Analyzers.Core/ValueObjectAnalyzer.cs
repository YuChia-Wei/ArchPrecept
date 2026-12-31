using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace ArchPrecept.Analyzers.Core;

/// <summary>檢查值物件建立後是否仍能改寫狀態，以及成員是否直接或間接持有實體。兩項檢查可分別啟用。</summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class ValueObjectAnalyzer : DiagnosticAnalyzer
{
    /// <summary>建立值物件分析器。各次編譯會依自己的契約和規則設定決定檢查範圍。</summary>
    public ValueObjectAnalyzer() { }

    /// <summary>列出可變狀態、持有實體及無法完成評估時可回報的診斷。</summary>
    /// <value>APDDD1018 與 APDDD1019 報告已確認的違規，無法判定的成員路徑則由 APDDD0002 說明原因。</value>
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => ImmutableArray.Create(
        RuleDescriptors.ValueObjectMutableState, RuleDescriptors.ValueObjectEntityReference, ConfigurationCoverageAnalyzer.Coverage);

    /// <summary>為具名型別註冊可並行執行的分析工作，略過工具產生的程式碼。</summary>
    /// <param name="context">Roslyn 提供的分析註冊環境，用來指定要檢查的宣告或操作。</param>
    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterSymbolAction(Analyze, SymbolKind.NamedType);
    }

    /// <summary>檢查有明確契約依據的值物件及其繼承成員。若基底類別已套用同一條規則，便略過該次重複檢查。</summary>
    private static void Analyze(SymbolAnalysisContext context)
    {
        var type = (INamedTypeSymbol)context.Symbol;
        var classifier = RoleClassifier.For(context.Compilation, context.Options);
        var match = classifier.Match(type, "value-object");
        if (!match.Matched || match.Confidence != "high") return;
        var checkMutable = classifier.IsEnabled("APDDD1018", type);
        var checkEntities = classifier.IsEnabled("APDDD1019", type);
        if (!checkMutable && !checkEntities) return;
        foreach (var member in StateMembers(type))
        {
            // The base declaration is checked once when it is a source VO in this compilation.
            var sourceBase = !SymbolEqualityComparer.Default.Equals(member.ContainingType, type)
                && member.ContainingType.Locations.Any(location => location.IsInSource)
                && classifier.Match(member.ContainingType, "value-object").Confidence == "high"
                && !ConfigurationCoverageAnalyzer.IsGenerated(member.ContainingType);
            var location = member.Locations.FirstOrDefault(candidate => candidate.IsInSource)
                ?? type.Locations.FirstOrDefault(candidate => candidate.IsInSource) ?? Location.None;
            var memberType = MemberType(member);
            var path = member.ContainingType.Name + "." + member.Name;
            if (checkMutable && !(sourceBase && classifier.IsEnabled("APDDD1018", member.ContainingType)))
            {
                var result = IsWritable(member) ? Inspection.Failed(path, "ordinary setter or non-readonly field")
                    : Inspect(memberType, path, classifier, false, new HashSet<ITypeSymbol>(SymbolEqualityComparer.Default), 0);
                Report(context, type, location, match, "APDDD1018", result);
            }
            if (checkEntities && !(sourceBase && classifier.IsEnabled("APDDD1019", member.ContainingType)))
            {
                var result = Inspect(memberType, path, classifier, true, new HashSet<ITypeSymbol>(SymbolEqualityComparer.Default), 0);
                Report(context, type, location, match, "APDDD1019", result);
            }
        }
    }

    /// <summary>在診斷中指出違規的成員路徑。若證據不足，則回報未能評估的路徑與原因。</summary>
    private static void Report(SymbolAnalysisContext context, INamedTypeSymbol owner, Location location, RoleMatch match, string id, Inspection result)
    {
        if (result.Kind == "failed")
        {
            if (id == "APDDD1018")
                DiagnosticReporting.Report(context, RuleDescriptors.ValueObjectMutableState, location, owner.Name, result.Path, result.Reason);
            else
                DiagnosticReporting.Report(context, RuleDescriptors.ValueObjectEntityReference, location, owner.Name, result.Path);
        }
        else if (result.Kind == "not-evaluated")
            context.ReportDiagnostic(ConfigurationCoverageAnalyzer.Status(location, owner.ToDisplayString(), "value-object", id,
                "not-evaluated", result.Path + ": " + result.Reason, match, scopeKind: "member"));
    }

    /// <summary>沿著宣告成員和已知容器檢查可變狀態或實體參考。遇到循環、深度上限或無法展開的型別時，保留未評估的原因。</summary>
    private static Inspection Inspect(ITypeSymbol type, string path, RoleClassifier classifier, bool entityCheck,
        HashSet<ITypeSymbol> visited, int depth)
    {
        if (entityCheck && classifier.Match(type, "entity") is { Matched: true, Confidence: "high" })
            return Inspection.Failed(path + " -> " + type.ToDisplayString(), "Entity reference");
        if (IsScalar(type)) return Inspection.Passed;
        if (depth >= 16 || !visited.Add(type)) return Inspection.Unknown(path, "cyclic type or depth limit 16");
        try
        {
            if (type is IArrayTypeSymbol array)
                return entityCheck ? Inspect(array.ElementType, path + "[]", classifier, true, visited, depth + 1)
                    : Inspection.Failed(path, "array exposes mutable elements");
            if (type is ITypeParameterSymbol) return Inspection.Unknown(path, "generic constraint does not prove complete state");
            if (type is not INamedTypeSymbol named || type.SpecialType == SpecialType.System_Object || type.TypeKind == TypeKind.Dynamic)
                return Inspection.Unknown(path, "object, dynamic or unresolved type");
            if (named.IsTupleType)
                return InspectChildren(named.TupleElements.Select(field => (field.Type, path + "." + field.Name)), classifier, entityCheck, visited, depth);
            if (named.OriginalDefinition.SpecialType == SpecialType.System_Nullable_T)
                return Inspect(named.TypeArguments[0], path + ".Value", classifier, entityCheck, visited, depth + 1);

            var container = CollectionTypeFacts.IsKnownContainer(named) ? named
                : RoleClassifier.TypeClosure(named).OfType<INamedTypeSymbol>().Where(CollectionTypeFacts.IsKnownContainer)
                    .OrderByDescending(CollectionTypeFacts.IsMutableContainer).FirstOrDefault();
            if (container is not null)
            {
                if (!entityCheck && CollectionTypeFacts.IsMutableContainer(container)) return Inspection.Failed(path, "known mutable collection " + container.Name);
                if (!entityCheck && !RoleClassifier.InNamespace(container, "System.Collections.Immutable"))
                    return Inspection.Unknown(path, "read-only collection interface does not prove backing-state immutability");
                return InspectChildren(container.TypeArguments.Select((argument, index) =>
                    (argument, path + "<" + index + ":" + argument.ToDisplayString() + ">")), classifier, entityCheck, visited, depth);
            }

            if (named.DeclaringSyntaxReferences.Length == 0 || ConfigurationCoverageAnalyzer.IsGenerated(named))
                return Inspection.Unknown(path, "unknown metadata/generated type or wrapper; generic arguments do not prove stored state");
            var unknown = Inspection.Passed;
            foreach (var member in StateMembers(named))
            {
                var childPath = path + "." + member.Name;
                if (!entityCheck && IsWritable(member)) return Inspection.Failed(childPath, "ordinary setter or non-readonly field");
                var result = Inspect(MemberType(member), childPath, classifier, entityCheck, visited, depth + 1);
                if (result.Kind == "failed") return result;
                if (result.Kind == "not-evaluated") unknown = result;
            }
            return unknown;
        }
        finally { visited.Remove(type); }
    }

    /// <summary>逐一檢查元組成員或容器的型別引數。即使部分型別無法判定，仍會繼續尋找能確認的違規。</summary>
    private static Inspection InspectChildren(IEnumerable<(ITypeSymbol Type, string Path)> children, RoleClassifier classifier,
        bool entityCheck, HashSet<ITypeSymbol> visited, int depth)
    {
        var unknown = Inspection.Passed;
        foreach (var child in children)
        {
            var result = Inspect(child.Type, child.Path, classifier, entityCheck, visited, depth + 1);
            if (result.Kind == "failed") return result;
            if (result.Kind == "not-evaluated") unknown = result;
        }
        return unknown;
    }

    /// <summary>列出型別與基底類別明確宣告的執行個體屬性和欄位，排除索引子、常數及編譯器自動產生的欄位。</summary>
    private static IEnumerable<ISymbol> StateMembers(INamedTypeSymbol type)
    {
        for (var current = type; current is not null && current.SpecialType != SpecialType.System_Object; current = current.BaseType)
        {
            foreach (var member in current.GetMembers())
            {
                if (member.IsStatic || member.IsImplicitlyDeclared) continue;
                if (member is IPropertySymbol { IsIndexer: false } || member is IFieldSymbol { IsConst: false, AssociatedSymbol: null })
                    yield return member;
            }
        }
    }

    /// <summary>取得待檢查屬性或欄位的宣告型別，作為下一層檢查的起點。</summary>
    private static ITypeSymbol MemberType(ISymbol member) => member is IPropertySymbol property ? property.Type : ((IFieldSymbol)member).Type;

    /// <summary>判斷成員在初始化後能否重新指派。私用的 set 也能改寫狀態，只有 init 的屬性和 readonly 欄位仍須另查內容。</summary>
    private static bool IsWritable(ISymbol member) => member is IPropertySymbol { SetMethod: { IsInitOnly: false } }
        || member is IFieldSymbol { IsReadOnly: false };

    /// <summary>辨識列舉、字串、數值等純量，以及已知的日期、時間和識別碼型別，這些型別不必再展開成員。</summary>
    private static bool IsScalar(ITypeSymbol type) => type.TypeKind == TypeKind.Enum
        || type.SpecialType is >= SpecialType.System_Boolean and <= SpecialType.System_Decimal
        || type.SpecialType == SpecialType.System_String
        || (type.ContainingNamespace?.ToDisplayString() == "System"
            && type.ContainingAssembly?.Identity.Name is "System.Runtime" or "System.Private.CoreLib" or "mscorlib"
            && type.Name is "Guid" or "DateTime" or "DateTimeOffset" or "TimeSpan" or "DateOnly" or "TimeOnly");

    /// <summary>記錄一條成員路徑的檢查結果，區分已完成、確認違規及無法評估三種情況。</summary>
    private sealed class Inspection
    {
        /// <summary>表示已完成此路徑的檢查且沒有找到違規，不保證執行時的物件內容不會改變。</summary>
        internal static readonly Inspection Passed = new("evaluated", "", "");
        /// <summary>用來區分檢查已完成、已確認違規或無法評估的狀態。</summary>
        internal string Kind { get; }
        /// <summary>從值物件成員到受檢型別的路徑，可包含繼承成員、集合元素及泛型引數。</summary>
        internal string Path { get; }
        /// <summary>說明何種狀態觸發規則，或在哪個條件下無法繼續評估。</summary>
        internal string Reason { get; }
        /// <summary>保存檢查狀態、成員路徑，以及形成這個判斷的原因。</summary>
        private Inspection(string kind, string path, string reason) { Kind = kind; Path = path; Reason = reason; }
        /// <summary>記下最先確認違規的成員路徑與觸發條件。</summary>
        internal static Inspection Failed(string path, string reason) => new("failed", path, reason);
        /// <summary>記下無法繼續分析的路徑和原因，避免把缺少型別資訊解讀成檢查通過。</summary>
        internal static Inspection Unknown(string path, string reason) => new("not-evaluated", path, reason);
    }
}
