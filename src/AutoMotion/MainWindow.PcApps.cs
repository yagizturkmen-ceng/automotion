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
    private const int PcTabWindows = 0, PcTabApps = 1, PcTabAuto = 2;

    private sealed class LaunchJob
    {
        public Vehicle Vehicle;
        public Point Target;
        public string LaunchTarget;
        public DateTime StartUtc;
        public bool Performing;
    }

    private LaunchJob launchJob;
    private List<QuickAction> quickActions = new();
    private List<QuickAction> startMenuApps;
    private ListBox appsList;
    private WrapPanel quickActionsPanel;

    private sealed record AppEntry(QuickAction App)
    {
        public override string ToString() => App.Name;
    }

    // ───────────────────────────────────────────── başlatma akışı

    private bool StartLaunchJob(Vehicle vehicle, QuickAction app)
    {
        string target = (app?.Target ?? "").Trim();
        bool web = PcLaunchRules.IsWebUrl(target);
        if (!PcLaunchRules.IsAllowedTarget(target, Directory.Exists) || (!web && !File.Exists(target) && !Directory.Exists(target)))
        {
            ShowToast(Loc.T("msg.app_missing"));
            return false;
        }

        var point = new Point(RenderCanvas.ActualWidth / 2, RenderCanvas.ActualHeight - 20);
        vehicle ??= gameCore.AutoMotions
            .Where(v => !v.IsDragged && !v.IsDriven && !v.IsLocked && !v.IsDestroyed)
            .OrderBy(v => Math.Abs(v.X - point.X) + Math.Abs(v.Y - point.Y))
            .FirstOrDefault();
        if (vehicle == null || vehicle.IsDestroyed || vehicle.IsDriven)
        {
            // Araç yoksa iş yine yapılır: kullanıcı açmak istedi.
            OpenLaunchTarget(target);
            return true;
        }

        ClearLaunchJob();
        if (windowJob?.Vehicle == vehicle) ClearWindowJob();
        vehicle.IsLocked = false;
        vehicle.CustomPath.Clear();
        vehicle.CustomPath.Add(point);
        vehicle.FreeRoamPath = true;
        launchJob = new LaunchJob { Vehicle = vehicle, Target = point, LaunchTarget = target, StartUtc = DateTime.UtcNow };
        ShowToast(Loc.T("msg.app_on_way", app.Name));
        PlayUiClick();
        return true;
    }

    /// <summary>~1.5 sn'de bir (bkz. UpdatePetContext). Araç takılırsa süre dolunca hedef yine açılır.</summary>
    private void UpdateLaunchFlow()
    {
        var job = launchJob;
        if (job == null || job.Performing) return;
        var v = job.Vehicle;

        bool gone = !gameCore.AutoMotions.Contains(v) || v.IsDestroyed || v.IsDragged || v.IsDriven;
        bool late = DateTime.UtcNow - job.StartUtc > WindowButtonRules.Timeout;
        if (gone || late)
        {
            string target = job.LaunchTarget;
            ClearLaunchJob();
            OpenLaunchTarget(target);
            return;
        }

        if (WindowButtonRules.Arrived(v.X, v.Y, job.Target))
        {
            job.Performing = true;
            v.CustomPath.Clear();
            soundEngine?.PlayHorn(v.Type);
            if (!lowEffectsMode)
            {
                for (int i = 0; i < 8; i++)
                {
                    double a = Math.PI * 2 * i / 8;
                    particles.Add(new VehicleParticle
                    {
                        X = v.X, Y = v.Y - v.Height / 2,
                        VelocityX = Math.Cos(a) * 2, VelocityY = Math.Sin(a) * 2 - 1,
                        Size = Random.Shared.Next(4, 8), Opacity = 1,
                        Color = Color.FromRgb(0xFB, 0xCA, 0x1F)
                    });
                }
            }
            var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(500) };
            timer.Tick += (s, e) =>
            {
                timer.Stop();
                string target = job.LaunchTarget;
                if (launchJob == job) ClearLaunchJob();
                OpenLaunchTarget(target);
            };
            timer.Start();
            return;
        }

        v.CustomPath.Clear();
        v.CustomPath.Add(job.Target);
        v.FreeRoamPath = true;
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

    private void ClearLaunchJob()
    {
        if (launchJob?.Vehicle is Vehicle v)
        {
            v.FreeRoamPath = false;
            if (v.CustomPath.Count > 0) v.CustomPath.Clear();
        }
        launchJob = null;
    }

    // ───────────────────────────────────────────── kayıt

    private void ApplyQuickActionPreferences(AppSettings prefs) =>
        quickActions = PcLaunchRules.Clean(prefs.QuickActions, Directory.Exists);

    private void SaveQuickActions()
    {
        quickActions = PcLaunchRules.Clean(quickActions, Directory.Exists);
        settings.Current.QuickActions = quickActions.Select(a => new QuickAction { Name = a.Name, Target = a.Target }).ToList();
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
        quickActions.Add(new QuickAction { Name = name, Target = target });
        SaveQuickActions();
        ShowToast(Loc.T("msg.quick_added", name));
    }

    // ───────────────────────────────────────────── Başlat menüsü

    private List<QuickAction> LoadStartMenuApps()
    {
        var found = new Dictionary<string, QuickAction>(StringComparer.OrdinalIgnoreCase);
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
                    found.TryAdd(name, new QuickAction { Name = name, Target = file });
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
            if (url.Length > 0) StartLaunchJob(SelectedMenuVehicle(), new QuickAction { Name = web.Text.Trim(), Target = url });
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
