using System;
using System.Collections.Generic;
using System.Windows;
using AutoMotion.Models;
using Xunit;

namespace AutoMotion.Tests;

/// <summary>Masaüstü ikonlarından kaçınma: çakışma ve rota seçimi.</summary>
public class DesktopIconRulesTests
{
    [Fact]
    public void Vehicle_over_icon_overlaps_and_far_point_does_not()
    {
        var icon = new Rect(100, 100, 64, 64);
        Assert.True(DesktopIconRules.Overlaps(icon, 120, 120, 30, 20));
        Assert.False(DesktopIconRules.Overlaps(icon, 400, 400, 30, 20));
    }

    [Fact]
    public void Roam_path_avoids_icon_block_for_many_seeds()
    {
        var icons = new List<Rect> { new Rect(0, 0, 800, 800) };
        for (int seed = 1; seed <= 20; seed++)
        {
            var path = new List<Point>();
            RoamRules.FillPath(path, new Random(seed), 1920, 1080, 40, 30, icons);
            foreach (var p in path)
            {
                Assert.False(DesktopIconRules.OverlapsAny(icons, p.X, p.Y, 40, 30));
            }
        }
    }
}
