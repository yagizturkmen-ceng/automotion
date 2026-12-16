using System;
using AutoMotion.Models;
using Xunit;

namespace AutoMotion.Tests;

/// <summary>Masaüstü şakaları: bekleme süresi, görsel seçimi ve bırakma konumu.</summary>
public class DesktopPrankRulesTests
{
    [Fact]
    public void Delay_images_and_drop_position_stay_in_bounds()
    {
        Assert.Equal(DesktopPrankRules.MinDelay, DesktopPrankRules.NextDelay(-1));
        Assert.Equal(DesktopPrankRules.MaxDelay, DesktopPrankRules.NextDelay(2));
        Assert.True(DesktopPrankRules.IsSupportedImage("a.PNG", 1000));
        Assert.False(DesktopPrankRules.IsSupportedImage("a.exe", 1000));
        Assert.False(DesktopPrankRules.IsSupportedImage("a.jpg", DesktopPrankRules.MaxImageBytes + 1));
        Assert.Empty(DesktopPrankRules.FindImages(""));
        double x = DesktopPrankRules.DropX(1920, 150, 1);
        Assert.InRange(x, 40, 1920 - 150 - 40);
    }
}
