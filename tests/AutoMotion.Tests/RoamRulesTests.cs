using System;
using System.Collections.Generic;
using System.Windows;
using AutoMotion.Models;
using Xunit;

namespace AutoMotion.Tests;

/// <summary>Serbest gezinme rotası: noktalar ekran içinde ve doğru sayıda.</summary>
public class RoamRulesTests
{
    [Fact]
    public void Roam_path_stays_inside_screen_above_taskbar()
    {
        var path = new List<Point>();
        RoamRules.FillPath(path, new Random(7), 1920, 1080, 40, 30);
        Assert.InRange(path.Count, 2, 3);
        foreach (var p in path)
        {
            Assert.InRange(p.X, 40 + RoamRules.EdgeMarginPx, 1920 - 40 - RoamRules.EdgeMarginPx);
            Assert.InRange(p.Y, 30 + RoamRules.EdgeMarginPx, 1080 - 30 - RoamRules.TaskbarReservePx);
        }
    }

    [Fact]
    public void Too_small_screen_produces_no_path()
    {
        var path = new List<Point> { new Point(1, 1) };
        RoamRules.FillPath(path, new Random(1), 50, 50, 40, 30);
        Assert.Empty(path);
    }
}
