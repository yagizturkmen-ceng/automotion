using System;
using AutoMotion.Models;
using Xunit;

namespace AutoMotion.Tests;

/// <summary>Pencere kapatma akışı: düğme konumu, varış ve bekleme süresi.</summary>
public class WindowCloseRulesTests
{
    [Fact]
    public void Close_button_sits_inside_top_right_corner()
    {
        var window = new DesktopWindowRect(1, 100, 50, 700, 500, true);
        var p = WindowCloseRules.CloseButtonPoint(window);
        Assert.Equal(700 - 23, p.X, 3);
        Assert.Equal(50 + 15, p.Y, 3);
    }

    [Fact]
    public void Arrival_and_cooldown_rules()
    {
        Assert.True(WindowCloseRules.Arrived(110, 60, new System.Windows.Point(100, 50)));
        Assert.False(WindowCloseRules.Arrived(300, 60, new System.Windows.Point(100, 50)));

        var t = new DateTime(2026, 12, 4, 12, 0, 0, DateTimeKind.Utc);
        Assert.True(WindowCloseRules.CanAsk(DateTime.MinValue, t));
        Assert.False(WindowCloseRules.CanAsk(t, t.AddMinutes(5)));
        Assert.True(WindowCloseRules.CanAsk(t, t.AddMinutes(11)));
    }
}
