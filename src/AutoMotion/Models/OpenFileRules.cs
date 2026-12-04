using System;
using System.IO;
using System.Windows;

namespace AutoMotion.Models;

/// <summary>
/// Pet'in dosya açma kuralları. Kullanıcının seçtiği dosyalar açılır; ama çalıştırılabilir
/// dosyalar (exe, script, kısayol vb.) hiçbir zaman açılmaz: pet bir programı yanlışlıkla
/// çalıştırmamalı.
/// </summary>
public static class OpenFileRules
{
    private static readonly string[] BlockedExtensions =
    {
        ".exe", ".bat", ".cmd", ".com", ".ps1", ".vbs", ".js", ".jse", ".wsf", ".msi",
        ".scr", ".lnk", ".reg", ".jar", ".hta", ".cpl", ".msc", ".url"
    };

    /// <summary>
    /// Windows bilinen uzantıları ikon adında gizleyebilir ("rapor.docx" yerine "rapor"),
    /// bu yüzden hem tam dosya adı hem de uzantısız hali kabul edilir.
    /// </summary>
    public static bool MatchesIconName(string iconName, string fileName)
    {
        if (string.IsNullOrEmpty(iconName) || string.IsNullOrEmpty(fileName)) return false;
        if (string.Equals(iconName, fileName, StringComparison.OrdinalIgnoreCase)) return true;
        string withoutExt = Path.GetFileNameWithoutExtension(fileName);
        return string.Equals(iconName, withoutExt, StringComparison.OrdinalIgnoreCase);
    }

    public static bool IsSafeToOpen(string path)
    {
        if (string.IsNullOrWhiteSpace(path)) return false;
        string ext = Path.GetExtension(path);
        foreach (var blocked in BlockedExtensions)
        {
            if (string.Equals(ext, blocked, StringComparison.OrdinalIgnoreCase)) return false;
        }
        return true;
    }

    /// <summary>Aracın ikonun hemen üstünde durması için hedef nokta (pencere-yerel koordinat).</summary>
    public static Point DriveTarget(DesktopIcon icon, double windowLeft, double windowTop, double halfHeight)
    {
        double centerX = icon.Bounds.Left - windowLeft + icon.Bounds.Width / 2;
        double topY = icon.Bounds.Top - windowTop;
        return new Point(centerX, topY - halfHeight - 6);
    }
}
