using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using AutoMotion.Models;
using AutoMotion.Services;

namespace AutoMotion;

/// <summary>
/// Pencere menüsü: açık pencereler, hangi aracın gideceği, eylem düğmeleri, kendi kendine modu
/// ve dokunulmayacak uygulamalar. Ayrı bir pencere olduğu için tıklama geçirgenliğinden etkilenmez.
/// </summary>
public partial class MainWindow
{
    private sealed record WindowEntry(IntPtr Hwnd, string Title, string App, bool Minimized)
    {
        public override string ToString() =>
            (Minimized ? "(" + Loc.T("winmenu.minimized") + ") " : "") + Title + "  -  " + App;
    }

    private Window windowMenu;
    private ListBox windowMenuList;
    private ComboBox windowMenuVehicle;
    private readonly List<Button> windowMenuActionButtons = new();
    private Vehicle windowMenuPreferred;

    private static readonly Brush MenuBack = new SolidColorBrush(Color.FromRgb(0x1E, 0x22, 0x30));
    private static readonly Brush MenuText = new SolidColorBrush(Color.FromRgb(0xDD, 0xDD, 0xEE));
    private static readonly Brush MenuDim = new SolidColorBrush(Color.FromRgb(0x99, 0x9C, 0xB0));

    private void WindowMenuBtn_Click(object sender, RoutedEventArgs e) => OpenWindowMenu(null);

    private void OpenWindowMenu(Vehicle preferred)
    {
        PlayUiClick();
        windowMenuPreferred = preferred;
        if (windowMenu != null)
        {
            RefreshWindowMenu();
            windowMenu.Activate();
            return;
        }

        var root = new StackPanel { Margin = new Thickness(14) };

        root.Children.Add(MenuHeader("winmenu.vehicle"));
        windowMenuVehicle = new ComboBox { Margin = new Thickness(0, 0, 0, 8) };
        root.Children.Add(windowMenuVehicle);

        var windowHeader = new DockPanel { Margin = new Thickness(0, 4, 0, 2) };
        var refresh = MenuButton("winmenu.refresh", (s, e) => RefreshWindowMenu());
        DockPanel.SetDock(refresh, Dock.Right);
        windowHeader.Children.Add(refresh);
        windowHeader.Children.Add(MenuHeader("winmenu.window"));
        root.Children.Add(windowHeader);
        windowMenuList = new ListBox { Height = 170, Margin = new Thickness(0, 0, 0, 8) };
        windowMenuList.SelectionChanged += (s, e) => UpdateWindowMenuButtons();
        root.Children.Add(windowMenuList);

        root.Children.Add(MenuHeader("winmenu.actions"));
        var actions = new WrapPanel { Margin = new Thickness(0, 0, 0, 8) };
        windowMenuActionButtons.Clear();
        foreach (WindowAction action in Enum.GetValues<WindowAction>())
        {
            var a = action;
            var b = MenuButton("winaction." + a.ToString().ToLowerInvariant(), (s, e) => RunWindowMenuAction(a));
            b.Tag = a;
            windowMenuActionButtons.Add(b);
            actions.Children.Add(b);
        }
        root.Children.Add(actions);

        root.Children.Add(MenuHeader("winmenu.auto"));
        var mode = new ComboBox { Margin = new Thickness(0, 0, 0, 4) };
        foreach (WindowPlayMode m in Enum.GetValues<WindowPlayMode>())
            mode.Items.Add(new ComboBoxItem { Content = Loc.T("winmenu.mode." + m.ToString().ToLowerInvariant()), Tag = m });
        mode.SelectedIndex = (int)windowPlayMode;
        mode.SelectionChanged += (s, e) =>
        {
            if (mode.SelectedItem is ComboBoxItem { Tag: WindowPlayMode m }) windowPlayMode = m;
            SaveWindowPlayPreferences();
        };
        root.Children.Add(mode);

        root.Children.Add(MenuNote("winmenu.auto_actions"));
        var autoBoxes = new WrapPanel { Margin = new Thickness(0, 0, 0, 8) };
        AddAutoBox(autoBoxes, "winaction.close", WindowAction.Close);
        AddAutoBox(autoBoxes, "winaction.minimize", WindowAction.Minimize);
        AddAutoBox(autoBoxes, "winaction.maximize", WindowAction.Maximize);
        AddAutoBox(autoBoxes, "winmenu.snap_group", WindowAction.SnapLeft, WindowAction.SnapRight);
        AddAutoBox(autoBoxes, "winaction.nudge", WindowAction.Nudge);
        root.Children.Add(autoBoxes);

        root.Children.Add(MenuHeader("winmenu.protected"));
        var protectedBox = new TextBox { Text = string.Join(", ", windowPlayProtected), Margin = new Thickness(0, 0, 0, 4) };
        protectedBox.LostFocus += (s, e) =>
        {
            windowPlayProtected = protectedBox.Text.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Select(WindowButtonRules.Normalize).Where(n => n.Length > 0).Distinct().ToList();
            SaveWindowPlayPreferences();
        };
        root.Children.Add(protectedBox);
        root.Children.Add(MenuButton("winmenu.protect_selected", (s, e) =>
        {
            if (windowMenuList.SelectedItem is not WindowEntry entry || string.IsNullOrEmpty(entry.App)) return;
            string name = WindowButtonRules.Normalize(entry.App);
            if (!windowPlayProtected.Contains(name)) windowPlayProtected.Add(name);
            protectedBox.Text = string.Join(", ", windowPlayProtected);
            SaveWindowPlayPreferences();
            RefreshWindowMenu();
        }));
        root.Children.Add(MenuNote("winmenu.safety_note"));

        windowMenu = new Window
        {
            Title = Loc.T("winmenu.title"),
            Content = new ScrollViewer { Content = root, VerticalScrollBarVisibility = ScrollBarVisibility.Auto },
            Width = 440,
            SizeToContent = SizeToContent.Height,
            MaxHeight = SystemParameters.WorkArea.Height - 40,
            ResizeMode = ResizeMode.CanMinimize,
            WindowStartupLocation = WindowStartupLocation.CenterScreen,
            Topmost = true,
            Background = MenuBack,
            Foreground = MenuText,
        };
        windowMenu.Closed += (s, e) => { windowMenu = null; windowMenuList = null; windowMenuVehicle = null; };
        RefreshWindowMenu();
        windowMenu.Show();
    }

    private void AddAutoBox(Panel panel, string key, params WindowAction[] group)
    {
        var box = new CheckBox
        {
            Content = Loc.T(key),
            Foreground = MenuText,
            Margin = new Thickness(0, 2, 12, 2),
            IsChecked = group.All(a => windowPlayAutoActions.Contains(a.ToString())),
        };
        box.Click += (s, e) =>
        {
            foreach (var a in group) windowPlayAutoActions.Remove(a.ToString());
            if (box.IsChecked == true) windowPlayAutoActions.AddRange(group.Select(a => a.ToString()));
            SaveWindowPlayPreferences();
        };
        panel.Children.Add(box);
    }

    private TextBlock MenuHeader(string key) => new()
    {
        Text = Loc.T(key), Foreground = MenuText, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 4, 0, 4)
    };

    private TextBlock MenuNote(string key) => new()
    {
        Text = Loc.T(key), Foreground = MenuDim, FontSize = 11, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 2, 0, 4)
    };

    private Button MenuButton(string key, RoutedEventHandler click)
    {
        var b = new Button { Content = Loc.T(key), Padding = new Thickness(8, 3, 8, 3), Margin = new Thickness(0, 0, 6, 6), HorizontalAlignment = HorizontalAlignment.Left };
        if (TryFindResource("ModernButton") is Style style) b.Style = style;
        b.Click += click;
        return b;
    }

    private void RefreshWindowMenu()
    {
        if (windowMenu == null && windowMenuList == null) return;

        var selected = (windowMenuVehicle?.SelectedItem as ComboBoxItem)?.Tag as Vehicle ?? windowMenuPreferred;
        windowMenuVehicle.Items.Clear();
        windowMenuVehicle.Items.Add(new ComboBoxItem { Content = Loc.T("winmenu.nearest"), Tag = null });
        foreach (var v in gameCore.AutoMotions.Where(v => !v.IsDestroyed))
        {
            string label = string.IsNullOrWhiteSpace(v.Name) ? v.Type : v.Name + " (" + v.Type + ")";
            var item = new ComboBoxItem { Content = label, Tag = v };
            windowMenuVehicle.Items.Add(item);
            if (v == selected) windowMenuVehicle.SelectedItem = item;
        }
        if (windowMenuVehicle.SelectedItem == null) windowMenuVehicle.SelectedIndex = 0;

        var previous = (windowMenuList.SelectedItem as WindowEntry)?.Hwnd ?? IntPtr.Zero;
        windowMenuList.Items.Clear();
        foreach (var entry in ListTouchableWindows())
        {
            windowMenuList.Items.Add(entry);
            if (entry.Hwnd == previous) windowMenuList.SelectedItem = entry;
        }
        UpdateWindowMenuButtons();
    }

    private void UpdateWindowMenuButtons()
    {
        var entry = windowMenuList?.SelectedItem as WindowEntry;
        foreach (var b in windowMenuActionButtons)
        {
            var a = (WindowAction)b.Tag;
            b.IsEnabled = entry != null && (entry.Minimized ? a == WindowAction.BringBack : a != WindowAction.BringBack);
        }
    }

    private void RunWindowMenuAction(WindowAction action)
    {
        if (windowMenuList?.SelectedItem is not WindowEntry entry)
        {
            ShowToast(Loc.T("msg.win_no_window"));
            return;
        }
        var vehicle = (windowMenuVehicle?.SelectedItem as ComboBoxItem)?.Tag as Vehicle;
        if (StartWindowJob(vehicle, entry.Hwnd, action, manual: true)) PlayUiClick();
    }

    /// <summary>Menüde gösterilecek pencereler: görünür ya da küçültülmüş, başlığı olan, korunmayan üst pencereler.</summary>
    private List<WindowEntry> ListTouchableWindows()
    {
        var result = new List<WindowEntry>();
        var title = new StringBuilder(256);
        try
        {
            EnumWindows((hWnd, _) =>
            {
                if (result.Count >= 40) return false;
                if (!IsWindowVisible(hWnd)) return true;
                long exStyle = GetWindowLongPtr(hWnd, GWL_EXSTYLE).ToInt64();
                if ((exStyle & WS_EX_TOOLWINDOW) != 0 || (exStyle & WS_EX_NOACTIVATE) != 0) return true;
                if (DwmGetWindowAttribute(hWnd, DWMWA_CLOAKED, out int cloaked, sizeof(int)) == 0 && cloaked != 0) return true;

                title.Clear();
                GetWindowText(hWnd, title, title.Capacity);
                if (title.Length == 0) return true;
                if (!CanTouchWindow(hWnd, out string app)) return true;

                result.Add(new WindowEntry(hWnd, title.ToString(), app, IsIconic(hWnd)));
                return true;
            }, IntPtr.Zero);
        }
        catch
        {
            // Tarama başarısızsa liste boş kalır.
        }
        return result;
    }
}
