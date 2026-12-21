using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace AutoMotion.Models;

/// <summary>Araçla yapılan dosya işleri: taşı, kopyala, Geri Dönüşüm Kutusu'na at.</summary>
public enum PcFileOp { Move, Copy, Recycle }

/// <summary>
/// Dosya işlerinin saf kuralları. Her iş önce kullanıcıya sorulur; üzerine yazma yoktur (ad çakışırsa
/// "ad (2)" verilir), kalıcı silme yoktur (yalnızca yerel diskte Geri Dönüşüm Kutusu).
/// </summary>
public static class PcFileRules
{
    /// <summary>Hedef klasörde boş bir ad: "rapor.pdf" doluysa "rapor (2).pdf", "rapor (3).pdf" ...</summary>
    public static string UniqueName(string directory, string fileName, Func<string, bool> exists)
    {
        string candidate = Path.Combine(directory, fileName);
        if (!exists(candidate)) return candidate;
        string stem = Path.GetFileNameWithoutExtension(fileName);
        string ext = Path.GetExtension(fileName);
        for (int i = 2; i < 1000; i++)
        {
            candidate = Path.Combine(directory, $"{stem} ({i}){ext}");
            if (!exists(candidate)) return candidate;
        }
        return null;
    }

    public static bool IsUnder(string path, string root)
    {
        if (string.IsNullOrWhiteSpace(path) || string.IsNullOrWhiteSpace(root)) return false;
        string p = Path.GetFullPath(path).TrimEnd('\\', '/') + "\\";
        string r = Path.GetFullPath(root).TrimEnd('\\', '/') + "\\";
        return p.StartsWith(r, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Kaynak yalnızca masaüstündeki bir öğe olabilir (kullanıcının ya da ortak masaüstü).</summary>
    public static bool IsAllowedSource(string path, IEnumerable<string> desktopRoots) =>
        !string.IsNullOrWhiteSpace(path)
        && (desktopRoots ?? Enumerable.Empty<string>()).Any(root =>
            IsUnder(path, root) && !string.Equals(Path.GetFullPath(path).TrimEnd('\\'), Path.GetFullPath(root).TrimEnd('\\'), StringComparison.OrdinalIgnoreCase));

    /// <summary>Hedef sistem klasörlerinden biri ya da bir sürücünün kökü olamaz.</summary>
    public static bool IsAllowedDestination(string directory, IEnumerable<string> forbiddenRoots)
    {
        if (string.IsNullOrWhiteSpace(directory) || directory.StartsWith(@"\\", StringComparison.Ordinal)) return false;
        string full = Path.GetFullPath(directory).TrimEnd('\\');
        if (Path.GetPathRoot(full)?.TrimEnd('\\').Equals(full, StringComparison.OrdinalIgnoreCase) == true) return false;
        return !(forbiddenRoots ?? Enumerable.Empty<string>()).Where(r => !string.IsNullOrWhiteSpace(r)).Any(r => IsUnder(full, r));
    }

    /// <summary>Geri Dönüşüm Kutusu yalnız yerel sabit diskte güvenilir; ağ ve çıkarılabilir sürücüde kalıcı silinir.</summary>
    public static bool CanRecycle(string path, bool isFixedDrive) =>
        !string.IsNullOrWhiteSpace(path) && !path.StartsWith(@"\\", StringComparison.Ordinal) && isFixedDrive;
}
