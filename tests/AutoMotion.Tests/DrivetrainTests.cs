using AutoMotion.Models;
using AutoMotion.Utilities;

namespace AutoMotion.Tests;

/// <summary>Vitese bağlı ivmelenme, araç türüne göre vites kutusu ve motor sesi.</summary>
public class DrivetrainTests
{
    public static IEnumerable<object[]> Types =>
        new[] { "car", "truck", "bus", "motorcycle", "bike", "tractor", "train", "helicopter" }.Select(t => new object[] { t });

    /// <summary>Düşük vites daha çok çeker ama daha erken tavan yapar: her üst vitesin tepe hızı
    /// bir öncekinden yüksek, ivme çarpanı ise düşük olmalı.</summary>
    [Theory]
    [MemberData(nameof(Types))]
    public void LowerGears_PullHarder_HigherGears_GoFaster(string type)
    {
        var d = Drivetrain.For(type);
        double top = new Vehicle(0, 0, type).RealTopSpeedKmh;
        for (int g = 2; g <= d.ForwardGears; g++)
        {
            Assert.True(Drivetrain.GearTopSpeedKmh(d, g, true, top) >= Drivetrain.GearTopSpeedKmh(d, g - 1, true, top), $"{type} {g}. vites");
            // Kademeli kollarda (tren, helikopter) üst kademe daha çok güç demektir.
            double now = Drivetrain.AccelMultiplier(d, g, true), before = Drivetrain.AccelMultiplier(d, g - 1, true);
            Assert.True(d.NotchControl ? now >= before : now <= before, $"{type} {g}. vites ivmesi");
        }
    }

    /// <summary>Tam gazda otomobil 1. viteste bir saniyede kırmızı çizgiye fırlamaz, kademeli
    /// hızlanır; ters yöne basınca fren motordan güçlü çalışır.</summary>
    [Fact]
    public void Car_AcceleratesGradually_AndBrakesHarder()
    {
        var car = new Vehicle(0, 0, "car") { Gear = 1, VelocityX = 0, VelocityY = 0 };
        for (int i = 0; i < 60; i++) car.ApplyDriveInput(1, 0, 1);
        double kmh = Math.Abs(car.VelocityX) * Vehicle.SpeedDisplayScale;
        Assert.InRange(kmh, 10, 40);
        for (int i = 0; i < 20; i++) car.ApplyDriveInput(-1, 0, 1);
        Assert.True(Math.Abs(car.VelocityX) * Vehicle.SpeedDisplayScale < kmh - 15);
    }

    /// <summary>Kamyonun düşük menzili aynı viteste daha yavaş ama daha güçlü olmalı.</summary>
    [Fact]
    public void TruckLowRange_IsSlowerAndStronger()
    {
        var d = Drivetrain.For("truck");
        Assert.True(Drivetrain.GearTopSpeedKmh(d, 3, false, 120) < Drivetrain.GearTopSpeedKmh(d, 3, true, 120));
        Assert.True(Drivetrain.AccelMultiplier(d, 3, false) > Drivetrain.AccelMultiplier(d, 3, true));
    }

    /// <summary>Motor gücü devre bağlı: rölantide zayıf, tork tepesinde tam, devir sınırının
    /// üstünde kesilir.</summary>
    [Fact]
    public void TorqueCurve_PeaksInTheMiddle_AndCutsAtTheLimiter()
    {
        var d = Drivetrain.For("car");
        Assert.True(Drivetrain.TorqueFactor(d, d.IdleRpm) < Drivetrain.TorqueFactor(d, d.PeakTorqueRpm));
        Assert.Equal(0, Drivetrain.TorqueFactor(d, d.RedlineRpm * 1.05), precision: 3);
    }

    /// <summary>Her türün vites kutusunda her vitese bir yuva var ve hepsi kutunun içinde;
    /// geri vites ayak/el vitesinde yok, H düzeninde ve kademeli kollarda var.</summary>
    [Theory]
    [MemberData(nameof(Types))]
    public void GearboxLayout_HasASlotForEveryGear_InsideTheBox(string type)
    {
        var d = Drivetrain.For(type);
        var layout = GearboxLayout.Build(d.Style, d.ForwardGears);
        for (int g = 0; g <= d.ForwardGears; g++) Assert.True(layout.Slots.ContainsKey(g), $"{type}: {g} yok");
        Assert.Equal(d.HasReverse, layout.Slots.ContainsKey(-1));
        foreach (var s in layout.Slots.Values)
        {
            Assert.InRange(s.X, 0, layout.CanvasWidth - GearboxLayout.KnobSize);
            Assert.InRange(s.Y, 0, layout.CanvasHeight - GearboxLayout.KnobSize);
        }
        Assert.Equal(layout.OrderedGears[^1], layout.Step(layout.OrderedGears[^1], +1));
    }

    /// <summary>Motor sesinin perdesi ateşleme sıklığından gelir: 4 silindirli, 4 zamanlı bir
    /// motor 6000 dev/dk'da saniyede 200 kez ateşler.</summary>
    [Fact]
    public void FiringFrequency_FollowsCylindersAndStrokes()
    {
        var four = new EngineVoice { Cylinders = 4 };
        var twoStroke = new EngineVoice { Cylinders = 4, TwoStroke = true };
        Assert.Equal(200, EngineVoice.FiringFrequency(four, 6000), precision: 6);
        Assert.Equal(400, EngineVoice.FiringFrequency(twoStroke, 6000), precision: 6);
    }

    /// <summary>Sentezlenen motor sesi duyulur ama hiçbir örnek -1..1 dışına taşmaz.</summary>
    [Theory]
    [InlineData("car")]
    [InlineData("truck")]
    [InlineData("motorcycle")]
    [InlineData("train")]
    [InlineData("helicopter")]
    public void EngineSynth_IsAudible_AndStaysInRange(string type)
    {
        var synth = new EngineSynth(44100);
        var voice = EngineVoice.For(type);
        synth.Set(voice, voice.RedlineRpm, 1, 1);
        var buf = new float[44100 / 4];
        synth.Render(buf, 0, buf.Length);
        Assert.All(buf, x => Assert.InRange(x, -1f, 1f));
        Assert.True(buf.Max(x => Math.Abs(x)) > 0.05f, "motor sesi neredeyse sessiz");
    }

    /// <summary>Korna, zil ve gaz sesi her araç için duyulur; motoru olmayan bisiklette gaz sesi yok.</summary>
    [Fact]
    public void VehicleSounds_HornAndRev_AreAudible()
    {
        foreach (var type in new[] { "car", "truck", "bus", "train", "tractor", "motorcycle", "bike" })
            Assert.Contains(VehicleSounds.Horn(type), x => Math.Abs((int)x) > 3000);
        Assert.Contains(MechanicalSounds.Rev(EngineVoice.For("car")), x => Math.Abs((int)x) > 3000);
        Assert.Empty(MechanicalSounds.Rev(EngineVoice.For("bike")));
    }

    /// <summary>Yan kenarda gaz aracı yukarı iter ama çekiş zemindekinden belirgin biçimde azdır.</summary>
    [Fact]
    public void OnSideWall_ThrottleClimbs_WithReducedTraction()
    {
        var floor = new Vehicle(0, 0, "car") { VelocityX = 0, VelocityY = 0 };
        var wall = new Vehicle(0, 0, "car") { EdgeSide = 1, VelocityX = 0, VelocityY = 0 };
        floor.ApplyDriveInput(1, 0);
        wall.ApplyDriveInput(1, 0);
        Assert.True(wall.VelocityY < 0);
        Assert.Equal(0, wall.VelocityX);
        Assert.True(-wall.VelocityY < Math.Abs(floor.VelocityX) * 0.5);
    }

    /// <summary>Otomatik mod yüksek devirde büyütür, düşük devirde küçültür; geçişte güç önce kesilip
    /// sonra kademeli döner; aşırı devir yapacak küçültme reddedilir.</summary>
    [Fact]
    public void Shifting_IsRealistic_AndAutoModeChoosesGears()
    {
        var d = Drivetrain.For("car");
        double fastIn1 = Drivetrain.SpeedAtRpm(d, d.RedlineRpm * 0.97, 1, true);
        Assert.Equal(2, Drivetrain.AutoShiftTarget(d, fastIn1, 1.0, 1, true));
        Assert.Equal(2, Drivetrain.AutoShiftTarget(d, 3, 0.0, 3, true));
        Assert.False(Drivetrain.DownshiftAllowed(d, Drivetrain.SpeedAtRpm(d, d.RedlineRpm, 3, true), 1, true));
        Assert.True(Drivetrain.ShiftPowerFactor(0.1) < 0.1 && Drivetrain.ShiftPowerFactor(1) > 0.99);
    }

    /// <summary>Her kara aracı duvarda yavaş da olsa tırmanır: gaz, aşağı çeken yerçekimini yener.</summary>
    [Theory]
    [InlineData("car")]
    [InlineData("truck")]
    [InlineData("bus")]
    [InlineData("tractor")]
    [InlineData("train")]
    [InlineData("motorcycle")]
    [InlineData("bike")]
    public void OnSideWall_EveryVehicleOutclimbsSlide(string type)
    {
        var v = new Vehicle(0, 0, type) { EdgeSide = 1, VelocityX = 0, VelocityY = 0 };
        v.ApplyDriveInput(1, 0);
        Assert.True(-v.VelocityY > 0.4 * Vehicle.DrivenWallSlide);
    }

    /// <summary>Sürülen araç köşede, duvarın dibinde duruyorsa takılı kalmaz, zemine döner.</summary>
    [Fact]
    public void DrivenVehicle_InCorner_ReturnsToFloor()
    {
        var v = new Vehicle(1190, 790, "truck") { IsDriven = true, EdgeSide = 1, VelocityX = 0, VelocityY = 0 };
        var none = new List<Vehicle>();
        var noObstacles = new List<Obstacle>();
        for (int i = 0; i < 120 && v.EdgeSide != 0; i++) v.Update(i, none, noObstacles, 1200, 800);
        Assert.Equal(0, v.EdgeSide);
    }

    /// <summary>Sürülen araç geri viteste baktığı yönün tersine gider, kendisi dönmez.</summary>
    [Fact]
    public void Reverse_MovesBackward_RelativeToFacing()
    {
        var car = new Vehicle(0, 0, "car") { IsDriven = true, FacingLeft = true, Gear = -1, VelocityX = 0, VelocityY = 0 };
        for (int i = 0; i < 10; i++) car.ApplyDriveInput(1, 0, 1);
        Assert.True(car.VelocityX > 0);
        Assert.True(car.FacingLeft);
    }

    /// <summary>Sürülen araç tavanda da dolaşır: ileri gaz onu köşeye geri itmez, köşeden uzaklaştırır.</summary>
    [Fact]
    public void DrivenVehicle_DrivesAlongCeiling()
    {
        var none = new List<Vehicle>();
        var noObstacles = new List<Obstacle>();
        var v = new Vehicle(1100, 20, "car") { IsDriven = true, EdgeSide = 2, VelocityX = 0, VelocityY = 0 };
        for (int i = 0; i < 30; i++)
        {
            v.ApplyDriveInput(1, 0);
            v.Update(i, none, noObstacles, 1200, 800);
        }
        Assert.Equal(2, v.EdgeSide);
        Assert.True(v.X < 1100);
    }

    /// <summary>Kenardan kenara geçiş akıcıdır: araç hiçbir karede ışınlanmaz, ani dönmez, durmaz ve
    /// zemin, sağ duvar, tavan sırasını geri dönmeden tamamlar.</summary>
    [Theory]
    [InlineData("car", true)]
    [InlineData("train", true)]
    [InlineData("bus", false)]
    public void EdgeTransitions_AreSmooth(string type, bool driven)
    {
        var none = new List<Vehicle>();
        var noObstacles = new List<Obstacle>();
        var v = new Vehicle(960, 1060, type) { ArtAspectRatio = 3, IsDriven = driven, VelocityX = 2, VelocityY = 0 };
        for (int i = 0; i < 30; i++) v.Update(i, none, noObstacles, 1920, 1080, autoMoveEnabled: false);
        var edges = new List<int> { v.EdgeSide };
        for (int i = 0; i < 4000 && v.EdgeSide != 2; i++)
        {
            // Hız sabit tutulur; ölçülen yalnız geçişin kendisi.
            if (v.EdgeSide == 0) v.VelocityX = 4; else v.VelocityY = -4;
            double x = v.X, y = v.Y, angle = v.WallAngleSmoothed;
            v.Update(i, none, noObstacles, 1920, 1080, autoMoveEnabled: false);
            double step = Math.Sqrt((v.X - x) * (v.X - x) + (v.Y - y) * (v.Y - y));
            Assert.True(step < 4.5, $"kare {i}: {step:F1} piksel atladı");
            Assert.True(Math.Abs(Math.IEEERemainder(v.WallAngleSmoothed - angle, 360)) < 4, $"kare {i}: gövde birden döndü");
            if (v.EdgeSide != edges[^1]) edges.Add(v.EdgeSide);
        }
        Assert.Equal(new[] { 0, 1, 2 }, edges);
    }

    /// <summary>Hararet: kırmızı çizgide tırmanırken yükselip gücü düşürür, seyirde soğur; kamyon geç ısınır.</summary>
    [Fact]
    public void EngineHeat_RisesUnderStrain_AndCoolsWhenCruising()
    {
        var car = EngineHeat.For("car");
        double t = car.Normal;
        for (int i = 0; i < 60 * 120; i++) t = EngineHeat.Step(car, t, 1.0, 1.0, true, 20, 1);
        Assert.True(t > car.PowerLoss && EngineHeat.PowerFactor(car, t) < 1);
        for (int i = 0; i < 60 * 120; i++) t = EngineHeat.Step(car, t, 0.5, 0.5, false, 90, 1);
        Assert.InRange(t, car.Normal - 1, car.Normal + 1);

        var truck = EngineHeat.For("truck");
        double c = car.Normal, k = truck.Normal;
        for (int i = 0; i < 60 * 20; i++) { c = EngineHeat.Step(car, c, 1, 1, false, 20, 1); k = EngineHeat.Step(truck, k, 1, 1, false, 20, 1); }
        Assert.True(k - truck.Normal < c - car.Normal);
    }
}
