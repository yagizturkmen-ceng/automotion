using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using AutoMotion.Models;
using AutoMotion.Services;

namespace AutoMotion;

/// <summary>
/// Bilgisayar merkezi (eski Pencere menüsü): açık pencereler, hangi aracın gideceği, eylem düğmeleri, kendi kendine modu
/// ve dokunulmayacak uygulamalar. Ayrı bir pencere olduğu için tıklama geçirgenliğinden etkilenmez.
/// </summary>
public partial class MainWindow
{
    private sealed record WindowEntry(IntPtr Hwnd, string Title, string App, bool Minimized)
    {
        public override string ToString() =>
            (Minimized ? "(" + Loc.T("winmenu.minimized") + ") " : "") + Title + "  -  " + App;
    }

    private sealed record VehicleEntry(Vehicle Vehicle, string Label)
    {
        public override string ToString() => Label;
    }

    private Window windowMenu;
    private ListBox windowMenuList;
    private ListBox windowMenuVehicle;
    private readonly List<Button> windowMenuActionButtons = new();
    private readonly List<Button> windowMenuModeButtons = new();
    private Vehicle windowMenuPreferred;
    private TabControl windowMenuTabs;
    private int windowMenuStartTab;

    private void WindowMenuBtn_Click(object sender, RoutedEventArgs e) => OpenWindowMenu(null);

    /// <summary>
    /// Diğer paneller gibi: çerçevesiz, kalın siyah kenarlı ve gölgeli kutu, piksel yazı tipi ve
    /// temanın renkleri (DynamicResource olduğu için palet değişince menü de değişir).
    /// </summary>
    private void OpenWindowMenu(Vehicle preferred, int tab = 0)
    {
        PlayUiClick();
        windowMenuPreferred = preferred;
        windowMenuStartTab = tab;
        if (windowMenu != null)
        {
            RefreshWindowMenu();
            if (windowMenuTabs != null) windowMenuTabs.SelectedIndex = Math.Clamp(tab, 0, windowMenuTabs.Items.Count - 1);
            windowMenu.Activate();
            return;
        }

        var root = new StackPanel();

        // Başlık: sürüklenebilir, sağda kapatma düğmesi (paneldeki başlıklarla aynı biçim).
        var header = new DockPanel { Background = Brushes.Transparent, Cursor = System.Windows.Input.Cursors.SizeAll, Margin = new Thickness(0, 0, 0, 8) };
        var close = new Button { Content = "X", Width = 18, Height = 18, FontSize = 8 };
        if (TryFindResource("IconButtonClose") is Style closeStyle) close.Style = closeStyle;
        close.SetResourceReference(Control.FontFamilyProperty, "PixelFont");
        close.Click += (s, e) => windowMenu?.Close();
        AutomationPropertiesName(close, Loc.T("winmenu.close"));
        DockPanel.SetDock(close, Dock.Right);
        header.Children.Add(close);
        var grip = new TextBlock { Text = "⠿", FontSize = 10, Margin = new Thickness(0, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center, IsHitTestVisible = false };
        grip.SetResourceReference(TextBlock.ForegroundProperty, "UiHighlightBrush");
        header.Children.Add(grip);
        var title = new TextBlock { Text = Loc.T("winmenu.title"), FontSize = 8, FontWeight = FontWeights.Bold, Foreground = Brushes.White, VerticalAlignment = VerticalAlignment.Center, IsHitTestVisible = false };
        title.SetResourceReference(TextBlock.FontFamilyProperty, "PixelFont");
        header.Children.Add(title);
        header.MouseLeftButtonDown += (s, e) => { try { windowMenu?.DragMove(); } catch (InvalidOperationException) { } };
        root.Children.Add(header);

        var body = new StackPanel();
        body.Children.Add(MenuHeader("winmenu.vehicle"));
        windowMenuVehicle = MenuList(64);
        body.Children.Add(windowMenuVehicle);

        var windowHeader = new DockPanel();
        var refresh = MenuButton("winmenu.refresh", (s, e) => RefreshWindowMenu());
        refresh.Margin = new Thickness(0, 8, 0, 4);
        DockPanel.SetDock(refresh, Dock.Right);
        windowHeader.Children.Add(refresh);
        windowHeader.Children.Add(MenuHeader("winmenu.window"));
        body.Children.Add(windowHeader);
        windowMenuList = MenuList(150);
        windowMenuList.SelectionChanged += (s, e) => UpdateWindowMenuButtons();
        body.Children.Add(windowMenuList);

        body.Children.Add(MenuHeader("winmenu.actions"));
        var actions = new WrapPanel();
        windowMenuActionButtons.Clear();
        foreach (WindowAction action in Enum.GetValues<WindowAction>())
        {
            var a = action;
            var b = MenuButton("winaction." + a.ToString().ToLowerInvariant(), (s, e) => RunWindowMenuAction(a));
            b.Tag = a;
            windowMenuActionButtons.Add(b);
            actions.Children.Add(b);
        }
        body.Children.Add(actions);

        var autoBody = new StackPanel();
        autoBody.Children.Add(MenuHeader("winmenu.auto"));
        var modes = new WrapPanel();
        windowMenuModeButtons.Clear();
        foreach (WindowPlayMode m in Enum.GetValues<WindowPlayMode>())
        {
            var mode = m;
            var b = MenuButton("winmenu.mode." + m.ToString().ToLowerInvariant(), (s, e) =>
            {
                windowPlayMode = mode;
                SaveWindowPlayPreferences();
                UpdateWindowModeButtons();
            });
            b.Tag = m;
            windowMenuModeButtons.Add(b);
            modes.Children.Add(b);
        }
        autoBody.Children.Add(modes);
        UpdateWindowModeButtons();

        autoBody.Children.Add(MenuNote("winmenu.auto_actions"));
        var autoBoxes = new WrapPanel { Margin = new Thickness(0, 0, 0, 4) };
        AddAutoBox(autoBoxes, "winaction.close", WindowAction.Close);
        AddAutoBox(autoBoxes, "winaction.minimize", WindowAction.Minimize);
        AddAutoBox(autoBoxes, "winaction.maximize", WindowAction.Maximize);
        AddAutoBox(autoBoxes, "winmenu.snap_group", WindowAction.SnapLeft, WindowAction.SnapRight);
        AddAutoBox(autoBoxes, "winaction.nudge", WindowAction.Nudge);
        autoBody.Children.Add(autoBoxes);

        autoBody.Children.Add(MenuHeader("winmenu.protected"));
        var protectedBox = new TextBox { Text = string.Join(", ", windowPlayProtected), FontSize = 9, Margin = new Thickness(0, 0, 0, 6) };
        if (TryFindResource("ModernTextBox") is Style tbStyle) protectedBox.Style = tbStyle;
        protectedBox.LostFocus += (s, e) =>
        {
            windowPlayProtected = protectedBox.Text.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Select(WindowButtonRules.Normalize).Where(n => n.Length > 0).Distinct().ToList();
            SaveWindowPlayPreferences();
        };
        autoBody.Children.Add(protectedBox);
        autoBody.Children.Add(MenuButton("winmenu.protect_selected", (s, e) =>
        {
            if (windowMenuList.SelectedItem is not WindowEntry entry || string.IsNullOrEmpty(entry.App)) return;
            string name = WindowButtonRules.Normalize(entry.App);
            if (!windowPlayProtected.Contains(name)) windowPlayProtected.Add(name);
            protectedBox.Text = string.Join(", ", windowPlayProtected);
            SaveWindowPlayPreferences();
            RefreshWindowMenu();
        }));
        autoBody.Children.Add(MenuNote("winmenu.safety_note"));

        windowMenuTabs = new TabControl();
        if (TryFindResource("BeytriumTabControl") is Style tabsStyle) windowMenuTabs.Style = tabsStyle;
        windowMenuTabs.Items.Add(MenuTab("winmenu.tab_windows", body));
        windowMenuTabs.Items.Add(MenuTab("winmenu.tab_apps", BuildAppsTab()));
        windowMenuTabs.Items.Add(MenuTab("winmenu.tab_auto", autoBody));
        windowMenuTabs.SelectedIndex = Math.Clamp(windowMenuStartTab, 0, windowMenuTabs.Items.Count - 1);
        root.Children.Add(windowMenuTabs);

        var panel = new Border { Child = root, Padding = new Thickness(15), Margin = new Thickness(0, 0, 10, 10) };
        if (TryFindResource("TabbedPanel") is Style panelStyle) panel.Style = panelStyle;
        panel.SetResourceReference(TextElement.FontFamilyProperty, "BodyFont");
        panel.SetResourceReference(TextElement.ForegroundProperty, "UiTextBrush");
        TextElement.SetFontSize(panel, 9);
        TextOptions.SetTextRenderingMode(panel, TextRenderingMode.Aliased);
        panel.UseLayoutRounding = true;
        panel.SnapsToDevicePixels = true;

        windowMenu = new Window
        {
            Title = Loc.T("winmenu.title"),
            Content = panel,
            Width = 460,
            SizeToContent = SizeToContent.Height,
            WindowStyle = WindowStyle.None,
            AllowsTransparency = true,
            Background = Brushes.Transparent,
            ResizeMode = ResizeMode.NoResize,
            WindowStartupLocation = WindowStartupLocation.CenterScreen,
            ShowInTaskbar = false,
            Topmost = true,
        };
        windowMenu.KeyDown += (s, e) => { if (e.Key == System.Windows.Input.Key.Escape) windowMenu?.Close(); };
        windowMenu.Closed += (s, e) => { windowMenu = null; windowMenuList = null; windowMenuVehicle = null; windowMenuTabs = null; appsList = null; quickActionsPanel = null; };
        RefreshWindowMenu();
        windowMenu.Show();
    }

    /// <summary>Panellerdeki sekmelerle aynı biçimde bir sekme; içerik kaydırılabilir.</summary>
    private TabItem MenuTab(string key, UIElement content)
    {
        var scroll = new ScrollViewer { Content = content, Padding = new Thickness(10), VerticalScrollBarVisibility = ScrollBarVisibility.Auto, MaxHeight = SystemParameters.WorkArea.Height - 160 };
        if (TryFindResource("BeytriumScrollViewer") is Style svStyle) scroll.Style = svStyle;
        var tab = new TabItem { Header = Loc.T(key), Content = scroll };
        if (TryFindResource("BeytriumTabItem") is Style tabStyle) tab.Style = tabStyle;
        return tab;
    }

    private static void AutomationPropertiesName(DependencyObject element, string name) =>
        System.Windows.Automation.AutomationProperties.SetName(element, name);

    private void UpdateWindowModeButtons()
    {
        foreach (var b in windowMenuModeButtons)
        {
            if ((WindowPlayMode)b.Tag == windowPlayMode) b.SetResourceReference(Control.BackgroundProperty, "BeykentYellowBrush");
            else b.SetResourceReference(Control.BackgroundProperty, "LightBgBrush");
        }
    }

    private void AddAutoBox(Panel panel, string key, params WindowAction[] group)
    {
        var box = new CheckBox
        {
            Content = Loc.T(key),
            FontSize = 9,
            Margin = new Thickness(0, 2, 12, 2),
            IsChecked = group.All(a => windowPlayAutoActions.Contains(a.ToString())),
        };
        box.SetResourceReference(Control.ForegroundProperty, "UiTextBrush");
        box.Click += (s, e) =>
        {
            foreach (var a in group) windowPlayAutoActions.Remove(a.ToString());
            if (box.IsChecked == true) windowPlayAutoActions.AddRange(group.Select(a => a.ToString()));
            SaveWindowPlayPreferences();
        };
        panel.Children.Add(box);
    }

    private TextBlock MenuHeader(string key)
    {
        var t = new TextBlock { Text = Loc.T(key), FontSize = 8, FontWeight = FontWeights.Bold, Margin = new Thickness(0, 10, 0, 4), VerticalAlignment = VerticalAlignment.Bottom };
        t.SetResourceReference(TextBlock.FontFamilyProperty, "PixelFont");
        t.SetResourceReference(TextBlock.ForegroundProperty, "UiHighlightBrush");
        return t;
    }

    private TextBlock MenuNote(string key) => new()
    {
        Text = Loc.T(key), FontSize = 8, Opacity = 0.8, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 4, 0, 4)
    };

    private Button MenuButton(string key, RoutedEventHandler click)
    {
        var b = new Button { Content = Loc.T(key), Padding = new Thickness(8, 4, 8, 4), FontSize = 8, Margin = new Thickness(0, 0, 6, 6), HorizontalAlignment = HorizontalAlignment.Left };
        if (TryFindResource("ModernButton") is Style style) b.Style = style;
        b.Click += click;
        return b;
    }

    /// <summary>Temalı liste: koyu yüzey, siyah kalın kenar; seçili satır sarı zemin üstünde siyah yazı.</summary>
    private ListBox MenuList(double height)
    {
        var list = new ListBox { Height = height, BorderThickness = new Thickness(3), Padding = new Thickness(2), FontSize = 9 };
        list.SetResourceReference(Control.BackgroundProperty, "UiSurfaceBrush");
        list.SetResourceReference(Control.ForegroundProperty, "UiTextBrush");
        list.SetResourceReference(Control.BorderBrushProperty, "TextBlackBrush");
        ScrollViewer.SetHorizontalScrollBarVisibility(list, ScrollBarVisibility.Disabled);

        var border = new FrameworkElementFactory(typeof(Border));
        border.Name = "Bd";
        border.SetValue(Border.PaddingProperty, new Thickness(4, 3, 4, 3));
        border.SetValue(Border.BackgroundProperty, Brushes.Transparent);
        var content = new FrameworkElementFactory(typeof(ContentPresenter));
        border.AppendChild(content);
        var template = new ControlTemplate(typeof(ListBoxItem)) { VisualTree = border };

        var selected = new Trigger { Property = ListBoxItem.IsSelectedProperty, Value = true };
        selected.Setters.Add(new Setter(Border.BackgroundProperty, ThemeBrush("BeykentYellowBrush", Brushes.Gold), "Bd"));
        selected.Setters.Add(new Setter(Control.ForegroundProperty, ThemeBrush("TextBlackBrush", Brushes.Black)));
        template.Triggers.Add(selected);
        var hover = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true };
        hover.Setters.Add(new Setter(Border.BackgroundProperty, ThemeBrush("NavyDeepBrush", Brushes.MidnightBlue), "Bd"));
        template.Triggers.Insert(0, hover);

        var item = new Style(typeof(ListBoxItem));
        item.Setters.Add(new Setter(Control.TemplateProperty, template));
        item.Setters.Add(new Setter(FrameworkElement.CursorProperty, System.Windows.Input.Cursors.Hand));
        list.ItemContainerStyle = item;
        return list;
    }

    private Brush ThemeBrush(string key, Brush fallback) => TryFindResource(key) as Brush ?? fallback;

    private void RefreshWindowMenu()
    {
        if (windowMenu == null || windowMenuList == null || windowMenuVehicle == null) return;

        var selected = (windowMenuVehicle.SelectedItem as VehicleEntry)?.Vehicle ?? windowMenuPreferred;
        windowMenuVehicle.Items.Clear();
        windowMenuVehicle.Items.Add(new VehicleEntry(null, Loc.T("winmenu.nearest")));
        foreach (var v in gameCore.AutoMotions.Where(v => !v.IsDestroyed))
        {
            string label = string.IsNullOrWhiteSpace(v.Name) ? v.Type : v.Name + " (" + v.Type + ")";
            var entry = new VehicleEntry(v, label);
            windowMenuVehicle.Items.Add(entry);
            if (v == selected) windowMenuVehicle.SelectedItem = entry;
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
        var vehicle = (windowMenuVehicle?.SelectedItem as VehicleEntry)?.Vehicle;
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
