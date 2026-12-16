using System;
using System.Collections.Generic;

namespace AutoMotion.Models;

/// <summary>Bir davranış profilinin tek tıkla uyguladığı ayar grubu.</summary>
public sealed record BehaviorProfileValues(
    double MasterVolume,
    double SfxVolume,
    double DirtMultiplier,
    double FuelMultiplier,
    bool CollisionEffects,
    bool LowEffectsMode);

/// <summary>
/// Sakin, Günlük ve Oyuncu profilleri. Her biri mevcut ayarların (ses, kirlenme ve yakıt
/// hızı, efektler) bir grubunu birlikte değiştirir; Günlük, varsayılan değerlerin aynısıdır.
/// </summary>
public static class BehaviorProfiles
{
    public const string Calm = "calm";
    public const string Daily = "daily";
    public const string Gamer = "gamer";

    private static readonly Dictionary<string, BehaviorProfileValues> Values = new()
    {
        [Calm] = new(0.4, 0.45, 0.5, 0.5, false, true),
        [Daily] = new(0.8, 0.85, 1.0, 1.0, true, false),
        [Gamer] = new(1.0, 1.0, 1.5, 1.5, true, false),
    };

    public static IReadOnlyList<string> All { get; } = new[] { Calm, Daily, Gamer };

    /// <summary>Profilin değerleri; bilinmeyen kimlikte null.</summary>
    public static BehaviorProfileValues Get(string id) =>
        id != null && Values.TryGetValue(id, out var v) ? v : null;
}
