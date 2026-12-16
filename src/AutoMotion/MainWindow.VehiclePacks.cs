using System;
using System.Linq;
using System.Windows;
using AutoMotion.Models;
using AutoMotion.Services;
using Microsoft.Win32;

namespace AutoMotion
{
    /// <summary>Araç paketi kurma ve hazırlama düğmeleri (bkz. <see cref="VehiclePackService"/>).</summary>
    public partial class MainWindow
    {
        private void ImportVehiclePackBtn_Click(object sender, RoutedEventArgs e)
        {
            var dialog = new OpenFileDialog
            {
                Title = Loc.T("dlg.pick_vehicle_pack"),
                Filter = Loc.T("dlg.vehicle_pack_filter") + "|" + VehiclePack.ManifestFileName + ";*.zip"
            };
            if (dialog.ShowDialog() != true) return;

            if (!VehiclePackService.TryInstall(dialog.FileName, out var pack, out string error))
            {
                ShowToast(Loc.T("msg.vehicle_pack_failed", Loc.T(error)));
                return;
            }

            OnVehiclePackInstalled(pack);
        }

        /// <summary>Araç paketi düzenleyicisini açar; oradan kurulan paket de aynı yoldan ekrana çıkar.</summary>
        private void OpenVehiclePackEditorBtn_Click(object sender, RoutedEventArgs e)
        {
            var editor = new Views.VehiclePackEditorWindow { Owner = this };
            editor.PackInstalled += OnVehiclePackInstalled;
            editor.Show();
        }

        private void OnVehiclePackInstalled(VehiclePack pack)
        {
            // Aynı paketin yeni sürümü kurulduysa eski görseller önbellekte kalmasın.
            foreach (var key in vehicleImageCache.Keys.Where(k => k.StartsWith(pack.Folder, StringComparison.OrdinalIgnoreCase)).ToList())
                vehicleImageCache.Remove(key);
            failedImagePaths.RemoveWhere(k => k.StartsWith(pack.Folder, StringComparison.OrdinalIgnoreCase));
            vehicleArtCache.Clear();

            SpawnVehicleOnGround(pack.Type, pack.BrandKey);
            ShowToast(Loc.T("msg.vehicle_pack_added", pack.Name));
        }
    }
}
