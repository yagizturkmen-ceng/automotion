using System;
using System.Windows;

namespace AutoMotion.Models;

/// <summary>
/// Pencere kapatma akışı için saf kurallar. Araç kapatma düğmesinin yanına gider, kapatmayı
/// yalnızca kullanıcı onaylarsa tetikler. Bekleme süresi sık sorulmasını engeller.
/// </summary>
public static class WindowCloseRules
{
    /// <summary>
    /// Kapatma düğmesinin merkezi, pencere sağ üst köşesine göre. Windows başlık çubuğu
    /// düğmeleri DIP cinsinden yaklaşık 46x30 boyutundadır; merkez düğmenin yarısına denk gelir.
    /// </summary>
    public const double CloseButtonInsetX = 23;
    public const double CloseButtonInsetY = 15;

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
