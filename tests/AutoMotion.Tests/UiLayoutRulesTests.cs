using AutoMotion.Models;

namespace AutoMotion.Tests;

/// <summary>Arayüz düzeni anahtarı ve halka menü dilim konumları.</summary>
public class UiLayoutRulesTests
{
    [Theory]
    [InlineData("classic", UiLayout.Classic)]
    [InlineData("dock", UiLayout.SmartDock)]
    [InlineData("", UiLayout.SmartDock)]
    [InlineData("bilinmeyen", UiLayout.SmartDock)]
    public void FromKey_ParsesAndFallsBack(string key, UiLayout expected)
    {
        Assert.Equal(expected, UiLayoutRules.FromKey(key));
        Assert.Equal(expected, UiLayoutRules.FromKey(UiLayoutRules.ToKey(expected)));
    }

    [Fact]
    public void RadialSlots_StartAtTopAndGoClockwise()
    {
        var top = UiLayoutRules.RadialSlotOffset(0, 8, 100);
        var right = UiLayoutRules.RadialSlotOffset(2, 8, 100);
        Assert.Equal(0, top.dx, 6);
        Assert.Equal(-100, top.dy, 6);
        Assert.Equal(100, right.dx, 6);
        Assert.Equal(0, right.dy, 6);
    }
}
