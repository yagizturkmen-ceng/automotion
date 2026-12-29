using AutoMotion.Models;

namespace AutoMotion.Tests;

/// <summary>Yüzen gösterge paneli: ölçek sınırları ve kenar/köşe tutma bölgeleri.</summary>
public class DashClusterRulesTests
{
    [Theory]
    [InlineData(0.1, 1920, 1080, 0.5)]
    [InlineData(1.3, 1920, 1080, 1.3)]
    [InlineData(9, 1920, 1080, 2)]
    [InlineData(2, 850, 1080, 1.5)]          // ekrana sığan en büyük ölçek
    [InlineData(double.NaN, 1920, 1080, 1)]  // bozuk kayıt
    public void ClampScale_StaysWithinLimitsAndScreen(double scale, double areaW, double areaH, double expected)
        => Assert.Equal(expected, DashClusterRules.ClampScale(scale, 850 / 1.5, 380, areaW, areaH), 6);

    [Theory]
    [InlineData(0.5)]
    [InlineData(1)]
    [InlineData(2)]
    public void EdgeAt_FindsEveryEdgeButLeavesHeaderAlone(double s)
    {
        double w = 560 * s, h = 380 * s;
        Assert.Equal((-1, 0), DashClusterRules.EdgeAt(2, h / 2, w, h, s));
        Assert.Equal((1, 0), DashClusterRules.EdgeAt(w + 5, h / 2, w, h, s));
        Assert.Equal((0, -1), DashClusterRules.EdgeAt(w / 2, 1, w, h, s));
        Assert.Equal((0, 1), DashClusterRules.EdgeAt(w / 2, h - 1, w, h, s));
        Assert.Equal((1, 1), DashClusterRules.EdgeAt(w - 10 * s, h - 10 * s, w, h, s)); // yuvarlak köşenin içi
        Assert.Equal((0, 0), DashClusterRules.EdgeAt(20 * s, 10 * s, w, h, s));         // başlık: sürükleme
        Assert.Equal((0, 0), DashClusterRules.EdgeAt(w + 12, h / 2, w, h, s));
    }
}
