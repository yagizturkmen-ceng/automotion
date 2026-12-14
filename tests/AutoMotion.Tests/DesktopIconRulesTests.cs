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

    [Fact]
    public void Vehicle_hitting_icon_is_pushed_out_bounces_back_and_icon_wobble_fades()
    {
        var icon = new Rect(100, 100, 60, 60);
        // Soldan gelip ikonun sol kenarına 5 px girmiş araç.
        var hit = DesktopIconRules.Resolve(icon, 75, 130, 30, 15);
        Assert.True(hit.Hit);
        Assert.Equal(-1.0, hit.NormalX);
        Assert.False(DesktopIconRules.Overlaps(icon, 75 + hit.PushX, 130 + hit.PushY, 30, 15));

        var (vx, vy) = DesktopIconRules.Reflect(4, 1, hit.NormalX, hit.NormalY, 0.5);
        Assert.Equal(-2.0, vx, 6);
        Assert.Equal(1.0, vy, 6);

        Assert.NotEqual(0.0, DesktopIconRules.WobbleOffset(0.05, 1).OffsetX);
        Assert.Equal((0.0, 0.0), DesktopIconRules.WobbleOffset(DesktopIconRules.WobbleSeconds, 1));
    }

    [Fact]
    public void Icon_bounds_are_converted_from_physical_pixels_to_window_dips()
    {
        var local = DesktopIconRules.ToLocal(new Rect(300, 150, 96, 96), 1.5, 1.5, 10, 20);
        Assert.Equal(new Rect(190, 80, 64, 64), local);
    }

    [Fact]
    public void Desktop_mode_roams_more_often_and_some_routes_head_into_an_icon()
    {
        Assert.True(RoamRules.ChanceFor(true) > RoamRules.ChanceFor(false));
        var icons = new List<Rect> { new Rect(40, 40, 64, 64) };
        bool visited = false;
        for (int seed = 1; seed <= 30 && !visited; seed++)
        {
            var path = new List<Point>();
            RoamRules.FillDesktopPath(path, new Random(seed), 1920, 1080, 40, 30, icons);
            visited = path.Count > 0 && path[0] == new Point(72, 72);
        }
        Assert.True(visited);
    }
}
