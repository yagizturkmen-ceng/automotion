using AutoMotion.Models;
using Xunit;

namespace AutoMotion.Tests;

public class LapTimerTests
{
    [Fact]
    public void Tick_UzaklasipDonunceTurBiter()
    {
        var timer = new LapTimer();
        timer.Start(100);
        Assert.Null(timer.Tick(1, 110, 0, false));
        Assert.Null(timer.Tick(1, 100 + LapTimer.MinLapDistance, 0, false));
        var lap = timer.Tick(1, 105, 0, true);

        Assert.NotNull(lap);
        Assert.Equal(3, lap.Value.Seconds, 6);
        Assert.Equal(0, timer.Elapsed);
        Assert.Equal((110 + 100 + LapTimer.MinLapDistance) / 2, LapTimer.SampleAt(lap.Value.Samples, 1.5).X, 6);
        Assert.Equal("1:05.25", LapTimer.Format(65.25));
    }
}
