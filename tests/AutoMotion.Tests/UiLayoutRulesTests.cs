using AutoMotion.Models;

namespace AutoMotion.Tests;

/// <summary>Arayüz düzeni anahtarı ve halka menü dilim konumları.</summary>
public class UiLayoutRulesTests
{
    [Theory]
    [InlineData("classic", UiLayout.Classic)]
    [InlineData("dock", UiLayout.SmartDock)]
    [InlineData("center", UiLayout.ControlCenter)]
    [InlineData("drawer", UiLayout.EdgeDrawer)]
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

    [Fact]
    public void PanelPlacement_CentersOrDocksRight_AndLeavesFreeLayoutsAlone()
    {
        Assert.Null(UiLayoutRules.PanelPlacement(UiLayout.SmartDock, 1920, 340));
        Assert.Equal((650.0, UiLayoutRules.TopMargin + 20), UiLayoutRules.PanelPlacement(UiLayout.ControlCenter, 1920, 620));
        Assert.Equal((1920 - 340 - UiLayoutRules.DrawerHandleWidth, UiLayoutRules.TopMargin), UiLayoutRules.PanelPlacement(UiLayout.EdgeDrawer, 1920, 340));
    }

    [Theory]
    [InlineData(50, 100, 0.5)]
    [InlineData(150, 100, 1)]
    [InlineData(-5, 100, 0)]
    [InlineData(10, 0, 0)]
    public void BarFraction_IsClampedBetweenZeroAndOne(double value, double max, double expected)
    {
        Assert.Equal(expected, UiLayoutRules.BarFraction(value, max), 6);
    }

    [Fact]
    public void GearLabelAndQuickKeys_MapAsShownInHud()
    {
        Assert.Equal("R", UiLayoutRules.GearLabel(-1));
        Assert.Equal("N", UiLayoutRules.GearLabel(0));
        Assert.Equal("3", UiLayoutRules.GearLabel(3));
        Assert.Equal(QuickAction.Lock, UiLayoutRules.QuickActionForDigit(1));
        Assert.Equal(QuickAction.Delete, UiLayoutRules.QuickActionForDigit(8));
        Assert.Equal(QuickAction.None, UiLayoutRules.QuickActionForDigit(9));
    }

    [Fact]
    public void HudTopBelowDock_SitsUnderVisibleTopBar()
    {
        Assert.Equal(64, UiLayoutRules.HudTopBelowDock(10, 48, true));
        Assert.Equal(10, UiLayoutRules.HudTopBelowDock(10, 48, false));
        Assert.Equal(10, UiLayoutRules.HudTopBelowDock(10, 0, true));
    }
}
