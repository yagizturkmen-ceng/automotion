using System.Linq;
using AutoMotion.Models;
using Xunit;

namespace AutoMotion.Tests;

public class GlobalHotkeysTests
{
    [Fact]
    public void Find_HerKimligiKendiEylemineEsler()
    {
        Assert.Equal(GlobalHotkeys.Defaults.Count, GlobalHotkeys.Defaults.Select(b => b.Id).Distinct().Count());
        foreach (var binding in GlobalHotkeys.Defaults)
            Assert.Equal(binding.Action, GlobalHotkeys.Find(binding.Id));
        Assert.Null(GlobalHotkeys.Find(1));
    }
}
