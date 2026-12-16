using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace AutoMotion.Models;

/// <summary>
/// Masaüstü şakaları: aracın ara sıra ekrana not ya da görsel taşıyıp bırakması (saf mantık, testli).
/// Klasördeki dosyalar yalnızca okunur; hiçbir dosya taşınmaz, değiştirilmez, silinmez.
/// </summary>
public static class DesktopPrankRules
{
    public const int BuiltInNoteCount = 6;
    public const long MaxImageBytes = 8L * 1024 * 1024;
    public const int MaxImagesScanned = 200;
    public static readonly TimeSpan MinDelay = TimeSpan.FromMinutes(4);
    public static readonly TimeSpan MaxDelay = TimeSpan.FromMinutes(9);
    public static readonly TimeSpan NoteLifetime = TimeSpan.FromSeconds(20);

    private static readonly string[] ImageExtensions = { ".png", ".jpg", ".jpeg", ".bmp", ".gif" };

    /// <summary>Bir sonraki şakaya kadar beklenecek süre; random01 [0,1] aralığında.</summary>
    public static TimeSpan NextDelay(double random01)
    {
        double t = Math.Clamp(random01, 0, 1);
        return MinDelay + TimeSpan.FromTicks((long)((MaxDelay - MinDelay).Ticks * t));
    }

    /// <summary>Desteklenen uzantıda ve makul boyutta bir görsel mi?</summary>
    public static bool IsSupportedImage(string path, long sizeBytes)
    {
        if (sizeBytes <= 0 || sizeBytes > MaxImageBytes || string.IsNullOrEmpty(path)) return false;
        string ext = Path.GetExtension(path);
        return ImageExtensions.Any(e => string.Equals(e, ext, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>Klasörün yalnız üst düzeyindeki görselleri listeler (gizli/sistem dosyaları hariç).</summary>
    public static IReadOnlyList<string> FindImages(string folder)
    {
        var result = new List<string>();
        if (string.IsNullOrWhiteSpace(folder)) return result;
        try
        {
            var options = new EnumerationOptions
            {
                IgnoreInaccessible = true,
                RecurseSubdirectories = false,
                AttributesToSkip = FileAttributes.Hidden | FileAttributes.System
            };
            foreach (var file in new DirectoryInfo(folder).EnumerateFiles("*", options))
            {
                if (IsSupportedImage(file.FullName, file.Length)) result.Add(file.FullName);
                if (result.Count >= MaxImagesScanned) break;
            }
        }
        catch (Exception)
        {
            // Klasör silinmiş ya da erişilemiyorsa yerleşik notlarla devam edilir.
        }
        return result;
    }

    /// <summary>Notun bırakılacağı sol kenar; ekran kenarlarından pay bırakır.</summary>
    public static double DropX(double canvasWidth, double itemWidth, double random01)
    {
        const double margin = 40;
        double max = canvasWidth - itemWidth - margin;
        if (max <= margin) return Math.Max(0, (canvasWidth - itemWidth) / 2);
        return margin + (max - margin) * Math.Clamp(random01, 0, 1);
    }
}
