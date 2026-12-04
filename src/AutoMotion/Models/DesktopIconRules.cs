using System.Collections.Generic;
using System.Windows;

namespace AutoMotion.Models;

/// <summary>
/// Masaüstü ikonlarının üzerinden geçmeme kuralı (saf mantık, test edilebilir).
/// Araç merkezi ve yarı genişlik/yükseklik ikon dikdörtgeniyle çakışıyorsa "üstünden geçiyor" sayılır.
/// </summary>
/// <summary>Masaüstündeki bir ikon: adı (dosya adı) ve ekran koordinatlarında dikdörtgeni.</summary>
public readonly record struct DesktopIcon(string Name, Rect Bounds);

public static class DesktopIconRules
{
    public static bool Overlaps(Rect icon, double x, double y, double halfWidth, double halfHeight)
    {
        return x + halfWidth > icon.Left && x - halfWidth < icon.Right
            && y + halfHeight > icon.Top && y - halfHeight < icon.Bottom;
    }

    public static bool OverlapsAny(IReadOnlyList<Rect> icons, double x, double y, double halfWidth, double halfHeight)
    {
        if (icons == null) return false;
        for (int i = 0; i < icons.Count; i++)
        {
            if (Overlaps(icons[i], x, y, halfWidth, halfHeight)) return true;
        }
        return false;
    }
}
