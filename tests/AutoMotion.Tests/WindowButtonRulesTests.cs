using System;
using System.Windows;
using AutoMotion.Models;
using Xunit;

namespace AutoMotion.Tests;

/// <summary>Pencere düğmeleri: düğme yerleri, yaslama alanı, kendi kendine kuralları ve korunan uygulamalar.</summary>
public class WindowButtonRulesTests
{
    [Fact]
    public void Buttons_targets_snap_and_safety_rules()
    {
        var window = new DesktopWindowRect(1, 100, 50, 700, 500, true);

        // Tahmin: kapat en sağda, sonra büyüt, sonra küçült; hepsi başlık çubuğunda.
        var close = WindowButtonRules.TargetPoint(window, WindowAction.Close, Rect.Empty, 900);
        var max = WindowButtonRules.TargetPoint(window, WindowAction.Maximize, Rect.Empty, 900);
        var min = WindowButtonRules.TargetPoint(window, WindowAction.Minimize, Rect.Empty, 900);
        Assert.True(close.X > max.X && max.X > min.X);
        Assert.InRange(close.X, 600, 700);
        Assert.InRange(close.Y, 50, 80);

        // Windows'un bildirdiği düğme alanı üç eşit parçaya bölünür.
        var bounds = new Rect(550, 50, 150, 30);
        Assert.Equal(675, WindowButtonRules.TargetPoint(window, WindowAction.Close, bounds, 900).X);
        Assert.Equal(575, WindowButtonRules.TargetPoint(window, WindowAction.Minimize, bounds, 900).X);

        var work = new Rect(0, 0, 1920, 1040);
        Assert.Equal(new Rect(0, 0, 960, 1040), WindowButtonRules.SnapRect(WindowAction.SnapLeft, work));
        Assert.Equal(new Rect(960, 520, 960, 520), WindowButtonRules.SnapRect(WindowAction.SnapBottomRight, work));

        var t = new DateTime(2026, 12, 20, 12, 0, 0, DateTimeKind.Utc);
        Assert.False(WindowButtonRules.CanAutoPick(WindowPlayMode.Off, null, t));
        Assert.True(WindowButtonRules.CanAutoPick(WindowPlayMode.Rare, null, t));
        Assert.False(WindowButtonRules.CanAutoPick(WindowPlayMode.Rare, t, t.AddMinutes(5)));
        Assert.True(WindowButtonRules.CanAutoPick(WindowPlayMode.Often, t, t.AddMinutes(5)));

        Assert.DoesNotContain(WindowAction.Close, WindowButtonRules.DefaultAutoActions);
        Assert.DoesNotContain(WindowAction.BringBack, WindowButtonRules.AutoActions(new[] { "BringBack", "Nudge", "bogus" }));

        Assert.Equal(900, WindowButtonRules.TargetPoint(window, WindowAction.Drag, Rect.Empty, 900).Y);
        Assert.Equal(700, WindowButtonRules.DragDestinationX(400, 1920));
        Assert.Equal(1300, WindowButtonRules.DragDestinationX(1600, 1920));

        Assert.True(WindowButtonRules.IsProtected("Explorer", null));
        Assert.True(WindowButtonRules.IsProtected("notepad", new[] { "Notepad.exe" }));
        Assert.False(WindowButtonRules.IsProtected("notepad", new[] { "code" }));
    }
}
