using System.Collections.Generic;
using AutoMotion.Models;

namespace AutoMotion.Tests;

/// <summary>Elde sallanma, dokunma bölgeleri ve baş dönmesi.</summary>
public class VehicleMotionTests
{
    private static void Step(Vehicle v) =>
        v.Update(0, new List<Vehicle>(), new List<Obstacle>(),
            canvasWidth: 1200, canvasHeight: 800, autoMoveEnabled: false, floorAt: _ => 400);

    [Fact]
    public void Poke_NoseAndRear_PushOppositeWays()
    {
        var front = new Vehicle(300, 380, "car") { FacingLeft = false };
        var rear = new Vehicle(300, 380, "car") { FacingLeft = false };

        Assert.Equal(PokeZone.Front, front.Poke(0.8));
        Assert.Equal(PokeZone.Rear, rear.Poke(-0.8));
        Assert.True(front.VelocityX < 0 && rear.VelocityX > 0);
    }

    [Fact]
    public void CarriedVehicle_SwingsBehindMotion_AndGetsDizzyWhenShaken()
    {
        var v = new Vehicle(300, 200, "car") { IsDragged = true, DragLifted = true };
        for (int i = 0; i < 12; i++) { v.X += 10; Step(v); }
        Assert.True(v.DragSwing < -1);
        Assert.True(v.WheelDrop > 0);

        for (int i = 0; i < 40; i++) { v.X += (i / 4 % 2 == 0) ? 12 : -12; Step(v); }
        Assert.True(v.DizzyTimer > 0);
    }

    [Fact]
    public void Petting_BlinksHeadlights()
    {
        var v = new Vehicle(300, 380, "car");
        v.Pet();
        Step(v);
        Assert.True(v.HeadlightFlash > 0);
    }
}
