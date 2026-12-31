using System.Linq;
using System.Reflection;

namespace ArchPrecept.Analyzers.Core;

/// <summary>讓分析器回報的說明連結指向建置組件時的原始碼版本，避免使用者讀到其他版本的規則。</summary>
internal static class DocumentationLinks
{
    /// <summary>建置此分析器時使用的原始碼提交識別碼，供同一版本的所有診斷說明連結共用。</summary>
    internal static readonly string SourceRevision = GetSourceRevision();

    /// <summary>從組件資訊版本的最後一段取得前 40 個小寫十六進位字元。格式不符時以 unversioned 標明缺少可用版本。</summary>
    private static string GetSourceRevision()
    {
        var version = typeof(DocumentationLinks).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
        var revision = version?.Split('+').LastOrDefault();
        return revision is { Length: >= 40 } && revision.Take(40).All(character =>
            character is >= '0' and <= '9' or >= 'a' and <= 'f') ? revision.Substring(0, 40) : "unversioned";
    }

    /// <summary>以組件記錄的提交識別碼與文件相對路徑組成 GitHub 連結，供編譯器顯示診斷說明。</summary>
    internal static string For(string document) =>
        "https://github.com/YuChia-Wei/ArchPrecept/blob/" + SourceRevision + "/" + document;
}
