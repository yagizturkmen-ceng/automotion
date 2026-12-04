using System;
using System.Windows;

namespace AutoMotion.Models;

/// <summary>
/// Pencere kapatma akışı için saf kurallar. Araç kapatma düğmesinin yanına gider, kapatmayı
/// yalnızca kullanıcı onaylarsa tetikler. Bekleme süresi sık sorulmasını engeller.
/// </summary>
public static class WindowCloseRules
{
    /// <summary>Kapatma düğmesinin pencere sağ üst köşesine göre yaklaşık yeri.</summary>
    public const double CloseButtonInsetX = 22;
    public const double CloseButtonInsetY = 12;

    public const double ArrivalPx = 40;
    public const double PickChancePerTick = 0.03;
    public static readonly TimeSpan Cooldown = TimeSpan.FromMinutes(10);

    public static Point CloseButtonPoint(DesktopWindowRect window)
    {
        return new Point(window.Right - CloseButtonInsetX, window.Top + CloseButtonInsetY);
    }

    public static bool Arrived(double x, double y, Point target)
    {
        return Math.Abs(x - target.X) <= ArrivalPx && Math.Abs(y - target.Y) <= ArrivalPx;
    }

    public static bool CanAsk(DateTime lastAskUtc, DateTime nowUtc)
    {
        return lastAskUtc == DateTime.MinValue || nowUtc - lastAskUtc >= Cooldown;
    }
}
