using System.Windows;

namespace AutoMotion.Models;

/// <summary>
/// Pet'in dosya açma kuralları. Neyin sormadan açılabileceğine <see cref="DesktopLaunchRules"/> karar verir:
/// belgeler ve klasörler sormadan, uygulamalar onayla açılır, betikler hiç açılmaz.
/// </summary>
public static class OpenFileRules
{
    /// <summary>Sormadan açılabilir mi (uygulama ve betik değil).</summary>
    public static bool IsSafeToOpen(string path) =>
        DesktopLaunchRules.Classify(path) == LaunchKind.Safe;

    /// <summary>
    /// Aracın ikonun hemen üstünde durması için hedef nokta. İkon dikdörtgeni pencere-yerel DIP
    /// olarak verilir (bkz. DesktopIconRules.ToLocal); ham ekran pikseli verilince ekran ölçeği
    /// %100 değilken araç yanlış yere gidiyordu.
    /// </summary>
    public static Point DriveTarget(Rect localIcon, double halfHeight)
    {
        double centerX = localIcon.Left + localIcon.Width / 2;
        return new Point(centerX, localIcon.Top - halfHeight - 6);
    }
}
