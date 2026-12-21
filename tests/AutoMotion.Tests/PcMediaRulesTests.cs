using AutoMotion.Models;
using Xunit;

namespace AutoMotion.Tests;

/// <summary>Medya komutları: tuş kodları ve ses adımı.</summary>
public class PcMediaRulesTests
{
    [Fact]
    public void Keys_and_presses()
    {
        Assert.Equal(0xB3, PcMediaRules.VirtualKey(PcMediaCommand.PlayPause));
        Assert.Equal(0xAD, PcMediaRules.VirtualKey(PcMediaCommand.Mute));
        Assert.Equal(5, PcMediaRules.Presses(PcMediaCommand.VolumeUp));
        Assert.Equal(1, PcMediaRules.Presses(PcMediaCommand.Next));
        Assert.False(string.IsNullOrEmpty(PcMediaRules.Glyph(PcMediaCommand.Previous)));
    }
}
