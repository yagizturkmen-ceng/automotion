using AutoMotion.Models;

namespace AutoMotion.Tests;

public class ThrowToyTests
{
    [Fact]
    public void ThrownBall_LandsAndRests_ThenVehicleKicksItForward()
    {
        var ball = new ThrowToy(ThrowToyKind.Ball, 100, 100);
        ball.Release(40, -40);
        Assert.Equal(ThrowToy.MaxThrowSpeed, ball.VelocityX);

        for (int i = 0; i < 2000; i++) ball.Step(1, 800, 600);
        Assert.True(ball.OnGround);
        Assert.Equal(600 - ball.Radius, ball.Y, 3);
        Assert.InRange(ball.X, ball.Radius, 800 - ball.Radius);
        Assert.Equal(0, ball.VelocityX);

        var cone = new ThrowToy(ThrowToyKind.Cone, ball.X, ball.Y);
        Assert.True(ball.TryKick(ball.X - 20, ball.Y, 25, 12, 4, 1.0));
        Assert.True(cone.TryKick(cone.X - 20, cone.Y, 25, 12, 4, 1.0));
        Assert.True(ball.VelocityX > 4);              // hafif top araçtan hızlı fırlar
        Assert.True(cone.VelocityX < ball.VelocityX); // ağır koni daha az gider
        Assert.True(ball.VelocityY < 0);
        Assert.False(ball.TryKick(ball.X - 20, ball.Y, 25, 12, 4, 1.0)); // aynı temas tekrar sayılmaz
    }
}
