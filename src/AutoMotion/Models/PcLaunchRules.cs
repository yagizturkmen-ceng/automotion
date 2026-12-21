using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace AutoMotion.Models;

/// <summary>Kullanıcının kaydettiği hızlı eylem: bir uygulama kısayolu, klasör ya da web adresi.</summary>
public sealed class PcQuickAction
{
    public string Name { get; set; } = "";
    public string Target { get; set; } = "";
}

/// <summary>
/// Uygulama başlatmanın saf kuralları. Yalnızca kısayollar (.lnk, .url, .appref-ms), .exe dosyaları,
/// klasörler ve http/https adresleri açılır; komut satırı ya da argüman hiçbir zaman çalıştırılmaz.
/// </summary>
public static class PcLaunchRules
{
    public static readonly string[] AllowedExtensions = { ".lnk", ".url", ".appref-ms", ".exe" };
    public const int MaxQuickActions = 12;

    public static bool IsWebUrl(string text) =>
        Uri.TryCreate((text ?? "").Trim(), UriKind.Absolute, out var uri)
        && (uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp);

    /// <summary>Hedefin biçimi uygun mu? (Dosyanın var olup olmadığına çağıran bakar.)</summary>
    public static bool IsAllowedTarget(string target, Func<string, bool> isDirectory = null)
    {
        string t = (target ?? "").Trim();
        if (t.Length == 0) return false;
        if (IsWebUrl(t)) return true;
        if (!Path.IsPathRooted(t) || t.IndexOfAny(Path.GetInvalidPathChars()) >= 0) return false;
        if (isDirectory != null && isDirectory(t)) return true;
        string ext = Path.GetExtension(t).ToLowerInvariant();
        return AllowedExtensions.Contains(ext);
    }

    /// <summary>Yazılanı tarayıcıda açılacak adrese çevirir: adres ise kendisi, değilse arama.</summary>
    public static string SearchUrl(string query)
    {
        string q = (query ?? "").Trim();
        if (q.Length == 0) return "";
        if (IsWebUrl(q)) return q;
        return "https://www.google.com/search?q=" + Uri.EscapeDataString(q);
    }

    /// <summary>Başlat menüsü kısayolunun gösterilecek adı; kaldırma ve yardım kısayolları elenir.</summary>
    public static bool IsListedShortcut(string fileName)
    {
        string n = Path.GetFileNameWithoutExtension(fileName ?? "").ToLowerInvariant();
        if (n.Length == 0) return false;
        string[] skip = { "uninstall", "kaldır", "deinstall", "readme", "help", "yardım", "license", "lisans" };
        return !skip.Any(n.Contains);
    }

    /// <summary>Boş, yinelenen ve uygun olmayan hızlı eylemleri atar, sayıyı sınırlar.</summary>
    public static List<PcQuickAction> Clean(IEnumerable<PcQuickAction> actions, Func<string, bool> isDirectory = null)
    {
        var result = new List<PcQuickAction>();
        foreach (var a in actions ?? Enumerable.Empty<PcQuickAction>())
        {
            if (a == null || string.IsNullOrWhiteSpace(a.Name) || !IsAllowedTarget(a.Target, isDirectory)) continue;
            if (result.Any(r => string.Equals(r.Target, a.Target.Trim(), StringComparison.OrdinalIgnoreCase))) continue;
            result.Add(new PcQuickAction { Name = a.Name.Trim(), Target = a.Target.Trim() });
            if (result.Count >= MaxQuickActions) break;
        }
        return result;
    }
}
