using System;
using System.IO;
using System.Threading;
using System.Windows;
using System.Windows.Media;
using AutoMotion.Models;
using AutoMotion.Services;

namespace AutoMotion.Tests;

/// <summary>Arayüz renk paletleri ve kişiselleştirme (Models/UiAppearance, Services/AppearanceService).</summary>
public class UiAppearanceTests
{
    [Fact]
    public void DefaultPalette_MatchesOriginalColors_AndShareCodeRoundTrips()
    {
        // Varsayılan palet özgün Styles.xaml renkleriyle aynı kalmalı (ayarı açmayan için hiçbir şey değişmez).
        string styles = File.ReadAllText(Path.Combine(TestPaths.AppDir, "Styles.xaml"));
        var def = new UiAppearance();
        Assert.Contains(("BeykentYellowColor\">" + def.ResolveColor(UiRoles.Accent)).ToLowerInvariant(), styles.ToLowerInvariant());
        Assert.Contains("BeykentNavyColor\">" + def.ResolveColor(UiRoles.Navy), styles);
        Assert.Contains("UiSurfaceBrush\" Color=\"" + def.ResolveColor(UiRoles.Surface), styles);

        var custom = new UiAppearance
        {
            PaletteId = "ocean", CornerRadius = 99, BorderWidth = 3, PanelOpacity = 10, BodyFont = "segoe",
            CustomColors = { [UiRoles.Accent] = "#ff8800", [UiRoles.Text] = "bozuk", ["Yok"] = "#123456" },
        };
        var n = custom.Normalized();
        Assert.Equal(UiAppearance.MaxCornerRadius, n.CornerRadius);
        Assert.Equal(UiAppearance.MinPanelOpacity, n.PanelOpacity);
        Assert.Equal("#FF8800", n.ResolveColor(UiRoles.Accent));
        Assert.Equal(UiPalettes.Find("ocean").ColorOf(UiRoles.Text), n.ResolveColor(UiRoles.Text));
        Assert.Single(n.CustomColors);

        Assert.True(UiAppearance.TryParseShareCode(n.ToShareCode(), out var parsed));
        Assert.Equal(n.ToShareCode(), parsed.ToShareCode());
        Assert.False(UiAppearance.TryParseShareCode("rastgele", out _));
    }

    [Fact]
    public void Apply_OverridesResourceKeys_AndRestoresPixelFont()
    {
        Exception? failure = null;
        var thread = new Thread(() =>
        {
            try
            {
                var pixel = new FontFamily("Courier New");
                var target = new ResourceDictionary();
                target.MergedDictionaries.Add(new ResourceDictionary { ["PixelFont"] = pixel, ["BodyFont"] = pixel });

                AppearanceService.Apply(target, new UiAppearance
                {
                    PanelOpacity = 50, CornerRadius = 6, BorderWidth = 1, BodyFont = "segoe",
                    CustomColors = { [UiRoles.Accent] = "#112233" },
                });

                Assert.Equal(Color.FromRgb(0x11, 0x22, 0x33), ((SolidColorBrush)target["AccentBrush"]).Color);
                Assert.Same(target["AccentBrush"], target["BeykentYellowBrush"]);
                Assert.Equal(127, ((SolidColorBrush)target["DarkBgBrush"]).Color.A);
                Assert.Equal(new CornerRadius(6), target["UiCornerRadius"]);
                Assert.Equal(new Thickness(2), target["UiBorderThick"]);
                Assert.Same(pixel, target["PixelFont"]);
                Assert.NotSame(pixel, target["BodyFont"]);
            }
            catch (Exception ex) { failure = ex; }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        if (failure != null) throw new Xunit.Sdk.XunitException(failure.ToString());
    }
}
