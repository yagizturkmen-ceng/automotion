using System;

namespace AutoMotion.Models;

/// <summary>
/// Araç lambalarının parlaklık kuralları (saf mantık, test edilebilir).
/// Seviyeler 0-1 arasıdır; çizim tarafı bu değerleri opaklık ve boyut çarpanı olarak kullanır.
/// </summary>
public static class LightRules
{
    /// <summary>Yanarken kare başına artış: ampul gibi hızlı ama tek karede değil.</summary>
    public const double TurnOnRate = 0.22;

    /// <summary>Sönerken kare başına azalış: filaman sıcaklığı gibi yavaşça kararır.</summary>
    public const double TurnOffRate = 0.06;

    /// <summary>"Farlar hep açık" ayarında gündüz bile en az bu seviyede yanar.</summary>
    public const double AlwaysOnLevel = 0.8;

    /// <summary>Farın hedef parlaklığı: gece katsayısı, far kırpma ve kullanıcı ayarının en güçlüsü.</summary>
    public static double HeadlightTarget(double nightFactor, double flash01, bool alwaysOn)
    {
        double target = Math.Max(Math.Clamp(nightFactor, 0, 1), Math.Clamp(flash01, 0, 1));
        if (alwaysOn) target = Math.Max(target, AlwaysOnLevel);
        return target;
    }

    /// <summary>Stop lambasının hedef parlaklığı: frende tam, farlar yanarken park lambası kadar.</summary>
    public static double BrakeTarget(bool braking, double headlightLevel)
        => braking ? 1.0 : 0.4 * Math.Clamp(headlightLevel, 0, 1);

    /// <summary>Seviyeyi hedefe yaklaştırır; dt 60 FPS karesi cinsindendir.</summary>
    public static double Approach(double current, double target, double dt)
    {
        if (dt <= 0) return current;
        if (current < target) return Math.Min(target, current + TurnOnRate * dt);
        return Math.Max(target, current - TurnOffRate * dt);
    }

    /// <summary>Far huzmesinin boy çarpanı: gündüz kısa, karanlıkta uzun.</summary>
    public static double BeamLength(double nightFactor) => 0.45 + 0.55 * Math.Clamp(nightFactor, 0, 1);

    /// <summary>Yere düşen ışık havuzunun opaklığı: gündüz zor seçilir, karanlıkta belirgin.</summary>
    public static double GroundPoolOpacity(double level, double nightFactor)
        => Math.Clamp(level, 0, 1) * (0.12 + 0.6 * Math.Clamp(nightFactor, 0, 1));

    /// <summary>Far camındaki parıltının gücü (0..1): gündüz de seçilir, karanlıkta tam açılır.</summary>
    public static double LampBloom(double level, double night)
        => Math.Clamp(level, 0, 1) * (0.45 + 0.55 * Math.Clamp(night, 0, 1));

    /// <summary>Lens parlamasının (yıldız) boy çarpanı: hafifçe titreşir, araçlar aynı anda titremez.</summary>
    public static double FlareScale(double level, double timeSeconds, int seed)
        => Math.Clamp(level, 0, 1) * (0.88 + 0.12 * Math.Sin(timeSeconds * 6.0 + seed * 1.7));
}
