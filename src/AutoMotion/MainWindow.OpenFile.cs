using System;
using System.Linq;
using System.Windows;
using System.Windows.Threading;
using AutoMotion.Models;
using AutoMotion.Services;

namespace AutoMotion;

public partial class MainWindow
{
    private string openFilePath;
    private string openFileName;
    private Vehicle openFileVehicle;
    private DispatcherTimer openFileSkidTimer;

    /// <summary>Tepsi menüsünden seçilen dosya için pet ikonun üstüne gider.</summary>
    private void ShowFileForPet()
    {
        var dialog = new Microsoft.Win32.OpenFileDialog
        {
            Title = Loc.T("pet.open_file_title"),
            CheckFileExists = true,
        };
        if (dialog.ShowDialog() != true) return;

        if (!OpenFileRules.IsSafeToOpen(dialog.FileName))
        {
            ShowToast(Loc.T("pet.open_file_unsafe"));
            return;
        }

        openFilePath = dialog.FileName;
        openFileName = System.IO.Path.GetFileName(dialog.FileName);
        ShowToast(Loc.T("pet.open_file_start"));
    }

    /// <summary>1.5 sn'lik bağlam kontrolünden çağrılır: ikona gitme, patinaj, açma.</summary>
    private void UpdateOpenFileFlow()
    {
        if (openFilePath == null) return;

        if (openFileVehicle == null)
        {
            // Gezgin bilinen uzantıları varsayılan olarak gizler; simge etiketi uzantısız olabilir.
            string nameWithoutExtension = System.IO.Path.GetFileNameWithoutExtension(openFileName);
            var icon = lastDesktopIcons.FirstOrDefault(i =>
                string.Equals(i.Name, openFileName, StringComparison.OrdinalIgnoreCase)
                || string.Equals(i.Name, nameWithoutExtension, StringComparison.OrdinalIgnoreCase));
            if (icon.Name == null)
            {
                ShowToast(Loc.T("pet.open_file_not_on_desktop", openFileName));
                ClearOpenFileRequest();
                return;
            }

            var vehicle = gameCore.AutoMotions.FirstOrDefault(v =>
                !v.IsDragged && !v.IsFlying && !v.IsDriven && v.EdgeSide == 0 && v.CustomPath.Count == 0);
            if (vehicle == null) return;

            var target = OpenFileRules.DriveTarget(icon, Left, Top, vehicle.Height / 2.0);
            vehicle.CustomPath.Clear();
            vehicle.CustomPath.Add(target);
            vehicle.FreeRoamPath = true;
            openFileVehicle = vehicle;
            return;
        }

        // Araç filodan çıkarıldıysa (silme, temizleme, kayıt yükleme) artık güncellenmez; isteği
        // bırakmazsak özellik oturum boyunca kilitli kalıyordu.
        if (!gameCore.AutoMotions.Contains(openFileVehicle)
            || openFileVehicle.IsDestroyed || openFileVehicle.IsDragged || openFileVehicle.IsDriven)
        {
            ClearOpenFileRequest();
            return;
        }

        if (openFileVehicle.CustomPath.Count == 0 && openFileSkidTimer == null)
        {
            StartOpenFileBurnout();
        }
    }

    /// <summary>Kısa süre patinaj izi bırakır, sonra dosyayı açar.</summary>
    private void StartOpenFileBurnout()
    {
        var vehicle = openFileVehicle;
        int ticks = 0;
        openFileSkidTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(80) };
        openFileSkidTimer.Tick += (s, e) =>
        {
            SpawnSkidMark(vehicle);
            ticks++;
            if (ticks < 15) return;

            openFileSkidTimer.Stop();
            string path = openFilePath;
            try
            {
                if (path != null && OpenFileRules.IsSafeToOpen(path) && System.IO.File.Exists(path))
                {
                    System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(path) { UseShellExecute = true });
                }
            }
            catch
            {
                // Dosyanın varsayılan uygulaması yoksa sessizce vazgeç.
            }
            ClearOpenFileRequest();
        };
        openFileSkidTimer.Start();
    }

    private void ClearOpenFileRequest()
    {
        if (openFileVehicle != null) openFileVehicle.FreeRoamPath = false;
        openFileSkidTimer?.Stop();
        openFileSkidTimer = null;
        openFilePath = null;
        openFileName = null;
        openFileVehicle = null;
    }
}
