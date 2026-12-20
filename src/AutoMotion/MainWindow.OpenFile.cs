using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using AutoMotion.Models;
using AutoMotion.Services;

namespace AutoMotion;

/// <summary>
/// Masaüstü simgesini araçla açma: hedef tepsi menüsünden, halka menüden ya da aracı simgenin
/// üstüne bırakarak verilir. Araç simgeye gider, 3 sn geri sayım boyunca patinaj atar ya da korna
/// çalar, sonra öğeyi açar. Geri sayımda Esc ya da aracı tutmak açmayı iptal eder.
/// </summary>
public partial class MainWindow
{
    private string openFilePath;
    private string openFileName;
    private Vehicle openFileVehicle;
    private Vehicle openFilePreferredVehicle;
    private Rect openFileTargetRect;
    private DispatcherTimer openFileSkidTimer;
    private TextBlock openCountdownLabel;
    private bool desktopOpenWithHorn;

    /// <summary>Tepsi menüsünden seçilen dosya için pet ikonun üstüne gider.</summary>
    private void ShowFileForPet()
    {
        var dialog = new Microsoft.Win32.OpenFileDialog
        {
            Title = Loc.T("pet.open_file_title"),
            CheckFileExists = true,
            DereferenceLinks = false,
        };
        if (dialog.ShowDialog() != true) return;

        RequestDesktopOpen(dialog.FileName, Path.GetFileName(dialog.FileName), null);
    }

    /// <summary>
    /// Açma isteğini doğrular: betikler reddedilir, uygulama ve kısayollar onay listesinde
    /// değilse sorulur. Onaylanınca araç yola çıkar.
    /// </summary>
    private void RequestDesktopOpen(string path, string label, Vehicle preferred)
    {
        if (openFilePath != null) ClearOpenFileRequest();

        var kind = ClassifyForLaunch(path);
        if (kind == LaunchKind.Blocked)
        {
            ShowToast(Loc.T("pet.open_file_unsafe"));
            return;
        }

        if (kind == LaunchKind.NeedsConfirm
            && !DesktopLaunchRules.IsApproved(settings.Current.ApprovedDesktopLaunches, path))
        {
            var answer = MessageBox.Show(this,
                Loc.T("pet.open_app_confirm", label),
                Loc.T("pet.open_app_confirm_title"),
                MessageBoxButton.YesNoCancel, MessageBoxImage.Question, MessageBoxResult.Cancel);
            if (answer != MessageBoxResult.Yes && answer != MessageBoxResult.No)
            {
                ShowToast(Loc.T("pet.open_cancelled"));
                return;
            }
            if (answer == MessageBoxResult.Yes)
            {
                settings.Current.ApprovedDesktopLaunches ??= new List<string>();
                settings.Current.ApprovedDesktopLaunches.Add(path);
                settings.Save();
            }
        }

        openFilePath = path;
        openFileName = label;
        openFilePreferredVehicle = preferred;
        ShowToast(Loc.T("pet.open_file_start"));
        UpdateOpenFileFlow();
    }

    /// <summary>Dosya sisteminden de bakarak sınıflandırır: kısayolun hedefi ve .url adresi denetlenir.</summary>
    private static LaunchKind ClassifyForLaunch(string path)
    {
        if (string.IsNullOrWhiteSpace(path)) return LaunchKind.Blocked;
        if (DesktopLaunchRules.IsShellFolder(path)) return LaunchKind.Safe;

        bool isDirectory = Directory.Exists(path);
        var kind = DesktopLaunchRules.Classify(path, isDirectory);
        if (kind == LaunchKind.Blocked || isDirectory) return kind;
        if (!File.Exists(path)) return LaunchKind.Blocked;

        string ext = Path.GetExtension(path);
        if (string.Equals(ext, ".lnk", StringComparison.OrdinalIgnoreCase))
        {
            var (target, args) = DesktopShell.ResolveShortcut(path);
            if (DesktopLaunchRules.ClassifyShortcutTarget(target, args) == LaunchKind.Blocked) return LaunchKind.Blocked;
        }
        else if (string.Equals(ext, ".url", StringComparison.OrdinalIgnoreCase))
        {
            string url;
            try { url = DesktopLaunchRules.ReadInternetShortcutUrl(File.ReadLines(path)); }
            catch { url = null; }
            if (!DesktopLaunchRules.IsAllowedUrl(url)) return LaunchKind.Blocked;
        }
        return kind;
    }

    /// <summary>1.5 sn'lik bağlam kontrolünden ve istek anında çağrılır: simgeyi bul, araca rota ver.</summary>
    private void UpdateOpenFileFlow()
    {
        if (openFilePath == null) return;

        if (openFileVehicle == null)
        {
            var found = FindIconFor(openFilePath, openFileName);
            if (found == null)
            {
                ShowToast(Loc.T("pet.open_file_not_on_desktop", openFileName));
                ClearOpenFileRequest();
                return;
            }

            var vehicle = PickOpenVehicle();
            if (vehicle == null) return;

            var dpi = VisualTreeHelper.GetDpi(this);
            openFileTargetRect = DesktopIconRules.ToLocal(found.Value.Bounds, dpi.DpiScaleX, dpi.DpiScaleY, Left, Top);
            var target = OpenFileRules.DriveTarget(openFileTargetRect, vehicle.Height / 2.0);
            vehicle.IsFlying = false;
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
            CancelDesktopOpen();
            return;
        }

        if (openFileVehicle.CustomPath.Count == 0 && openFileSkidTimer == null)
        {
            StartOpenCountdown();
        }
    }

    /// <summary>Kullanıcının seçtiği araç uygunsa o, değilse boştaki ilk araç.</summary>
    private Vehicle PickOpenVehicle()
    {
        var preferred = openFilePreferredVehicle;
        if (preferred != null && gameCore.AutoMotions.Contains(preferred)
            && !preferred.IsDestroyed && !preferred.IsDragged && !preferred.IsDriven)
        {
            // Duvara tırmanmış araç önce yere inmeli; bir sonraki kontrolde tekrar denenir.
            return preferred.EdgeSide == 0 ? preferred : null;
        }

        return gameCore.AutoMotions.FirstOrDefault(v =>
            !v.IsDragged && !v.IsFlying && !v.IsDriven && !v.IsDestroyed && v.EdgeSide == 0 && v.CustomPath.Count == 0);
    }

    /// <summary>Önce gerçek yola, bulunamazsa görünen ada göre simgeyi bulur.</summary>
    private DesktopIcon? FindIconFor(string path, string label)
    {
        var icons = DesktopIconsWithPaths();
        foreach (var icon in icons)
        {
            if (icon.Path != null && string.Equals(icon.Path, path, StringComparison.OrdinalIgnoreCase)) return icon;
        }

        // Gezgin bilinen uzantıları varsayılan olarak gizler; simge etiketi uzantısız olabilir.
        bool shellFolder = DesktopLaunchRules.IsShellFolder(path);
        string fileName = shellFolder ? label : Path.GetFileName(path);
        string stem = shellFolder ? label : Path.GetFileNameWithoutExtension(path);
        foreach (var icon in icons)
        {
            if (icon.Path != null) continue;
            if (string.Equals(icon.Name, fileName, StringComparison.OrdinalIgnoreCase)
                || string.Equals(icon.Name, stem, StringComparison.OrdinalIgnoreCase))
                return icon;
        }
        return null;
    }

    /// <summary>
    /// Son taranan simgelere gerçek yollarını ekler: önce kabuğun masaüstü görünümünden (aynı adlı
    /// simgeler konuma göre ayrılır), olmazsa masaüstü klasörlerindeki dosya adlarından.
    /// </summary>
    private List<DesktopIcon> DesktopIconsWithPaths()
    {
        var icons = lastDesktopIcons;
        var result = new List<DesktopIcon>(icons.Count);
        if (icons.Count == 0) return result;

        var shellItems = DesktopShell.ReadItems();
        var origin = shellItems.Count > 0 ? DesktopShell.ListViewOrigin() : (X: 0, Y: 0);
        List<string> entries = null;

        foreach (var icon in icons)
        {
            string path;
            var same = shellItems.Where(s => string.Equals(s.DisplayName, icon.Name, StringComparison.OrdinalIgnoreCase)).ToList();
            if (same.Count == 1)
            {
                path = same[0].Path;
            }
            else if (same.Count > 1)
            {
                var points = same.Select(s => new Point(s.X + origin.X, s.Y + origin.Y)).ToList();
                path = same[DesktopLaunchRules.Nearest(points, icon.Bounds.TopLeft)].Path;
            }
            else
            {
                entries ??= ListDesktopEntries();
                path = DesktopLaunchRules.MatchByName(icon.Name, entries);
            }
            result.Add(icon with { Path = path });
        }
        return result;
    }

    private static List<string> ListDesktopEntries()
    {
        var entries = new List<string>();
        foreach (var folder in new[] { Environment.SpecialFolder.DesktopDirectory, Environment.SpecialFolder.CommonDesktopDirectory })
        {
            try
            {
                string dir = Environment.GetFolderPath(folder);
                if (!string.IsNullOrEmpty(dir) && Directory.Exists(dir))
                    entries.AddRange(Directory.EnumerateFileSystemEntries(dir));
            }
            catch
            {
                // Erişilemeyen klasör atlanır.
            }
        }
        return entries;
    }

    /// <summary>Simgeye varınca 3 sn geri sayım: patinaj izi ya da korna ve selektör, sonra açma.</summary>
    private void StartOpenCountdown()
    {
        var vehicle = openFileVehicle;
        var started = DateTime.UtcNow;
        double previous = -1;
        int ticks = 0;
        ShowOpenCountdownLabel(vehicle);

        openFileSkidTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(80) };
        openFileSkidTimer.Tick += (s, e) =>
        {
            if (openFilePath == null || !gameCore.AutoMotions.Contains(vehicle)
                || vehicle.IsDestroyed || vehicle.IsDragged || vehicle.IsDriven)
            {
                CancelDesktopOpen();
                return;
            }

            double elapsed = (DateTime.UtcNow - started).TotalSeconds;
            if (desktopOpenWithHorn)
            {
                if (DesktopLaunchRules.IsHornMoment(previous, elapsed))
                {
                    soundEngine.PlayHorn(vehicle.Type);
                    vehicle.PulseHeadlights(1.0);
                }
            }
            else if (ticks++ % 2 == 0)
            {
                SpawnSkidMark(vehicle);
            }
            previous = elapsed;

            int left = DesktopLaunchRules.CountdownLeft(elapsed);
            if (openCountdownLabel != null) openCountdownLabel.Text = left.ToString();
            if (left > 0) return;

            string path = openFilePath;
            ClearOpenFileRequest();
            LaunchDesktopTarget(path);
        };
        openFileSkidTimer.Start();
    }

    private void ShowOpenCountdownLabel(Vehicle vehicle)
    {
        RemoveOpenCountdownLabel();
        openCountdownLabel = new TextBlock
        {
            Text = ((int)DesktopLaunchRules.CountdownSeconds).ToString(),
            FontSize = 26,
            FontWeight = FontWeights.Bold,
            Foreground = Brushes.White,
            IsHitTestVisible = false,
            Effect = new System.Windows.Media.Effects.DropShadowEffect { BlurRadius = 6, ShadowDepth = 0, Opacity = 0.9 },
        };
        double centerX = openFileTargetRect.Left + openFileTargetRect.Width / 2;
        Canvas.SetLeft(openCountdownLabel, centerX - 8);
        Canvas.SetTop(openCountdownLabel, openFileTargetRect.Top - vehicle.Height - 44);
        RenderCanvas.Children.Add(openCountdownLabel);
    }

    private void RemoveOpenCountdownLabel()
    {
        if (openCountdownLabel != null) RenderCanvas.Children.Remove(openCountdownLabel);
        openCountdownLabel = null;
    }

    /// <summary>Açmadan hemen önce yeniden denetler (geri sayımda dosya değişmiş olabilir).</summary>
    private void LaunchDesktopTarget(string path)
    {
        if (ClassifyForLaunch(path) == LaunchKind.Blocked)
        {
            ShowToast(Loc.T("pet.open_file_unsafe"));
            return;
        }

        try
        {
            var start = DesktopLaunchRules.IsShellFolder(path)
                ? new System.Diagnostics.ProcessStartInfo("explorer.exe", path) { UseShellExecute = true }
                : new System.Diagnostics.ProcessStartInfo(path) { UseShellExecute = true };
            System.Diagnostics.Process.Start(start);
        }
        catch
        {
            // Dosyanın varsayılan uygulaması yoksa sessizce vazgeç.
        }
    }

    /// <summary>Aracı bir simgenin üstüne yavaşça bırakınca o simge hedef olur (yalnız masaüstü modunda).</summary>
    private void TryTargetIconUnder(Vehicle vehicle, Point canvasPoint)
    {
        if (!desktopModeEnabled || vehicle == null) return;
        if (Math.Abs(vehicle.VelocityX) > DesktopLaunchRules.MaxDropSpeed
            || Math.Abs(vehicle.VelocityY) > DesktopLaunchRules.MaxDropSpeed) return;

        var icons = lastDesktopIcons;
        if (icons.Count == 0) return;
        var dpi = VisualTreeHelper.GetDpi(this);
        var local = icons.Select(i => DesktopIconRules.ToLocal(i.Bounds, dpi.DpiScaleX, dpi.DpiScaleY, Left, Top)).ToList();
        int index = DesktopLaunchRules.FindIconAt(local, canvasPoint);
        if (index < 0) return;

        // Bırakma olayı bitsin diye istek bir sonraki adımda işlenir (onay penceresi açılabilir).
        Dispatcher.BeginInvoke(new Action(() => RequestOpenForIcon(index, vehicle)), DispatcherPriority.Background);
    }

    private void RequestOpenForIcon(int index, Vehicle vehicle)
    {
        var icons = DesktopIconsWithPaths();
        if (index >= icons.Count) return;
        var icon = icons[index];
        if (string.IsNullOrEmpty(icon.Path))
        {
            ShowToast(Loc.T("pet.open_file_no_path", icon.Name));
            return;
        }
        RequestDesktopOpen(icon.Path, icon.Name, vehicle);
    }

    /// <summary>Halka menüdeki "Masaüstünden aç": masaüstü simgelerinin listesi.</summary>
    private void ShowDesktopOpenMenu(Vehicle vehicle)
    {
        var icons = DesktopIconsWithPaths()
            .Where(i => !string.IsNullOrEmpty(i.Path) && !string.IsNullOrWhiteSpace(i.Name))
            .OrderBy(i => i.Name, StringComparer.CurrentCultureIgnoreCase)
            .ToList();
        if (icons.Count == 0)
        {
            ShowToast(Loc.T("pet.open_no_icons"));
            return;
        }

        var menu = new ContextMenu { Placement = System.Windows.Controls.Primitives.PlacementMode.MousePoint };
        foreach (var icon in icons.Take(60))
        {
            var chosen = icon;
            var item = new MenuItem { Header = chosen.Name };
            item.Click += (s, e) => RequestDesktopOpen(chosen.Path, chosen.Name, vehicle);
            menu.Items.Add(item);
        }
        menu.IsOpen = true;
    }

    /// <summary>Kullanıcı iptal etti (Esc, aracı tuttu) ya da araç ortadan kalktı.</summary>
    private void CancelDesktopOpen()
    {
        if (openFilePath == null) return;
        ClearOpenFileRequest();
        ShowToast(Loc.T("pet.open_cancelled"));
    }

    private void ClearOpenFileRequest()
    {
        if (openFileVehicle != null)
        {
            openFileVehicle.FreeRoamPath = false;
            openFileVehicle.CustomPath.Clear();
        }
        openFileSkidTimer?.Stop();
        openFileSkidTimer = null;
        RemoveOpenCountdownLabel();
        openFilePath = null;
        openFileName = null;
        openFileVehicle = null;
        openFilePreferredVehicle = null;
    }

    private void DesktopOpenHornCheckBox_Click(object sender, RoutedEventArgs e)
    {
        desktopOpenWithHorn = DesktopOpenHornCheckBox.IsChecked == true;
        settings.Current.DesktopOpenWithHorn = desktopOpenWithHorn;
        settings.Save();
        PlayUiClick();
    }

    private void ResetDesktopApprovalsBtn_Click(object sender, RoutedEventArgs e)
    {
        settings.Current.ApprovedDesktopLaunches = new List<string>();
        settings.Save();
        PlayUiClick();
        ShowToast(Loc.T("msg.acma_izinleri_sifirlandi"));
    }

    private void ApplyDesktopOpenPreferences(AppSettings prefs)
    {
        desktopOpenWithHorn = prefs.DesktopOpenWithHorn;
        if (DesktopOpenHornCheckBox != null) DesktopOpenHornCheckBox.IsChecked = desktopOpenWithHorn;
    }
}
