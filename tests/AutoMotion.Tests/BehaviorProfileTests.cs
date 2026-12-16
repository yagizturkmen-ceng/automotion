using AutoMotion.Models;
using AutoMotion.Services;
using Xunit;

namespace AutoMotion.Tests;

/// <summary>Davranış profilleri: Günlük varsayılanlarla aynı, Sakin daha sessiz, Oyuncu daha yoğun.</summary>
public class BehaviorProfileTests
{
    [Fact]
    public void Profiles_are_ordered_and_daily_matches_defaults()
    {
        var calm = BehaviorProfiles.Get(BehaviorProfiles.Calm);
        var daily = BehaviorProfiles.Get(BehaviorProfiles.Daily);
        var gamer = BehaviorProfiles.Get(BehaviorProfiles.Gamer);
        var defaults = new AppSettings();

        Assert.Equal(defaults.MasterVolume, daily.MasterVolume);
        Assert.Equal(defaults.SfxVolume, daily.SfxVolume);
        Assert.Equal(defaults.DirtMultiplier, daily.DirtMultiplier);
        Assert.Equal(defaults.CollisionEffects, daily.CollisionEffects);
        Assert.Equal(defaults.LowEffectsMode, daily.LowEffectsMode);

        Assert.True(calm.MasterVolume < daily.MasterVolume && daily.MasterVolume <= gamer.MasterVolume);
        Assert.True(calm.DirtMultiplier < daily.DirtMultiplier && daily.DirtMultiplier < gamer.DirtMultiplier);
        Assert.True(calm.LowEffectsMode && !gamer.LowEffectsMode);
        Assert.Null(BehaviorProfiles.Get("bilinmeyen"));
    }
}
