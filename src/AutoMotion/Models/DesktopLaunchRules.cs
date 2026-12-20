using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;

namespace AutoMotion.Models;

/// <summary>Bir masaüstü öğesinin araçla açılıp açılamayacağı.</summary>
public enum LaunchKind
{
    /// <summary>Hiçbir zaman açılmaz (betikler, yorumlayıcı çalıştıran kısayollar).</summary>
    Blocked,
    /// <summary>Uygulama ya da kısayol: ilk açılışta kullanıcıya sorulur.</summary>
    NeedsConfirm,
    /// <summary>Belge, resim, klasör: sormadan açılır.</summary>
    Safe,
}

/// <summary>
/// Masaüstü simgesini araçla açma kuralları (saf mantık, test edilebilir).
/// Betikler hiçbir zaman açılmaz; uygulamalar ve kısayollar ilk seferde onay ister.
/// </summary>
public static class DesktopLaunchRules
{
    /// <summary>Simgeye varınca açılmadan önceki geri sayım (saniye).</summary>
    public const double CountdownSeconds = 3.0;

    /// <summary>Bu hızın üstünde fırlatılan araç simgenin üstüne düşse bile hedef sayılmaz.</summary>
    public const double MaxDropSpeed = 6.0;

    private static readonly HashSet<string> ScriptExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".bat", ".cmd", ".com", ".ps1", ".psm1", ".psd1", ".vbs", ".vbe", ".js", ".jse", ".wsf", ".wsh",
        ".msi", ".msp", ".scr", ".reg", ".jar", ".hta", ".cpl", ".msc", ".pif", ".inf", ".scf", ".sct",
    };

    private static readonly HashSet<string> AppExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".exe", ".lnk", ".url", ".appref-ms",
    };

    /// <summary>Kısayolun hedefi bunlardan biriyse ve argüman verilmişse açılmaz: komut çalıştırıyor demektir.</summary>
    private static readonly HashSet<string> Interpreters = new(StringComparer.OrdinalIgnoreCase)
    {
        "cmd.exe", "powershell.exe", "pwsh.exe", "wscript.exe", "cscript.exe", "mshta.exe",
        "rundll32.exe", "regsvr32.exe", "msiexec.exe", "wmic.exe", "bash.exe", "wsl.exe",
    };

    private static readonly string[] AllowedUrlSchemes = { "http", "https", "steam" };

    /// <summary>
    /// Yolu sınıflandırır. "::{" ile başlayan kabuk klasörleri (Bu bilgisayar, Geri Dönüşüm Kutusu)
    /// ve klasörler güvenlidir; klasör olup olmadığı çağıran tarafta <paramref name="isDirectory"/> ile verilir.
    /// </summary>
    public static LaunchKind Classify(string path, bool isDirectory = false)
    {
        if (string.IsNullOrWhiteSpace(path)) return LaunchKind.Blocked;
        if (IsShellFolder(path) || isDirectory) return LaunchKind.Safe;

        string ext = Path.GetExtension(path);
        if (ScriptExtensions.Contains(ext)) return LaunchKind.Blocked;
        if (AppExtensions.Contains(ext)) return LaunchKind.NeedsConfirm;
        return LaunchKind.Safe;
    }

    public static bool IsShellFolder(string path) =>
        path != null && path.StartsWith("::{", StringComparison.Ordinal);

    /// <summary>
    /// .lnk kısayolunun gösterdiği hedefe göre karar. Hedef çözülemezse (mağaza uygulaması gibi)
    /// yine onay istenir; hedef bir betikse ya da argümanlı bir yorumlayıcıysa engellenir.
    /// </summary>
    public static LaunchKind ClassifyShortcutTarget(string target, string arguments)
    {
        if (string.IsNullOrWhiteSpace(target)) return LaunchKind.NeedsConfirm;
        if (ScriptExtensions.Contains(Path.GetExtension(target))) return LaunchKind.Blocked;
        if (!string.IsNullOrWhiteSpace(arguments) && Interpreters.Contains(Path.GetFileName(target)))
            return LaunchKind.Blocked;
        return LaunchKind.NeedsConfirm;
    }

    /// <summary>İnternet kısayolunun (.url) adresi: [InternetShortcut] bölümündeki URL= satırı.</summary>
    public static string ReadInternetShortcutUrl(IEnumerable<string> lines)
    {
        if (lines == null) return null;
        bool inSection = false;
        foreach (var raw in lines)
        {
            string line = raw.Trim();
            if (line.StartsWith("[", StringComparison.Ordinal))
            {
                inSection = string.Equals(line, "[InternetShortcut]", StringComparison.OrdinalIgnoreCase);
                continue;
            }
            if (inSection && line.StartsWith("URL=", StringComparison.OrdinalIgnoreCase))
                return line.Substring(4).Trim();
        }
        return null;
    }

    /// <summary>.url kısayolu yalnızca web ve Steam adreslerini açabilir (file:// gibi adresler engellenir).</summary>
    public static bool IsAllowedUrl(string url)
    {
        if (string.IsNullOrWhiteSpace(url)) return false;
        int colon = url.IndexOf(':');
        if (colon <= 0) return false;
        string scheme = url.Substring(0, colon);
        return AllowedUrlSchemes.Any(s => string.Equals(s, scheme, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>Geri sayımda gösterilecek tam saniye (3, 2, 1); süre dolunca 0.</summary>
    public static int CountdownLeft(double elapsedSeconds, double totalSeconds = CountdownSeconds)
    {
        double left = totalSeconds - Math.Max(0, elapsedSeconds);
        return left <= 0 ? 0 : (int)Math.Ceiling(left - 1e-9);
    }

    /// <summary>
    /// Korna modunda kornanın çalacağı anlar: geri sayımın başı ve ortası. İlk adımda
    /// <paramref name="previousElapsed"/> negatif verilir ki baştaki korna da yakalansın.
    /// </summary>
    public static bool IsHornMoment(double previousElapsed, double elapsed, double totalSeconds = CountdownSeconds)
    {
        foreach (double at in new[] { 0.0, totalSeconds / 2 })
        {
            if (previousElapsed < at && elapsed >= at) return true;
        }
        return false;
    }

    /// <summary>Noktanın üstünde olduğu simgenin sırası; birkaç piksellik pay bırakılır. Yoksa -1.</summary>
    public static int FindIconAt(IReadOnlyList<Rect> icons, Point point, double padding = 4)
    {
        if (icons == null) return -1;
        for (int i = 0; i < icons.Count; i++)
        {
            var r = icons[i];
            if (r.IsEmpty) continue;
            var grown = new Rect(r.X - padding, r.Y - padding, r.Width + 2 * padding, r.Height + 2 * padding);
            if (grown.Contains(point)) return i;
        }
        return -1;
    }

    /// <summary>Aynı adlı birkaç adaydan konuma en yakın olanın sırası; aday yoksa -1.</summary>
    public static int Nearest(IReadOnlyList<Point> candidates, Point target)
    {
        if (candidates == null || candidates.Count == 0) return -1;
        int best = 0;
        double bestDist = double.MaxValue;
        for (int i = 0; i < candidates.Count; i++)
        {
            double dx = candidates[i].X - target.X, dy = candidates[i].Y - target.Y;
            double d = dx * dx + dy * dy;
            if (d < bestDist) { bestDist = d; best = i; }
        }
        return best;
    }

    /// <summary>
    /// Yedek yol: simge adını masaüstü klasörlerindeki dosyalarla eşler. Gezgin uzantıyı gizleyebilir;
    /// kısayolların uzantısı hep gizlidir. Eşleşme yoksa ya da birden fazlaysa (karışabilir) null döner.
    /// </summary>
    public static string MatchByName(string displayName, IEnumerable<string> desktopEntries)
    {
        if (string.IsNullOrWhiteSpace(displayName) || desktopEntries == null) return null;
        var entries = desktopEntries.ToList();

        var exact = entries.Where(p => string.Equals(Path.GetFileName(p), displayName, StringComparison.OrdinalIgnoreCase)).ToList();
        if (exact.Count == 1) return exact[0];
        if (exact.Count > 1) return null;

        var stem = entries.Where(p => string.Equals(Path.GetFileNameWithoutExtension(p), displayName, StringComparison.OrdinalIgnoreCase)).ToList();
        return stem.Count == 1 ? stem[0] : null;
    }

    /// <summary>Onay listesinde mi (yol büyük/küçük harf duyarsız karşılaştırılır).</summary>
    public static bool IsApproved(IEnumerable<string> approved, string path) =>
        approved != null && path != null && approved.Any(a => string.Equals(a, path, StringComparison.OrdinalIgnoreCase));
}
