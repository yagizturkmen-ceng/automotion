using AutoMotion.Models;

namespace AutoMotion.Tests;

/// <summary>Pencere zeminleri ve yapay zekâ sürüş karakteri.</summary>
public class MovementAndWindowTests
{
    [Fact]
    public void Platforms_AreCutByWindowsAbove_AndSkipMaximized()
    {
        var windows = new[]
        {
            new DesktopWindowRect(1, 300, 100, 500, 400, true),   // üstte: B'nin kenarının ortasını örter
            new DesktopWindowRect(2, 100, 200, 800, 600, true),   // altta
            new DesktopWindowRect(3, 0, 0, 1920, 1040, false),    // büyütülmüş: zemin değil
        };

        var platforms = WindowPlatforms.Compute(windows);

        Assert.Contains(platforms, p => p.Id == 1 && p.Left == 308 && p.Right == 492);
        Assert.Equal(2, platforms.Count(p => p.Id == 2)); // örtülen orta kısım çıkarıldı
        Assert.DoesNotContain(platforms, p => p.Id == 3);
    }

    [Fact]
    public void TryFindUnder_PicksNearestSurfaceBelow()
    {
        var platforms = new[] { new WindowPlatform(1, 0, 500, 300), new WindowPlatform(2, 0, 500, 600) };

        Assert.True(WindowPlatforms.TryFindUnder(platforms, 100, 250, 8, out var p));
        Assert.Equal(1, p.Id);
        Assert.True(WindowPlatforms.TryFindUnder(platforms, 100, 400, 8, out p));
        Assert.Equal(2, p.Id);
        Assert.False(WindowPlatforms.TryFindUnder(platforms, 700, 250, 8, out _));
    }

    [Fact]
    public void ApproachSpeed_IsSmooth_AndBrakesHarderThanItAccelerates()
    {
        double up = Vehicle.ApproachSpeed(0, 2, 0.1, 1, out bool brakingUp);
        double down = Vehicle.ApproachSpeed(2, 0, 0.1, 1, out bool brakingDown);

        Assert.Equal(0.1, up, 6);
        Assert.False(brakingUp);
        Assert.Equal(1.8, down, 6);
        Assert.True(brakingDown);
    }

    [Fact]
    public void CruiseSpeed_DependsOnVehicleType()
    {
        double moto = new Vehicle(0, 0, "motorcycle").CruiseSpeed;
        double car = new Vehicle(0, 0, "car").CruiseSpeed;
        double bus = new Vehicle(0, 0, "bus").CruiseSpeed;
        var truck = new Vehicle(0, 0, "truck", "hauler"); // dorse yalnızca tır çekicisine takılır
        double solo = truck.CruiseSpeed;
        truck.TrailerType = "flatbed";

        Assert.True(moto > car && car > bus);
        Assert.True(truck.CruiseSpeed < solo);
    }

    [Fact]
    public void Paint_SetsPersistentHue_AndReplacesPrevious()
    {
        var v = new Vehicle(0, 0, "car");
        Assert.Equal(-1, v.PaintHue);
        v.Decorations.Add("paint");
        Assert.Equal(210, v.PaintHue); // eski kayıt uyumu
        v.Paint(120);
        Assert.Equal(120, v.PaintHue);
        Assert.Single(v.Decorations, d => d.StartsWith("paint"));
        Assert.NotEqual(120, Vehicle.PickPaintHue(120));
    }

    [Fact]
    public void PlatformRefresh_FirstCallDoesNotOverflow()
    {
        var interval = System.TimeSpan.FromMilliseconds(33);
        Assert.True(AutoMotion.MainWindow.ShouldRefreshPlatforms(System.TimeSpan.FromMilliseconds(5), null, interval));
        Assert.False(AutoMotion.MainWindow.ShouldRefreshPlatforms(System.TimeSpan.FromMilliseconds(20), System.TimeSpan.FromMilliseconds(5), interval));
        Assert.True(AutoMotion.MainWindow.ShouldRefreshPlatforms(System.TimeSpan.FromMilliseconds(40), System.TimeSpan.FromMilliseconds(5), interval));
    }

    [Fact]
    public void RoadEvents_BreakdownChanceGrowsWithWear_AndRouteNeedsTwoWindows()
    {
        Assert.True(Vehicle.BreakdownChancePerFrame(100, 0) > Vehicle.BreakdownChancePerFrame(0, 0));
        Assert.True(Vehicle.BreakdownChancePerFrame(1e9, 1e12) < 0.0001);
        var one = new[] { new WindowPlatform(1, 0, 300, 100) };
        Assert.False(AutoMotion.Expansions.MissionExpansion.PickWindowRoute(one, out _, out _));
        var two = new[] { new WindowPlatform(1, 0, 300, 100), new WindowPlatform(2, 600, 900, 200) };
        Assert.True(AutoMotion.Expansions.MissionExpansion.PickWindowRoute(two, out var a, out var b));
        Assert.NotEqual(a.Id, b.Id);
    }

    [Fact]
    public void Weather_ClassifiesWmoCodes_AndErrorLogSummaryGroups()
    {
        Assert.Equal(AutoMotion.Services.WeatherKind.Rain, AutoMotion.Services.WeatherService.Classify(61));
        Assert.Equal(AutoMotion.Services.WeatherKind.Snow, AutoMotion.Services.WeatherService.Classify(73));
        Assert.Equal(AutoMotion.Services.WeatherKind.Fog, AutoMotion.Services.WeatherService.Classify(45));
        Assert.Equal(AutoMotion.Services.WeatherKind.Clear, AutoMotion.Services.WeatherService.Classify(0));
        var lines = new[] { "x OverflowException - TimeSpan overflowed", "y OverflowException - TimeSpan overflowed", "z NullReferenceException: boom" };
        string summary = AutoMotion.MainWindow.SummarizeErrorLog(lines);
        Assert.StartsWith("    2 x  OverflowException", summary);
    }

    [Fact]
    public void DrawnBody_StaysInsideScreenEdge()
    {
        // Görsel fizik kutusundan uzun çiziliyor; kenarda çizilen gövde ekranın dışına taşmamalı.
        var v = new Vehicle(1195, 800 - 13, "car") { ArtAspectRatio = 2.8, VelocityX = 4 };
        v.Update(0, new List<Vehicle>(), new List<Obstacle>(), 1200, 800);
        double right = v.EdgeSide == 0 ? v.HalfLength : v.ExtentSide; // duvara tırmandıysa gövde dik
        Assert.True(v.X + right <= 1201, $"X={v.X} kenar={right}");
        Assert.True(v.HalfLength > v.Width / 2.0);
    }
}
