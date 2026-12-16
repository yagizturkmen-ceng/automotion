using AutoMotion.Models;
using Xunit;

namespace AutoMotion.Tests;

/// <summary>Komut satırı ayrıştırma: tür/marka okunur, bilinmeyen argümanlar yok sayılır.</summary>
public class CliCommandsTests
{
    [Fact]
    public void Parses_commands_in_order_and_ignores_unknown_args()
    {
        var commands = CliCommands.Parse(new[] { "--add-car", "truck:hauler", "--steam", "--add-car", "--HORN", "--stop", "--resume" });

        Assert.Equal(new[]
        {
            new CliCommand(CliAction.AddCar, "truck", "hauler"),
            new CliCommand(CliAction.AddCar, "car", ""),
            new CliCommand(CliAction.Horn),
            new CliCommand(CliAction.Stop),
            new CliCommand(CliAction.Resume),
        }, commands);
    }
}
