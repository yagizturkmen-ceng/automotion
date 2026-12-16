using System.Collections.Generic;
using System.Linq;
using AutoMotion.Models;
using AutoMotion.Services;

namespace AutoMotion
{
    public partial class MainWindow
    {
        /// <summary>Komut satırından (ya da ikinci bir örnekten iletilen) komutları uygular.</summary>
        public void RunCliCommands(IReadOnlyList<CliCommand> commands)
        {
            foreach (var command in commands)
            {
                switch (command.Action)
                {
                    case CliAction.AddCar:
                        var brands = VehicleVisuals.BrandsFor(command.Type);
                        if (brands.Count == 0)
                        {
                            ShowToast(Loc.T("msg.cli_unknown_vehicle", command.Type));
                            break;
                        }
                        string brand = brands.Contains(command.Brand)
                            ? command.Brand
                            : brands[System.Random.Shared.Next(brands.Count)];
                        SpawnVehicleOnGround(command.Type, brand);
                        break;
                    case CliAction.Horn:
                        var vehicle = selectedVehicle ?? gameCore.AutoMotions.FirstOrDefault();
                        if (vehicle != null) soundEngine.PlayHorn(vehicle.Type);
                        break;
                    case CliAction.Stop:
                        gameCore.IsPaused = true;
                        ShowToast(Loc.T("msg.cli_paused"));
                        break;
                    case CliAction.Resume:
                        gameCore.IsPaused = false;
                        ShowToast(Loc.T("msg.cli_resumed"));
                        break;
                }
            }
        }
    }
}
