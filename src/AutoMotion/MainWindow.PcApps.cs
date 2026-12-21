using System;
using System.Collections.Generic;
using System.Diagnostics;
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
/// Bilgisayar merkezi > Uygulamalar: Başlat menüsündeki uygulamalar, web araması ve kullanıcının
/// hızlı eylemleri. Araç ekranın altındaki Başlat düğmesine sürer, korna çalar ve hedefi açar.
/// Yalnızca kısayol, .exe, klasör ve web adresi açılır (bkz. PcLaunchRules).
/// </summary>
public partial class MainWindow
{
    private const int PcTabWindows = 0, PcTabApps = 1, PcTabMedia = 2, PcTabFiles = 3, PcTabSystem = 4, PcTabAuto = 5;

    /// <summary>Araç bir noktaya sürer, varınca kısa bir gösteri yapar ve işi yapar (uygulama, medya, ...).</summary>
    private sealed class DriveJob
    {
        public Vehicle Vehicle;
        public Point Target;
        public Action Run;
        public Action<Vehicle> Arrive;
        public TimeSpan Timeout;
        public DateTime StartUtc;
        public bool Performing;
    }

    private DriveJob driveJob;
    private List<PcQuickAction> quickActions = new();
    private List<PcQuickAction> startMenuApps;
    private ListBox appsList;
    private WrapPanel quickActionsPanel;

    private sealed record AppEntry(PcQuickAction App)
    {
        public override string ToString() => App.Name;
    }

    // ───────────────────────────────────────────── sürüş işi

    private Vehicle PickNearestVehicle(Point point) => gameCore.AutoMotions
        .Where(v => !v.IsDragged && !v.IsDriven && !v.IsLocked && !v.IsDestroyed)
        .OrderBy(v => Math.Abs(v.X - point.X) + Math.Abs(v.Y - point.Y))
        .FirstOrDefault();

    /// <summary>İşi bir araca verir. Uygun araç yoksa iş hemen yapılır: kullanıcı istedi.</summary>
    private void StartDriveJob(Vehicle vehicle, Point target, Action run, Action<Vehicle> arrive, TimeSpan timeout, string toast)
    {
        vehicle ??= PickNearestVehicle(target);
        if (vehicle == null || vehicle.IsDestroyed || vehicle.IsDriven)
        {
            run();
            return;
        }

        ClearDriveJob();
        if (windowJob?.Vehicle == vehicle) ClearWindowJob();
        vehicle.IsLocked = false;
        vehicle.CustomPath.Clear();
        vehicle.CustomPath.Add(target);
        vehicle.FreeRoamPath = true;
        driveJob = new DriveJob { Vehicle = vehicle, Target = target, Run = run, Arrive = arrive, Timeout = timeout, StartUtc = DateTime.UtcNow };
        if (!string.IsNullOrEmpty(toast)) ShowToast(toast);
        PlayUiClick();
    }

    /// <summary>~1.5 sn'de bir (bkz. UpdatePetContext). Araç takılırsa süre dolunca iş yine yapılır.</summary>
    private void UpdateDriveFlow()
    {
        var job = driveJob;
        if (job == null || job.Performing) return;
        var v = job.Vehicle;

        bool gone = !gameCore.AutoMotions.Contains(v) || v.IsDestroyed || v.IsDragged || v.IsDriven;
        bool late = DateTime.UtcNow - job.StartUtc > job.Timeout;
        if (gone || late)
        {
            ClearDriveJob();
            job.Run();
            return;
        }

        if (WindowButtonRules.Arrived(v.X, v.Y, job.Target))
        {
            job.Performing = true;
            v.CustomPath.Clear();
            job.Arrive?.Invoke(v);
            var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(500) };
            timer.Tick += (s, e) =>
            {
                timer.Stop();
                if (driveJob == job) ClearDriveJob();
                job.Run();
            };
            timer.Start();
            return;
        }

        v.CustomPath.Clear();
        v.CustomPath.Add(job.Target);
        v.FreeRoamPath = true;
    }

    private void ClearDriveJob()
    {
        if (driveJob?.Vehicle is Vehicle v)
        {
            v.FreeRoamPath = false;
            if (v.CustomPath.Count > 0) v.CustomPath.Clear();
        }
        driveJob = null;
    }

    /// <summary>Korna ve aracın üstünde halka şeklinde saçılan ışık.</summary>
    private void HonkBurst(Vehicle v, Color color)
    {
        soundEngine?.PlayHorn(v.Type);
        if (lowEffectsMode) return;
        for (int i = 0; i < 8; i++)
        {
            double a = Math.PI * 2 * i / 8;
            particles.Add(new VehicleParticle
            {
                X = v.X, Y = v.Y - v.Height / 2,
                VelocityX = Math.Cos(a) * 2, VelocityY = Math.Sin(a) * 2 - 1,
                Size = Random.Shared.Next(4, 8), Opacity = 1,
                Color = color
            });
        }
    }

    // ───────────────────────────────────────────── uygulama başlatma

    private bool StartLaunchJob(Vehicle vehicle, PcQuickAction app)
    {
        string target = (app?.Target ?? "").Trim();
        bool web = PcLaunchRules.IsWebUrl(target);
        if (!PcLaunchRules.IsAllowedTarget(target, Directory.Exists) || (!web && !File.Exists(target) && !Directory.Exists(target)))
        {
            ShowToast(Loc.T("msg.app_missing"));
            return false;
        }

        // Araç ekranın altındaki Başlat düğmesine gider.
        var point = new Point(RenderCanvas.ActualWidth / 2, RenderCanvas.ActualHeight - 20);
        StartDriveJob(vehicle, point, () => OpenLaunchTarget(target), v => HonkBurst(v, Color.FromRgb(0xFB, 0xCA, 0x1F)),
            WindowButtonRules.Timeout, Loc.T("msg.app_on_way", app.Name));
        return true;
    }

    private void OpenLaunchTarget(string target)
    {
        if (!PcLaunchRules.IsAllowedTarget(target, Directory.Exists)) return;
        try
        {
            Process.Start(new ProcessStartInfo(target) { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            ShowToast(Loc.T("msg.app_failed", ex.Message));
        }
    }

    // ───────────────────────────────────────────── kayıt

    private void ApplyQuickActionPreferences(AppSettings prefs) =>
        quickActions = PcLaunchRules.Clean(prefs.QuickActions, Directory.Exists);

    private void SaveQuickActions()
    {
        quickActions = PcLaunchRules.Clean(quickActions, Directory.Exists);
        settings.Current.QuickActions = quickActions.Select(a => new PcQuickAction { Name = a.Name, Target = a.Target }).ToList();
        settings.Save();
        RefreshQuickActionsPanel();
    }

    private void AddQuickAction(string name, string target)
    {
        if (!PcLaunchRules.IsAllowedTarget(target, Directory.Exists)) return;
        if (quickActions.Count >= PcLaunchRules.MaxQuickActions)
        {
            ShowToast(Loc.T("msg.quick_full", PcLaunchRules.MaxQuickActions));
            return;
        }
        quickActions.Add(new PcQuickAction { Name = name, Target = target });
        SaveQuickActions();
        ShowToast(Loc.T("msg.quick_added", name));
    }

    // ───────────────────────────────────────────── Başlat menüsü

    private List<PcQuickAction> LoadStartMenuApps()
    {
        var found = new Dictionary<string, PcQuickAction>(StringComparer.OrdinalIgnoreCase);
        string[] roots =
        {
            Environment.GetFolderPath(Environment.SpecialFolder.CommonStartMenu),
            Environment.GetFolderPath(Environment.SpecialFolder.StartMenu),
        };
        foreach (var root in roots.Where(r => !string.IsNullOrEmpty(r) && Directory.Exists(r)))
        {
            try
            {
                foreach (var file in Directory.EnumerateFiles(root, "*.*", SearchOption.AllDirectories))
                {
                    string ext = Path.GetExtension(file).ToLowerInvariant();
                    if (ext != ".lnk" && ext != ".url" && ext != ".appref-ms") continue;
                    if (!PcLaunchRules.IsListedShortcut(file)) continue;
                    string name = Path.GetFileNameWithoutExtension(file);
                    found.TryAdd(name, new PcQuickAction { Name = name, Target = file });
                    if (found.Count >= 600) break;
                }
            }
            catch
            {
                // Erişilemeyen alt klasörler atlanır.
            }
        }
        return found.Values.OrderBy(a => a.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
    }

    // ───────────────────────────────────────────── merkez sekmesi

    private Vehicle SelectedMenuVehicle() => (windowMenuVehicle?.SelectedItem as VehicleEntry)?.Vehicle;

    private UIElement BuildAppsTab()
    {
        var body = new StackPanel();

        body.Children.Add(MenuHeader("apps.quick"));
        quickActionsPanel = new WrapPanel();
        body.Children.Add(quickActionsPanel);
        RefreshQuickActionsPanel();

        body.Children.Add(MenuHeader("apps.apps"));
        var search = new TextBox { FontSize = 9, Margin = new Thickness(0, 0, 0, 4) };
        if (TryFindResource("ModernTextBox") is Style tbStyle) search.Style = tbStyle;
        System.Windows.Automation.AutomationProperties.SetName(search, Loc.T("apps.search"));
        body.Children.Add(search);
        appsList = MenuList(150);
        body.Children.Add(appsList);
        search.TextChanged += (s, e) => FillAppsList(search.Text);
        appsList.MouseDoubleClick += (s, e) => { if (appsList.SelectedItem is AppEntry a) StartLaunchJob(SelectedMenuVehicle(), a.App); };

        var appButtons = new WrapPanel { Margin = new Thickness(0, 4, 0, 0) };
        appButtons.Children.Add(MenuButton("apps.open", (s, e) =>
        {
            if (appsList.SelectedItem is AppEntry a) StartLaunchJob(SelectedMenuVehicle(), a.App);
        }));
        appButtons.Children.Add(MenuButton("apps.add_quick", (s, e) =>
        {
            if (appsList.SelectedItem is AppEntry a) AddQuickAction(a.App.Name, a.App.Target);
        }));
        appButtons.Children.Add(MenuButton("apps.add_folder", (s, e) =>
        {
            var dialog = new Microsoft.Win32.OpenFolderDialog { Title = Loc.T("apps.add_folder") };
            if (dialog.ShowDialog(windowMenu) == true && Directory.Exists(dialog.FolderName))
                AddQuickAction(Path.GetFileName(dialog.FolderName.TrimEnd('\\')) is { Length: > 0 } n ? n : dialog.FolderName, dialog.FolderName);
        }));
        body.Children.Add(appButtons);

        body.Children.Add(MenuHeader("apps.web"));
        var web = new TextBox { FontSize = 9, Margin = new Thickness(0, 0, 0, 4) };
        if (TryFindResource("ModernTextBox") is Style webStyle) web.Style = webStyle;
        System.Windows.Automation.AutomationProperties.SetName(web, Loc.T("apps.web"));
        body.Children.Add(web);
        var webButtons = new WrapPanel();
        void OpenWeb()
        {
            string url = PcLaunchRules.SearchUrl(web.Text);
            if (url.Length > 0) StartLaunchJob(SelectedMenuVehicle(), new PcQuickAction { Name = web.Text.Trim(), Target = url });
        }
        web.KeyDown += (s, e) => { if (e.Key == System.Windows.Input.Key.Enter) OpenWeb(); };
        webButtons.Children.Add(MenuButton("apps.web_go", (s, e) => OpenWeb()));
        webButtons.Children.Add(MenuButton("apps.add_quick", (s, e) =>
        {
            string url = PcLaunchRules.SearchUrl(web.Text);
            if (url.Length > 0) AddQuickAction(web.Text.Trim(), url);
        }));
        body.Children.Add(webButtons);
        body.Children.Add(MenuNote("apps.note"));

        startMenuApps ??= LoadStartMenuApps();
        FillAppsList("");
        return body;
    }

    private void FillAppsList(string filter)
    {
        if (appsList == null || startMenuApps == null) return;
        string f = (filter ?? "").Trim();
        appsList.Items.Clear();
        foreach (var app in startMenuApps.Where(a => f.Length == 0 || a.Name.Contains(f, StringComparison.CurrentCultureIgnoreCase)).Take(200))
            appsList.Items.Add(new AppEntry(app));
    }

    private void RefreshQuickActionsPanel()
    {
        if (quickActionsPanel == null) return;
        quickActionsPanel.Children.Clear();
        if (quickActions.Count == 0)
        {
            quickActionsPanel.Children.Add(MenuNote("apps.quick_empty"));
            return;
        }
        foreach (var action in quickActions.ToList())
        {
            var a = action;
            var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 6, 0) };
            var run = MenuButton("apps.open", (s, e) => StartLaunchJob(SelectedMenuVehicle(), a));
            run.Content = a.Name;
            run.Margin = new Thickness(0, 0, 2, 6);
            run.ToolTip = a.Target;
            var remove = MenuButton("apps.remove_quick", (s, e) => { quickActions.Remove(a); SaveQuickActions(); });
            remove.Content = "X";
            remove.Margin = new Thickness(0, 0, 0, 6);
            remove.ToolTip = Loc.T("apps.remove_quick");
            remove.SetResourceReference(Control.BackgroundProperty, "LightBgBrush");
            row.Children.Add(run);
            row.Children.Add(remove);
            quickActionsPanel.Children.Add(row);
        }
    }
}
