using AutoMotion.Models;
using Xunit;

namespace AutoMotion.Tests;

public class GamepadMappingTests
{
    [Fact]
    public void DriveAxes_TetikGazCubukYon_OluBolgeYokSayilir()
    {
        var idle = new GamepadState(true, 0, 0, 0, 3000, -3000);
        Assert.Equal((0.0, 0.0), GamepadMapping.DriveAxes(idle));

        var (vertical, horizontal) = GamepadMapping.DriveAxes(new GamepadState(true, 0, 0, 255, -32767, 0));
        Assert.Equal(1.0, vertical, 3);
        Assert.Equal(-1.0, horizontal, 3);

        Assert.Equal(GamepadMapping.A, GamepadMapping.Pressed(GamepadMapping.A | GamepadMapping.B, GamepadMapping.B));
    }
}
