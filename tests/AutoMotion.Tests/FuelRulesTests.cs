using AutoMotion.Models;

namespace AutoMotion.Tests;

public class FuelRulesTests
{
    [Fact]
    public void PerFrame_TopSpeed_EmptiesTankInConfiguredMinutes()
    {
        double frames = FuelRules.FullTankMinutesAtTopSpeed * 60 * 60;
        Assert.Equal(100, FuelRules.PerFrame(100, 2.0, 2.0, 1.0) * frames, precision: 6);
        Assert.Equal(100, FuelRules.PerFrame(100, 1.0, 2.0, 1.0) * frames * 2, precision: 6);
        Assert.Equal(0, FuelRules.PerFrame(100, 0, 2.0, 1.0));
    }
}
