using System;

namespace AutoMotion.Models;

/// <summary>
/// İki zemin aracı birbirine yakınken selamlaşma kuralları (saf mantık, testli).
/// </summary>
public static class PetEncounterRules
{
    /// <summary>Gövdeler arası en fazla bu kadar boşluk "karşılaşma" sayılır.</summary>
    public const double ReachPx = 40;
    public const double VerticalTolerancePx = 30;
    public static readonly TimeSpan GreetCooldown = TimeSpan.FromSeconds(30);

    /// <summary>Balon metninin ekranda çıkma sıklığı; aynı çift için selamlaşma (GreetCooldown) bundan bağımsız.</summary>
    public static readonly TimeSpan BubbleCooldown = TimeSpan.FromMinutes(2);

    public static bool IsClose(double x1, double y1, double x2, double y2, double width1, double width2)
    {
        return Math.Abs(x1 - x2) <= (width1 + width2) / 2 + ReachPx
            && Math.Abs(y1 - y2) <= VerticalTolerancePx;
    }

    public static bool CanGreet(DateTime lastUtc, DateTime nowUtc, TimeSpan cooldown)
    {
        return lastUtc == DateTime.MinValue || nowUtc - lastUtc >= cooldown;
    }
}
