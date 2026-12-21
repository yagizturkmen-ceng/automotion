using AutoMotion.Models;
using Xunit;

namespace AutoMotion.Tests;

/// <summary>Uygulama başlatma: izinli hedefler, arama adresi ve hızlı eylem temizliği.</summary>
public class PcLaunchRulesTests
{
    [Fact]
    public void Targets_search_and_cleanup()
    {
        Assert.True(PcLaunchRules.IsAllowedTarget("https://example.com"));
        Assert.True(PcLaunchRules.IsAllowedTarget(@"C:\Apps\Tool.lnk"));
        Assert.False(PcLaunchRules.IsAllowedTarget(@"C:\Apps\run.bat"));
        Assert.False(PcLaunchRules.IsAllowedTarget("cmd /c del x"));
        Assert.False(PcLaunchRules.IsAllowedTarget("javascript:alert(1)"));
        Assert.True(PcLaunchRules.IsAllowedTarget(@"C:\Users\x\Docs", _ => true));

        Assert.Equal("https://example.com", PcLaunchRules.SearchUrl(" https://example.com "));
        Assert.Equal("https://www.google.com/search?q=bmw%20m5", PcLaunchRules.SearchUrl("bmw m5"));

        Assert.False(PcLaunchRules.IsListedShortcut("Uninstall Foo.lnk"));
        Assert.True(PcLaunchRules.IsListedShortcut("Notepad.lnk"));

        var cleaned = PcLaunchRules.Clean(new[]
        {
            new PcQuickAction { Name = "Site", Target = "https://example.com" },
            new PcQuickAction { Name = "Again", Target = "https://EXAMPLE.com" },
            new PcQuickAction { Name = "Bad", Target = "cmd.exe /c x" },
            new PcQuickAction { Name = "", Target = "https://a.com" },
        });
        Assert.Single(cleaned);
    }
}
