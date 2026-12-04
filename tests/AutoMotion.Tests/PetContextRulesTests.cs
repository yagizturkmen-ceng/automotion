using AutoMotion.Models;
using Xunit;

namespace AutoMotion.Tests;

/// <summary>Tam ekran algılama ve IDE tepki anahtarları (pet bağlam kuralları).</summary>
public class PetContextRulesTests
{
    [Fact]
    public void Fullscreen_window_matching_screen_is_detected()
    {
        Assert.True(PetContextRules.IsFullscreen(0, 0, 1920, 1080, 1920, 1080));
        Assert.True(PetContextRules.IsFullscreen(-1, 0, 1921, 1081, 1920, 1080)); // tolerans içinde
    }

    [Fact]
    public void Maximized_window_with_taskbar_is_not_fullscreen()
    {
        Assert.False(PetContextRules.IsFullscreen(0, 0, 1920, 1032, 1920, 1080));
        Assert.False(PetContextRules.IsFullscreen(0, 0, 1920, 1080, 0, 0));
    }

    [Fact]
    public void Known_ide_processes_map_to_reaction_keys()
    {
        Assert.Equal("pet.ide.visual_studio", PetContextRules.IdeReactionKey("devenv"));
        Assert.Equal("pet.ide.vscode", PetContextRules.IdeReactionKey("Code"));
        Assert.Equal("", PetContextRules.IdeReactionKey("notepad"));
    }

    [Fact]
    public void Sleep_is_announced_once_after_idle_threshold_and_not_while_driving()
    {
        Assert.False(PetContextRules.ShouldAnnounceSleep(4, false, false));
        Assert.True(PetContextRules.ShouldAnnounceSleep(6, false, false));
        Assert.False(PetContextRules.ShouldAnnounceSleep(6, false, true));
        Assert.False(PetContextRules.ShouldAnnounceSleep(6, true, false));
    }
}
