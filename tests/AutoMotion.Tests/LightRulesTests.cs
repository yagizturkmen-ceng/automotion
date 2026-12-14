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

    [Fact]
    public void Every_vehicle_art_has_measured_lamps_that_mirror_with_the_body()
    {
        foreach (var type in new[] { "car", "truck", "bus", "motorcycle", "tractor" })
            foreach (var brand in VehicleVisuals.BrandsFor(type))
            {
                Assert.Contains($"{type}:{brand}", VehicleLamps.MeasuredKeys);
                var s = VehicleLamps.For(type, brand);
                Assert.True(s.HeadX < 0.6 && s.TailX > 0.8, $"{type}:{brand} far önde, stop arkada olmalı");
                Assert.InRange(s.HeadY, 0.0, 1.0);
                Assert.InRange(s.TailY, 0.0, 1.0);
            }

        var (left, _) = VehicleLamps.Offset(0.1, 0.5, 100, 50, mirrorScaleX: 1);
        var (right, dy) = VehicleLamps.Offset(0.1, 0.5, 100, 50, mirrorScaleX: -1);
        Assert.Equal(-40.0, left, 6);
        Assert.Equal(40.0, right, 6);
        Assert.Equal(0.0, dy, 6);
        Assert.Equal(VehicleLamps.TypeDefault("car"), VehicleLamps.For("car", "kendi-gorselim"));
        Assert.Equal(VehicleLamps.For("car", "sport"), VehicleLamps.For("car", "bmw"));
        Assert.True(LightRules.LampBloom(1, 1) > LightRules.LampBloom(1, 0));
    }
}
