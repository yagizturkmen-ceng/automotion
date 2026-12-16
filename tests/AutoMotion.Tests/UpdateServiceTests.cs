using System;
using AutoMotion.Services;

namespace AutoMotion.Tests;

/// <summary>Sürüm etiketi karşılaştırması: yalnızca gerçekten yeni sürümde haber verilir.</summary>
public class UpdateServiceTests
{
    [Theory]
    [InlineData("v1.1.0", "1.0.0", true)]
    [InlineData("1.0.1", "1.0.0", true)]
    [InlineData("2", "1.9.9", true)]
    [InlineData("1.0.0", "1.0.0", false)]
    [InlineData("v1.0", "1.0.0.0", false)]
    [InlineData("0.9.0", "1.0.0", false)]
    [InlineData("v1.2.0-beta", "1.1.0", true)]
    [InlineData("sürüm", "1.0.0", false)]
    [InlineData("", "1.0.0", false)]
    public void IsNewer_ComparesTagWithCurrentVersion(string tag, string current, bool expected) =>
        Assert.Equal(expected, UpdateService.IsNewer(tag, Version.Parse(current)));
}
