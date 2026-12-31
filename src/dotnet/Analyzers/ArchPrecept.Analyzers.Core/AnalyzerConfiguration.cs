using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using System.Xml;
using System.Xml.Linq;
using System.Xml.Schema;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace ArchPrecept.Analyzers.Core;

/// <summary>保存本次編譯合併後的角色、規則與範圍設定。設定有誤時停用產品規則，讓設定診斷報告原因。</summary>
internal sealed class AnalyzerConfiguration
{
    /// <summary>識別透過 AdditionalFiles 傳入的共用設定檔。這一層會先於專案設定載入。</summary>
    private const string RepositoryFileName = "archprecept.repository.xml";
    /// <summary>識別透過 AdditionalFiles 傳入的專案設定檔。只有這一層可以指定專案所在的架構層。</summary>
    private const string ProjectFileName = "archprecept.project.xml";

    /// <summary>列出分析器接受的架構角色名稱，供設定檔驗證和角色統計使用。</summary>
    internal static readonly ImmutableHashSet<string> Roles = ImmutableHashSet.Create(StringComparer.Ordinal,
        "aggregate", "entity", "value-object", "aggregate-repository", "query-repository", "repository",
        "compatibility-repository", "generic-repository", "use-case", "handler", "dispatch-handler", "controller",
        "mapper", "projection", "event-sourced-aggregate", "command", "query", "domain-service",
        "domain-event-dispatcher", "integration-event-publisher", "outbox-port", "query-service", "service-locator",
        "bus", "transport", "db-context", "db-set", "grpc-service", "background-service");
    /// <summary>列出設定檔可選用的規則組名稱，用來找出拼錯或尚未支援的規則組。</summary>
    internal static readonly ImmutableHashSet<string> ProfileNames = ImmutableHashSet.Create(StringComparer.Ordinal,
        "legacy", "core", "web-api", "messaging", "event-sourcing", "framework", "ddd", "adapters", "delivery");

    /// <summary>本次編譯選用的規則組。未指定時使用 legacy，專案另行指定時會取代共用設定中的整組選擇。</summary>
    internal ImmutableHashSet<string> Profiles { get; private set; } = ImmutableHashSet.Create("legacy");
    /// <summary>是否使用預設的型別命名慣例推測角色。關閉後，明確指定的命名條件和契約仍可生效。</summary>
    internal bool NamingConventions { get; private set; } = true;
    /// <summary>編譯器是否傳入任一層的設定檔。即使內容無效，仍須回報組件的評估狀態。</summary>
    internal bool HasConfigurationFile { get; private set; }
    /// <summary>編譯器是否收到有效的測試專案標記。這項判定只讓新實體的初始化器檢查略過該次編譯。</summary>
    internal bool IsTestProject { get; private set; }
    /// <summary>專案宣告的架構層。未指定時保留空值，不會根據專案名稱推測。</summary>
    internal string? Layer { get; private set; }
    /// <summary>依角色整理明確指定的契約，允許同一角色對應多個型別定義。</summary>
    internal Dictionary<string, ImmutableArray<ContractMapping>> Mappings { get; } = new(StringComparer.Ordinal);
    /// <summary>各角色明確指定的命名條件。若某個角色已有條件，便不再使用該角色的預設命名慣例。</summary>
    internal Dictionary<string, NamingConvention> Conventions { get; } = new(StringComparer.Ordinal);
    /// <summary>依完整型別名稱記錄要求追蹤的角色。此清單只指定報告範圍，不會替型別指派角色。</summary>
    internal Dictionary<string, string> Expected { get; } = new(StringComparer.Ordinal);
    /// <summary>依診斷編號保存個別規則的啟用狀態和嚴重性，未指定的項目由原有設定決定。</summary>
    internal Dictionary<string, RuleSetting> Rules { get; } = new(StringComparer.Ordinal);
    /// <summary>以控制器完整型別名稱與組件名稱識別純查詢選擇，讓專案可以撤回共用設定中的例外。</summary>
    internal Dictionary<string, PureQuerySelection> PureQueries { get; } = new(StringComparer.Ordinal);
    /// <summary>收集設定格式、角色和契約解析錯誤。只要有錯誤，就不執行產品規則。</summary>
    internal List<string> Errors { get; } = new();

    /// <summary>先讀取編譯器收到的 archprecept.repository.xml，再讀取 archprecept.project.xml。同一層有多個同名檔案時，記錄錯誤並跳過該層。</summary>
    internal static AnalyzerConfiguration Load(AnalyzerOptions options)
    {
        var globalOptions = options.AnalyzerConfigOptionsProvider.GlobalOptions;
        var result = new AnalyzerConfiguration
        {
            IsTestProject = IsTrue(globalOptions, "build_property.IsTestProject")
                || IsTrue(globalOptions, "build_property.IsTestingPlatformApplication")
        };
        foreach (var name in new[] { RepositoryFileName, ProjectFileName })
        {
            var files = options.AdditionalFiles.Where(file =>
                string.Equals(Path.GetFileName(file.Path), name, StringComparison.OrdinalIgnoreCase)).ToArray();
            if (files.Length == 0) continue;
            result.HasConfigurationFile = true;
            if (files.Length > 1)
            {
                result.Errors.Add($"{name}: expected one AdditionalFile, found {files.Length}.");
                continue;
            }
            var content = files[0].GetText();
            if (content is null)
                result.Errors.Add($"{name}: cannot read AdditionalFile.");
            else
                result.Merge(content.ToString(), name);
        }
        return result;
    }

    /// <summary>檢查編譯器收到的指定建置屬性是否能解析為布林值 true。缺少屬性或值無效時回傳 false。</summary>
    private static bool IsTrue(AnalyzerConfigOptions options, string key) =>
        options.TryGetValue(key, out var value) && bool.TryParse(value, out var enabled) && enabled;

    /// <summary>依結構描述、角色與規則目錄驗證整份檔案，通過後才合併。專案重新指定某個角色時，會取代該角色原有的整組契約。</summary>
    private void Merge(string text, string source)
    {
        try
        {
            using var reader = XmlReader.Create(new StringReader(text), new XmlReaderSettings
            {
                DtdProcessing = DtdProcessing.Prohibit,
                XmlResolver = null,
                MaxCharactersInDocument = 262144
            });
            var document = XDocument.Load(reader);
            var schema = new XmlSchemaSet { XmlResolver = null };
            using var stream = typeof(AnalyzerConfiguration).Assembly.GetManifestResourceStream("ArchPrecept.configuration.xsd");
            using var schemaReader = XmlReader.Create(stream!);
            schema.Add(null, schemaReader);
            var errors = new List<string>();
            document.Validate(schema, (_, args) => errors.Add(args.Message));
            var root = document.Root!;
            var layer = (string?)root.Attribute("layer");
            if (layer is not null && source == RepositoryFileName)
                errors.Add($"layer is only allowed in {ProjectFileName}.");
            if (errors.Count != 0)
            {
                Errors.AddRange(errors.Select(error => $"{source}: {error}"));
                return;
            }
            var profiles = root.Attribute("profiles")?.Value;
            var selected = profiles?.Split(',').Select(value => value.Trim()).ToImmutableHashSet(StringComparer.Ordinal);
            if (selected is not null && selected.Any(profile => !ProfileNames.Contains(profile)))
                errors.Add("profiles: use " + string.Join(", ", ProfileNames.OrderBy(profile => profile, StringComparer.Ordinal)) + ".");
            foreach (var group in root.Elements().GroupBy(element => (
                         Kind: element.Name.LocalName,
                         Key: (string?)(element.Attribute("name") ?? element.Attribute("type") ?? element.Attribute("role") ?? element.Attribute("id")),
                         Metadata: (string?)element.Attribute("metadataName"),
                         Assembly: (string?)element.Attribute("assembly"))))
            {
                if (group.Count() < 2) continue;
                var key = group.Key;
                var contract = key.Assembly is null ? "" : $" {key.Metadata ?? key.Key} in assembly {key.Assembly}";
                errors.Add($"Duplicate entry {key.Kind}:{key.Key}{contract}.");
            }
            foreach (var element in root.Elements())
            {
                var role = (string?)(element.Attribute("name") ?? element.Attribute("role"));
                if (role is not null && !Roles.Contains(role)) errors.Add($"Unknown role '{role}'.");
                if (element.Name == "Rule" && !RuleCatalog.Contains((string)element.Attribute("id")!))
                    errors.Add($"Unknown rule '{element.Attribute("id")!.Value}'.");
                if (element.Name == "Convention" && element.Attribute("suffix") is null && element.Attribute("namespace") is null)
                    errors.Add("Convention requires suffix or namespace.");
            }
            if (errors.Count != 0)
            {
                Errors.AddRange(errors.Select(error => $"{source}: {error}"));
                return;
            }
            if (selected is not null) Profiles = selected;
            if (root.Attribute("namingConventions") is { } naming) NamingConventions = (bool)naming;
            if (layer is not null) Layer = layer;
            // A project replaces the repository's entire set for each role it declares.
            foreach (var group in root.Elements("Role").GroupBy(element => (string)element.Attribute("name")!))
                Mappings[group.Key] = group.Select(element => new ContractMapping(
                    (string)element.Attribute("metadataName")!, (string)element.Attribute("assembly")!)).ToImmutableArray();
            foreach (var element in root.Elements())
            {
                switch (element.Name.LocalName)
                {
                    case "Convention":
                        Conventions[(string)element.Attribute("role")!] = new NamingConvention(
                            (string?)element.Attribute("suffix"), (string?)element.Attribute("namespace"));
                        break;
                    case "Expected":
                        Expected[(string)element.Attribute("type")!] = (string)element.Attribute("role")!;
                        break;
                    case "PureQuery":
                        var selection = new PureQuerySelection((string)element.Attribute("type")!,
                            (string)element.Attribute("assembly")!, (bool)element.Attribute("enabled")!);
                        PureQueries[selection.MetadataName + "," + selection.AssemblyName] = selection;
                        break;
                    case "Rule":
                        var id = (string)element.Attribute("id")!;
                        Rules.TryGetValue(id, out var existing);
                        Rules[id] = new RuleSetting(
                            element.Attribute("enabled") is { } enabled ? (bool?)enabled : existing?.Enabled,
                            (string?)element.Attribute("severity") ?? existing?.Severity);
                        break;
                }
            }
        }
        catch (Exception error) when (error is XmlException or XmlSchemaException or InvalidOperationException)
        {
            Errors.Add($"{source}: {error.Message}");
        }
    }

    /// <summary>判斷規則是否啟用。設定錯誤或嚴重性為 none 時一律停用，其餘先看個別設定，再看官方契約或規則組。</summary>
    internal bool IsEnabled(string id, bool officialContract = false)
    {
        if (Errors.Count != 0 || Severity(id) == "none") return false;
        if (Rules.TryGetValue(id, out var setting) && setting.Enabled.HasValue) return setting.Enabled.Value;
        return officialContract || RuleCatalog.GetProfiles(id).Any(Profiles.Contains);
    }

    /// <summary>讀取個別規則在 XML 中指定的嚴重性。未指定時回傳 null，編譯器仍可套用自己的診斷設定。</summary>
    internal string? Severity(string id) => Rules.TryGetValue(id, out var setting) ? setting.Severity : null;
}

/// <summary>記錄指定控制器是否選用純查詢例外。選擇適用於整個型別，不會自動延伸到衍生控制器。</summary>
internal sealed class PureQuerySelection
{
    /// <summary>指定控制器的完整中繼資料名稱。例外只適用於解析出的控制器本身。</summary>
    internal string MetadataName { get; }
    /// <summary>指定控制器所在的組件名稱，避免同名控制器共用例外。</summary>
    internal string AssemblyName { get; }
    /// <summary>是否允許指定控制器使用通過純查詢檢查的相依型別。停用時撤回同一控制器原有的選擇。</summary>
    internal bool Enabled { get; }
    /// <summary>以型別的中繼資料名稱和組件名稱識別控制器，並記錄是否啟用例外。</summary>
    internal PureQuerySelection(string metadataName, string assemblyName, bool enabled)
    { MetadataName = metadataName; AssemblyName = assemblyName; Enabled = enabled; }
}

/// <summary>以型別的中繼資料名稱和組件名稱指定角色所對應的契約，避免不同組件的同名型別混淆。</summary>
internal sealed class ContractMapping
{
    /// <summary>角色所對應的完整型別名稱。泛型契約使用含型別參數個數的中繼資料名稱。</summary>
    internal string MetadataName { get; }
    /// <summary>契約定義所在的組件名稱，供分類器與完整型別名稱一起比對。</summary>
    internal string AssemblyName { get; }
    /// <summary>保留設定檔指定的型別與組件名稱，供角色分類器在編譯時解析。</summary>
    internal ContractMapping(string metadataName, string assemblyName)
    { MetadataName = metadataName; AssemblyName = assemblyName; }
}

/// <summary>指定用來辨識角色的型別名稱尾碼與命名空間。兩者都有設定時必須同時符合。</summary>
internal sealed class NamingConvention
{
    /// <summary>角色要求的型別名稱尾碼。未指定時只檢查已設定的命名空間。</summary>
    internal string? Suffix { get; }
    /// <summary>角色要求的命名空間，包含其子命名空間。未指定時只檢查已設定的尾碼。</summary>
    internal string? Namespace { get; }
    /// <summary>保存呼叫端提供的名稱條件，未指定的條件不參與比對。</summary>
    internal NamingConvention(string? suffix, string? @namespace) { Suffix = suffix; Namespace = @namespace; }
}

/// <summary>記錄單一診斷規則的啟用狀態與嚴重性。兩項設定可以分別覆寫。</summary>
internal sealed class RuleSetting
{
    /// <summary>是否明確啟用或停用這條規則。未指定時依規則組和官方契約判斷。</summary>
    internal bool? Enabled { get; }
    /// <summary>合併後的規則嚴重性。未指定時沿用診斷預設值，指定 none 時停用規則。</summary>
    internal string? Severity { get; }
    /// <summary>保存合併後的啟用狀態與嚴重性，以 null 表示該項沒有明確設定。</summary>
    internal RuleSetting(bool? enabled, string? severity) { Enabled = enabled; Severity = severity; }
}
