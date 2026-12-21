using AutoMotion.Models;

namespace AutoMotion.Tests;

/// <summary>Hız kadranı ölçeği: tepe hızın üstünde biter, en fazla 8 etiket aralığı vardır.</summary>
public class DashGaugeTests
{
    [Theory]
    [InlineData(25)]
    [InlineData(180)]
    [InlineData(320)]
    [InlineData(950)]
    public void SpeedoScale_CoversTopSpeedWithFewLabels(double top)
    {
        var (max, step) = DashGauge.SpeedoScale(top);
        Assert.True(max >= top);
        Assert.True(max / step <= 8);
        Assert.Equal(0, max % step);
    }
}
