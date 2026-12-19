using AutoMotion.Models;
using Xunit;

namespace AutoMotion.Tests;

public class NowPlayingRulesTests
{
    [Fact]
    public void Format_VeYeniSarki()
    {
        Assert.Equal("Sezen Aksu - Firuze", NowPlayingRules.Format(" Sezen Aksu ", "Firuze"));
        Assert.Equal("Firuze", NowPlayingRules.Format("", "Firuze"));
        Assert.Equal("", NowPlayingRules.Format("Sezen Aksu", ""));
        Assert.Equal(NowPlayingRules.MaxLength, NowPlayingRules.Format("", new string('a', 100)).Length);
        Assert.True(NowPlayingRules.IsNewSong("A - B", "A - C"));
        Assert.False(NowPlayingRules.IsNewSong("A - B", "A - B"));
        Assert.False(NowPlayingRules.IsNewSong("A - B", ""));
    }
}
