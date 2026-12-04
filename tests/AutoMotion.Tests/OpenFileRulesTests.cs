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
    public void Drive_target_sits_above_icon_center()
    {
        var icon = new DesktopIcon("a.txt", new Rect(500, 300, 64, 64));
        var target = OpenFileRules.DriveTarget(icon, 100, 50, 20);
        Assert.Equal(500 - 100 + 32, target.X, 3);
        Assert.Equal(300 - 50 - 20 - 6, target.Y, 3);
    }

    [Fact]
    public void Icon_name_matches_with_or_without_extension()
    {
        Assert.True(OpenFileRules.MatchesIconName("rapor", "rapor.docx"));
        Assert.True(OpenFileRules.MatchesIconName("rapor.docx", "rapor.docx"));
        Assert.True(OpenFileRules.MatchesIconName("RAPOR", "rapor.docx"));
        Assert.False(OpenFileRules.MatchesIconName("rapor2", "rapor.docx"));
    }
}
