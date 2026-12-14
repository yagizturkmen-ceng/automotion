using AutoMotion.Models;
using Xunit;

namespace AutoMotion.Tests;

/// <summary>Lamba parlaklığı: gündüz far ayarı, yumuşak yanma/sönme, fren önceliği.</summary>
public class LightRulesTests
{
    [Fact]
    public void Headlights_turn_on_quickly_fade_slowly_and_brake_outshines_park_light()
    {
        Assert.Equal(0.0, LightRules.HeadlightTarget(0, 0, alwaysOn: false));
        Assert.Equal(LightRules.AlwaysOnLevel, LightRules.HeadlightTarget(0, 0, alwaysOn: true));
        Assert.Equal(1.0, LightRules.HeadlightTarget(1, 0, alwaysOn: true));

        double up = LightRules.Approach(0, 1, 1);
        double down = 1 - LightRules.Approach(1, 0, 1);
        Assert.True(up > down, "yanma sönmeden hızlı olmalı");
        Assert.Equal(1.0, LightRules.Approach(0.99, 1, 1));

        Assert.True(LightRules.BrakeTarget(true, 0) > LightRules.BrakeTarget(false, 1));
        Assert.True(LightRules.GroundPoolOpacity(1, 1) > LightRules.GroundPoolOpacity(1, 0));
    }
}
