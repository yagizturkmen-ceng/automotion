using AutoMotion.Models;
using AutoMotion.Utilities;

namespace AutoMotion.Tests;

/// <summary>Efekt parçacığı fiziği ve tekerlek ataleti: yalnızca çizimi etkileyen saf hesaplar.</summary>
public class ParticleMotionTests
{
    [Fact]
    public void Spark_ArcsDownward_AndDiesWithinItsLife()
    {
        var spark = new MovingParticle { VelocityX = 2, VelocityY = -3, Size = 3, Opacity = 1, Kind = ParticleKind.Spark };
        double peakY = 0;
        int frames = 0;
        while (ParticleMotion.Step(spark, 1.0) && frames < 200)
        {
            peakY = System.Math.Min(peakY, spark.Y);
            frames++;
        }

        Assert.True(peakY < 0, "kıvılcım önce yükselmeli");
        Assert.True(spark.VelocityY > 0, "yerçekimi kıvılcımı aşağı çekmeli");
        Assert.InRange(frames, 20, 40);
    }

    [Fact]
    public void Glow_KeepsLegacyLinearFade_AndWheelsSpinDownInAir()
    {
        var glow = new MovingParticle { VelocityX = 1, Opacity = 1 };
        ParticleMotion.Step(glow, 1.0);
        Assert.Equal(1.0, glow.X, 6);
        Assert.Equal(0.96, glow.Opacity, 6);

        // Havada tekerlek birden durmaz, ataletle yavaşlar; yere değince yol hızına oturur.
        double spin = 4.0;
        for (int i = 0; i < 10; i++) spin = Vehicle.NextWheelSpin(spin, 0, onSurface: false, 1.0);
        Assert.InRange(spin, 3.0, 4.0);

        for (int i = 0; i < 10; i++) spin = Vehicle.NextWheelSpin(spin, -2.0, onSurface: true, 1.0);
        Assert.InRange(spin, -2.05, -1.9);
    }
}
