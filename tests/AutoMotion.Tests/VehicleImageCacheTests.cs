using System;
using System.IO;
using AutoMotion.Services;

namespace AutoMotion.Tests;

/// <summary>Eksik görsel çökertmez: null döner, tekrar sorulduğunda da null döner (yeniden denenmez).</summary>
public class VehicleImageCacheTests
{
    [Fact]
    public void MissingImageReturnsNullWithoutThrowing()
    {
        var cache = new VehicleImageCache();
        string missing = Path.Combine(Path.GetTempPath(), "AutoMotion.yok." + Guid.NewGuid().ToString("N") + ".png");

        Assert.Null(cache.Get(missing));
        Assert.Null(cache.Get(missing));
        cache.InvalidateFolder(Path.GetTempPath());
        Assert.Null(cache.Get(missing));
    }
}
