using System;
using AutoMotion.Models;

namespace AutoMotion.Tests;

/// <summary>Dorse/römork bağlama kuralları ve hizalama geometrisi.</summary>
public class TrailerHitchTests
{
    [Theory]
    [InlineData("truck", "hauler", "flatbed", true)]
    [InlineData("truck", "rig", "tanker", true)]
    [InlineData("truck", "man", "flatbed", true)]      // eski kayıt anahtarı
    [InlineData("truck", "freight", "equipment", false)]
    [InlineData("truck", "firetruck", "flatbed", false)]
    [InlineData("truck", "crane", "tanker", false)]
    [InlineData("truck", "", "flatbed", false)]
    [InlineData("tractor", "farm", "equipment", true)]
    [InlineData("tractor", "farm", "wagon", true)]
    [InlineData("tractor", "farm", "flatbed", false)]
    [InlineData("tractor", "dozer", "wagon", false)]
    [InlineData("car", "sedan", "flatbed", false)]
    [InlineData("bus", "coach", "tanker", false)]
    [InlineData("motorcycle", "sport", "wagon", false)]
    public void CanTow_SemiTrailersOnlyOnTractorUnits_DrawbarTrailersOnlyOnFarmTractor(string type, string brand, string trailer, bool expected)
    {
        Assert.Equal(expected, TrailerHitch.CanTow(type, brand, trailer));
    }

    [Fact]
    public void Vehicle_RejectsTrailerItCannotTow_AndDropsItOnLoad()
    {
        var car = new Vehicle(0, 0, "car", "sedan");
        car.TrailerType = "flatbed";
        Assert.False(car.TryAttachTrailer("tanker"));
        Assert.Equal("", car.TrailerType);
        Assert.Empty(TrailerHitch.AllowedTrailers("car", "sedan"));

        var tractor = new Vehicle(0, 0, "tractor", "farm");
        Assert.True(tractor.TryAttachTrailer("wagon"));
        tractor.TrailerType = "tanker";                 // uymayan atama mevcut römorku bozmaz
        Assert.Equal("wagon", tractor.TrailerType);

        var bus = new Vehicle(0, 0, "bus", "coach");
        var data = bus.Serialize();
        data.TrailerType = "tanker";                    // kurala uymayan eski kayıt
        bus.Deserialize(data);
        Assert.Equal("", bus.TrailerType);
    }

    [Theory]
    [InlineData("truck", "hauler", "flatbed")]
    [InlineData("truck", "rig", "tanker")]
    [InlineData("truck", "freight", "flatbed")]
    [InlineData("tractor", "farm", "equipment")]
    [InlineData("tractor", "farm", "wagon")]
    public void Place_CouplingPointsCoincide_InBothDirectionsAndOnSlopes(string type, string brand, string trailer)
    {
        Assert.True(TrailerHitch.TryGetTowPoint(type, brand, out var towPoint));
        Assert.True(TrailerHitch.TryGetTrailerPoint(trailer, out var trailerPoint));
        Assert.NotNull(VehicleVisuals.Get(type, brand));
        Assert.NotNull(TrailerVisuals.Get(trailer));

        const double towW = 200, towH = 140, trW = 420, trH = 130, axle = 0.75;
        foreach (double mirror in new[] { 1.0, -1.0 })
        foreach (double angle in new[] { 0.0, -12.0, 90.0 })
        {
            var p = TrailerHitch.Place(towW, towH, towPoint, towH / 2, trW, trH, trailerPoint, axle, mirror, angle);

            var expected = TrailerHitch.Rotate(mirror * (towPoint.X - 0.5) * towW, (towPoint.Y - 0.5) * towH, angle);
            var local = TrailerHitch.Rotate(mirror * (trailerPoint.X - 0.5) * trW, (trailerPoint.Y - 0.5) * trH, p.AngleDegrees);
            Assert.Equal(expected.X, p.CenterX + local.X, 6);
            Assert.Equal(expected.Y, p.CenterY + local.Y, 6);
            Assert.InRange(Math.Abs(p.PitchDegrees), 0, TrailerHitch.MaxPitchDegrees);
        }
    }
}
