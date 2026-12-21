using System.Collections.Generic;
using AutoMotion.Models;
using Xunit;

namespace AutoMotion.Tests;

/// <summary>Dosya işleri: çakışmayan ad, izinli kaynak/hedef ve Geri Dönüşüm Kutusu koşulu.</summary>
public class PcFileRulesTests
{
    [Fact]
    public void Names_sources_destinations_and_recycle()
    {
        var taken = new HashSet<string> { @"C:\Docs\a.txt", @"C:\Docs\a (2).txt" };
        Assert.Equal(@"C:\Docs\a (3).txt", PcFileRules.UniqueName(@"C:\Docs", "a.txt", taken.Contains));
        Assert.Equal(@"C:\Docs\b.txt", PcFileRules.UniqueName(@"C:\Docs", "b.txt", taken.Contains));

        var desktops = new[] { @"C:\Users\y\Desktop" };
        Assert.True(PcFileRules.IsAllowedSource(@"C:\Users\y\Desktop\x.pdf", desktops));
        Assert.False(PcFileRules.IsAllowedSource(@"C:\Users\y\Desktop", desktops));
        Assert.False(PcFileRules.IsAllowedSource(@"C:\Windows\x.dll", desktops));

        var forbidden = new[] { @"C:\Windows", @"C:\Program Files" };
        Assert.True(PcFileRules.IsAllowedDestination(@"C:\Users\y\Documents", forbidden));
        Assert.False(PcFileRules.IsAllowedDestination(@"C:\Windows\System32", forbidden));
        Assert.False(PcFileRules.IsAllowedDestination(@"C:\", forbidden));
        Assert.False(PcFileRules.IsAllowedDestination(@"\\server\share", forbidden));

        Assert.True(PcFileRules.CanRecycle(@"C:\Users\y\Desktop\x.pdf", true));
        Assert.False(PcFileRules.CanRecycle(@"E:\x.pdf", false));
        Assert.False(PcFileRules.CanRecycle(@"\\server\x.pdf", true));
    }
}
