using AutoMotion.Models;
using Xunit;

namespace AutoMotion.Tests;

/// <summary>Trafik: takip mesafesi ve kırmızı ışıkta durma çizgisi.</summary>
public class TrafficRulesTests
{
    [Fact]
    public void Follows_leader_and_stops_at_red_line_but_passes_after_line()
    {
        Assert.Equal(1.5, TrafficRules.FollowSpeed(1.5, 200, 1.5), 3);   // uzak: kendi hızı
        Assert.InRange(TrafficRules.FollowSpeed(1.5, 40, 0.8), 0, 0.8);  // yakın: öndekinin hızına iner
        Assert.Equal(0, TrafficRules.FollowSpeed(1.5, 4, 0));            // yapışık: durur

        double line = TrafficRules.StopLineOffsetPx;
        Assert.Equal(0, TrafficRules.LightSpeed(1.5, line + 1, "red", 0));          // çizgide durur
        Assert.InRange(TrafficRules.LightSpeed(1.5, line + 60, "red", 1.5), 0.01, 1.49); // yaklaşırken yavaşlar
        Assert.Equal(1.5, TrafficRules.LightSpeed(1.5, -5, "red", 1.5));           // geçilmiş ışık
        Assert.Equal(1.5, TrafficRules.LightSpeed(1.5, line + 60, "green", 1.5));
    }
}
