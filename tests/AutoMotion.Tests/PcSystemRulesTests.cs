using System;
using AutoMotion.Models;
using Xunit;

namespace AutoMotion.Tests;

/// <summary>Sistem komutları: onay, geri sayım.</summary>
public class PcSystemRulesTests
{
    [Fact]
    public void Confirm_and_countdown()
    {
        Assert.False(PcSystemRules.NeedsConfirm(PcSystemCommand.Screenshot));
        Assert.True(PcSystemRules.NeedsConfirm(PcSystemCommand.Shutdown));
        Assert.Equal(10, PcSystemRules.Countdown(PcSystemCommand.Lock));
        var t = new DateTime(2026, 12, 21, 12, 0, 0, DateTimeKind.Utc);
        Assert.Equal(10, PcSystemRules.Remaining(t, t, 10));
        Assert.Equal(7, PcSystemRules.Remaining(t, t.AddSeconds(3.4), 10));
        Assert.Equal(0, PcSystemRules.Remaining(t, t.AddSeconds(30), 10));
    }
}
