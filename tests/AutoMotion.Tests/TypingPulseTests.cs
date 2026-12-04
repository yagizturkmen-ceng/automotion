using System;
using AutoMotion.Models;
using Xunit;

namespace AutoMotion.Tests;

/// <summary>Yazma hızı tepkisi: eşik, bekleme süresi ve yalnızca sayım (içerik yok).</summary>
public class TypingPulseTests
{
    private static readonly DateTime Base = new(2026, 12, 4, 12, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void Slow_typing_is_not_announced()
    {
        var pulse = new TypingPulse();
        for (int i = 0; i < 40; i++) pulse.RegisterKeystroke(Base.AddMilliseconds(i * 150));
        Assert.False(pulse.TryAnnounce(Base.AddSeconds(7)));
    }

    [Fact]
    public void Fast_typing_is_announced_once_within_cooldown()
    {
        var pulse = new TypingPulse();
        for (int i = 0; i < 70; i++) pulse.RegisterKeystroke(Base.AddMilliseconds(i * 100));
        var now = Base.AddSeconds(7);
        Assert.True(pulse.TryAnnounce(now));
        Assert.False(pulse.TryAnnounce(now.AddSeconds(1))); // hâlâ hızlı, ama bekleme süresinde

        for (int i = 0; i < 70; i++) pulse.RegisterKeystroke(now.AddSeconds(180).AddMilliseconds(i * 100));
        Assert.True(pulse.TryAnnounce(now.AddSeconds(187))); // bekleme dolunca yeniden duyurulur
    }
}
