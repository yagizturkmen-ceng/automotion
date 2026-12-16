using System;
using System.IO;
using System.IO.Compression;
using AutoMotion.Models;
using AutoMotion.Services;

namespace AutoMotion.Tests;

/// <summary>Araç paketi biçimi, kurulum ve Atölye kapısı.</summary>
public class VehiclePackTests : IDisposable
{
    private readonly string root = Path.Combine(Path.GetTempPath(), "am-pack-test-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        try { Directory.Delete(root, true); } catch { }
    }

    /// <summary>Yalnızca imza + IHDR başlığı: boyut okuma için yeterli.</summary>
    private static void WritePng(string path, int w, int h)
    {
        byte[] b = { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0, 0, 0, 13, (byte)'I', (byte)'H', (byte)'D', (byte)'R',
                     (byte)(w >> 24), (byte)(w >> 16), (byte)(w >> 8), (byte)w, (byte)(h >> 24), (byte)(h >> 16), (byte)(h >> 8), (byte)h };
        File.WriteAllBytes(path, b);
    }

    private string MakePack(string image)
    {
        string dir = Path.Combine(root, "src");
        Directory.CreateDirectory(dir);
        WritePng(Path.Combine(dir, "body.png"), 400, 100);
        File.WriteAllText(Path.Combine(dir, "notes.txt"), "kopyalanmamalı");
        File.WriteAllText(Path.Combine(dir, VehiclePack.ManifestFileName),
            "{\"format\":1,\"id\":\"test-van\",\"name\":\"Test Van\",\"type\":\"car\",\"image\":\"" + image + "\"," +
            "\"wheels\":[{\"x\":0.2,\"y\":0.8,\"r\":0.15},{\"x\":0.8,\"y\":0.8,\"r\":0.15}],\"lengthMetres\":5.0,\"heightMetres\":2.0}");
        return dir;
    }

    [Fact]
    public void ZipPack_InstallsOnlyListedFiles_AndRegistersVisual()
    {
        string src = MakePack("body.png");
        string zip = Path.Combine(root, "van.zip");
        ZipFile.CreateFromDirectory(src, zip, CompressionLevel.Fastest, includeBaseDirectory: true);

        Assert.True(VehiclePackService.TryInstall(zip, Path.Combine(root, "packs"), out var pack, out string error), error);
        Assert.Equal(4.0, pack.AspectRatio, 3);
        Assert.False(File.Exists(Path.Combine(pack.Folder, "notes.txt")));
        Assert.Equal("Test Van", VehicleVisuals.Get("car", "pack_test-van")?.Label);
        Assert.True(VehicleVisuals.TryGetPackDimensions("car", "pack_test-van", out var dim) && dim.Length == 5.0);
    }

    [Fact]
    public void Pack_WithPathOutsideFolder_IsRejected_AndWorkshopStaysOffOnTestAppId()
    {
        Assert.False(VehiclePack.TryLoad(MakePack("../body.png"), out _, out string error));
        Assert.Equal("pack.err.image", error);

        Assert.False(SteamService.IsRealAppId(SteamService.TestAppId));
        Assert.Empty(WorkshopService.InstalledItemFolders());
        string game = Path.Combine(root, "steamapps", "common", "AutoMotion");
        Assert.Equal(Path.Combine(root, "steamapps", "workshop", "content", "123"), WorkshopService.ContentRoot(game, 123));
    }

    [Fact]
    public void Builder_WritesValidZip_WithSharedWheelImage()
    {
        Directory.CreateDirectory(root);
        string body = Path.Combine(root, "govde.png"), wheel = Path.Combine(root, "teker.png");
        WritePng(body, 400, 100);
        WritePng(wheel, 64, 64);
        var draft = new VehiclePackDraft { Id = VehiclePackBuilder.SuggestId("Kırmızı Van!"), Name = "Kırmızı Van", BodyImagePath = body, WheelImagePath = wheel, LengthMetres = 5, HeightMetres = 2 };
        draft.Wheels.Add(new WheelDraft(0.2, 0.8, 0.15));
        draft.Wheels.Add(new WheelDraft(0.8, 0.8, 0.15));
        Assert.Equal("kirmizi-van", draft.Id);

        string zip = Path.Combine(root, "van.zip");
        Assert.True(VehiclePackBuilder.TryWriteZip(draft, zip, out string error), error);
        Assert.True(VehiclePackService.TryInstall(zip, Path.Combine(root, "packs"), out var pack, out error), error);
        Assert.Equal(new[] { "body_w0.png", "body_w1.png" }, pack.WheelFiles);
    }
}
