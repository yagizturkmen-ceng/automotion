using AutoMotion.Models;
using System.Windows;
using Xunit;

namespace AutoMotion.Tests;

/// <summary>Dosya açma kuralları: çalıştırılabilir dosyalar engellenir, hedef ikonun üstüdür.</summary>
public class OpenFileRulesTests
{
    [Theory]
    [InlineData(@"C:\\Users\\a\\rapor.docx", true)]
    [InlineData(@"C:\\Users\\a\\resim.PNG", true)]
    [InlineData(@"C:\\Users\\a\\oyun.exe", false)]
    [InlineData(@"C:\\Users\\a\\kur.BAT", false)]
    [InlineData("", false)]
    public void Only_non_executable_files_are_safe(string path, bool expected)
    {
        Assert.Equal(expected, OpenFileRules.IsSafeToOpen(path));
    }

    [Fact]
    public void Drive_target_sits_above_local_icon_center()
    {
        var target = OpenFileRules.DriveTarget(new Rect(400, 250, 64, 64), 20);
        Assert.Equal(400 + 32, target.X, 3);
        Assert.Equal(250 - 20 - 6, target.Y, 3);
    }

    [Fact]
    public void Drive_target_uses_dpi_corrected_rect()
    {
        // %150 ölçekte fiziksel 600 px, pencere-yerel 400 DIP olmalı.
        var local = DesktopIconRules.ToLocal(new Rect(600, 300, 96, 96), 1.5, 1.5, 0, 0);
        var target = OpenFileRules.DriveTarget(local, 10);
        Assert.Equal(400 + 32, target.X, 3);
    }
}
