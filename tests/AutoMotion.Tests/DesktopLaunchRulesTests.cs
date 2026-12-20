using System.Collections.Generic;
using System.Windows;
using AutoMotion.Models;
using Xunit;

namespace AutoMotion.Tests;

/// <summary>Masaüstü simgesini araçla açma kuralları: güvenlik sınıfları, hedef bulma, geri sayım.</summary>
public class DesktopLaunchRulesTests
{
    [Theory]
    [InlineData(@"C:\Users\a\Desktop\rapor.docx", LaunchKind.Safe)]
    [InlineData(@"C:\Users\a\Desktop\resim.PNG", LaunchKind.Safe)]
    [InlineData(@"C:\Users\a\Desktop\Oyun.lnk", LaunchKind.NeedsConfirm)]
    [InlineData(@"C:\Users\a\Desktop\kur.EXE", LaunchKind.NeedsConfirm)]
    [InlineData(@"C:\Users\a\Desktop\Site.url", LaunchKind.NeedsConfirm)]
    [InlineData(@"C:\Users\a\Desktop\temizle.bat", LaunchKind.Blocked)]
    [InlineData(@"C:\Users\a\Desktop\betik.PS1", LaunchKind.Blocked)]
    [InlineData(@"C:\Users\a\Desktop\x.vbs", LaunchKind.Blocked)]
    [InlineData(@"C:\Users\a\Desktop\ayar.reg", LaunchKind.Blocked)]
    [InlineData("", LaunchKind.Blocked)]
    [InlineData("::{20D04FE0-3AEA-1069-A2D8-08002B30309D}", LaunchKind.Safe)]
    public void Classify_sorts_files_by_risk(string path, LaunchKind expected)
    {
        Assert.Equal(expected, DesktopLaunchRules.Classify(path));
    }

    [Fact]
    public void Folders_are_safe_even_with_a_script_like_name()
    {
        Assert.Equal(LaunchKind.Safe, DesktopLaunchRules.Classify(@"C:\Users\a\Desktop\yedek.bat", isDirectory: true));
    }

    [Theory]
    [InlineData(@"C:\Program Files\Oyun\oyun.exe", "", LaunchKind.NeedsConfirm)]
    [InlineData(@"C:\Program Files\Oyun\oyun.exe", "-fullscreen", LaunchKind.NeedsConfirm)]
    [InlineData("", "", LaunchKind.NeedsConfirm)]
    [InlineData(@"C:\Users\a\sil.bat", "", LaunchKind.Blocked)]
    [InlineData(@"C:\Windows\System32\cmd.exe", "/c del *", LaunchKind.Blocked)]
    [InlineData(@"C:\Windows\System32\WindowsPowerShell\v1.0\powershell.exe", "-Command x", LaunchKind.Blocked)]
    [InlineData(@"C:\Windows\System32\cmd.exe", "", LaunchKind.NeedsConfirm)]
    public void Shortcut_targets_that_run_commands_are_blocked(string target, string args, LaunchKind expected)
    {
        Assert.Equal(expected, DesktopLaunchRules.ClassifyShortcutTarget(target, args));
    }

    [Fact]
    public void Internet_shortcut_url_is_read_from_its_section()
    {
        var lines = new[] { "[{000214A0-0000-0000-C000-000000000046}]", "URL=file:///yanlis", "[InternetShortcut]", "URL=https://example.com/a", "IconIndex=0" };
        Assert.Equal("https://example.com/a", DesktopLaunchRules.ReadInternetShortcutUrl(lines));
    }

    [Theory]
    [InlineData("https://example.com", true)]
    [InlineData("HTTP://example.com", true)]
    [InlineData("steam://rungameid/10", true)]
    [InlineData("file:///C:/x.bat", false)]
    [InlineData("ms-settings:", false)]
    [InlineData("", false)]
    [InlineData("example.com", false)]
    public void Only_web_and_steam_urls_are_allowed(string url, bool expected)
    {
        Assert.Equal(expected, DesktopLaunchRules.IsAllowedUrl(url));
    }

    [Theory]
    [InlineData(0.0, 3)]
    [InlineData(0.4, 3)]
    [InlineData(1.0, 2)]
    [InlineData(2.5, 1)]
    [InlineData(3.0, 0)]
    [InlineData(5.0, 0)]
    public void Countdown_shows_whole_seconds(double elapsed, int expected)
    {
        Assert.Equal(expected, DesktopLaunchRules.CountdownLeft(elapsed));
    }

    [Fact]
    public void Horn_sounds_at_start_and_middle_only()
    {
        Assert.True(DesktopLaunchRules.IsHornMoment(-1, 0.08));
        Assert.False(DesktopLaunchRules.IsHornMoment(0.08, 0.16));
        Assert.True(DesktopLaunchRules.IsHornMoment(1.44, 1.52));
        Assert.False(DesktopLaunchRules.IsHornMoment(2.0, 2.08));
    }

    [Fact]
    public void Drop_point_finds_the_icon_under_it()
    {
        var icons = new List<Rect> { new(0, 0, 64, 64), new(100, 0, 64, 64) };
        Assert.Equal(1, DesktopLaunchRules.FindIconAt(icons, new Point(130, 30)));
        Assert.Equal(0, DesktopLaunchRules.FindIconAt(icons, new Point(66, 30)));
        Assert.Equal(-1, DesktopLaunchRules.FindIconAt(icons, new Point(82, 30)));
    }

    [Fact]
    public void Nearest_picks_closest_duplicate()
    {
        var points = new List<Point> { new(0, 0), new(500, 300), new(90, 10) };
        Assert.Equal(2, DesktopLaunchRules.Nearest(points, new Point(100, 0)));
        Assert.Equal(-1, DesktopLaunchRules.Nearest(new List<Point>(), new Point(0, 0)));
    }

    [Fact]
    public void Name_match_handles_hidden_extensions_and_refuses_ambiguity()
    {
        var entries = new[] { @"C:\D\Notlar.txt", @"C:\D\Oyun.lnk", @"C:\D\Rapor.docx", @"C:\D\Rapor.pdf", @"C:\D\Klasor" };
        Assert.Equal(@"C:\D\Oyun.lnk", DesktopLaunchRules.MatchByName("Oyun", entries));
        Assert.Equal(@"C:\D\Notlar.txt", DesktopLaunchRules.MatchByName("Notlar.txt", entries));
        Assert.Equal(@"C:\D\Klasor", DesktopLaunchRules.MatchByName("Klasor", entries));
        Assert.Null(DesktopLaunchRules.MatchByName("Rapor", entries));
        Assert.Null(DesktopLaunchRules.MatchByName("Yok", entries));
    }

    [Fact]
    public void Approval_check_ignores_case()
    {
        var approved = new List<string> { @"C:\Users\a\Desktop\Oyun.lnk" };
        Assert.True(DesktopLaunchRules.IsApproved(approved, @"c:\users\a\desktop\oyun.LNK"));
        Assert.False(DesktopLaunchRules.IsApproved(approved, @"C:\Users\a\Desktop\Baska.lnk"));
    }
}
