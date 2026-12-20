using AutoMotion.Models;

namespace AutoMotion.Tests;

public class VehicleHitAreaTests
{
    [Fact]
    public void HitArea_CoversWholeDrawnBodyAndTrailer()
    {
        var truck = new Vehicle(100, 100, "truck") { ArtAspectRatio = 1.2 };
        // Görsel kutusunun üst köşesi fizik kutusunun dışında ama tutulabilmeli.
        Assert.True(truck.IsPointInside(100 + truck.ExtentSide - 1, 100 - truck.ExtentUp + 1));
        Assert.False(truck.IsPointInside(100 + truck.ExtentSide + 40, 100));

        truck.SetDrawnTrailer(400, 100, 80, 30, 0);
        Assert.True(truck.IsPointInside(470, 120));
        truck.ClearDrawnTrailer();
        Assert.False(truck.IsPointInside(470, 120));

        Assert.True(Vehicle.InRotatedBox(0, 45, 0, 0, 50, 10, 90, 0));
    }
}
