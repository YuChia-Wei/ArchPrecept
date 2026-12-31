using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Xml.Linq;
using Microsoft.CodeAnalysis;

namespace ArchPrecept.Analyzers.Core;

/// <summary>從組件內嵌的規則目錄讀取適用角色與規則組，並建立編譯器使用的診斷描述。</summary>
internal static class RuleCatalog
{
    /// <summary>依完整診斷編號索引內嵌的規則資料，供各分析器共用同一份規則定義。</summary>
    private static readonly ImmutableDictionary<string, XElement> Rules = Load("ArchPrecept.catalog.xml", "Rule");
    /// <summary>依診斷編號索引 .NET 訊息與實作範圍。</summary>
    private static readonly ImmutableDictionary<string, XElement> Bindings = Load("ArchPrecept.dotnet.bindings.xml", "Binding");

    /// <summary>以完整的診斷編號為索引載入內嵌的規則目錄，執行時不需要另外讀取檔案。</summary>
    private static ImmutableDictionary<string, XElement> Load(string resource, string element)
    {
        using var stream = typeof(RuleCatalog).Assembly.GetManifestResourceStream(resource);
        return XDocument.Load(stream!).Root!.Elements(element)
            .ToImmutableDictionary(rule => (string)rule.Attribute("diagnostic")!, StringComparer.Ordinal);
    }

    /// <summary>檢查此 .NET 分析器是否有對應的規則實作。設定錯誤與評估範圍另由專用分析器處理。</summary>
    internal static bool Contains(string id) => Bindings.ContainsKey(id);
    /// <summary>列出 .NET 支援的診斷編號，供設定驗證及規則選擇使用。</summary>
    internal static IEnumerable<string> Ids => Bindings.Keys;
    /// <summary>以診斷編號及 XML 屬性名稱讀取已登錄的規則資料。</summary>
    internal static string Value(string id, string key) => (string)Rules[id].Attribute(key)!;
    /// <summary>列出包含指定規則的規則組，供分析器比對目前的設定。</summary>
    internal static string[] GetProfiles(string id) => Value(id, "profiles").Split(',');
    /// <summary>列出指定規則檢查的架構角色，供分析器判斷適用範圍。</summary>
    internal static string[] GetRoles(string id) => Value(id, "roles").Split(',');
    /// <summary>依規則目錄建立診斷的標題、訊息格式、預設嚴重性與對應版本的說明連結。</summary>
    internal static DiagnosticDescriptor Descriptor(string id) => new(
        id, Value(id, "title"), (string)Bindings[id].Attribute("message")!, DiagnosticCategories.Architecture,
        (DiagnosticSeverity)Enum.Parse(typeof(DiagnosticSeverity), Value(id, "severity")), true,
        (string?)Bindings[id].Attribute("description") ?? Value(id, "description"), DocumentationLinks.For(Value(id, "document")));
}
