using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using AutoMotion.Models;
using AutoMotion.Services;

namespace AutoMotion.Views
{
    /// <summary>
    /// Arayüz görünümü penceresi: hazır paletler, rol rol ayrıntılı renk seçimi (RGB kaydırıcıları,
    /// hazır renkler, #RRGGBB kodu), köşe/kenarlık/örtücülük, yazı tipleri, tüm panellerin boyutu ve
    /// paylaşım kodu. Her değişiklik anında uygulanır (canlı önizleme); Vazgeç pencere açıldığındaki
    /// görünüme döner. Pencere kodla kurulur: ayrı XAML gerekmez, denetimler Styles.xaml stillerini
    /// kullanır ve seçilen palete kendileri de uyar.
    /// </summary>
    public sealed class AppearanceWindow : Window
    {
        private static readonly string[] QuickColors =
        {
            "#FFFFFF", "#C9D6E8", "#8A96A3", "#333333", "#000000", "#FBCA1F", "#FFE66D", "#FF8C42",
            "#FF6B6B", "#E63946", "#FF5C8A", "#FF00E5", "#BB9AF7", "#7F00FF", "#3DA9FC", "#00B4D8",
            "#00E5FF", "#1ABCAA", "#39FF14", "#8BC34A", "#2A9D8F", "#001F5B", "#15202B", "#0A1626",
        };

        private readonly UiAppearance original;
        private UiAppearance current;
        private readonly Action<UiAppearance> changed;
        private readonly Action<double> scaleAllPanels;

        private string selectedRole = UiRoles.Accent;
        private bool syncing;

        private readonly Dictionary<string, Border> roleSwatches = new();
        private readonly Dictionary<string, TextBox> roleHexBoxes = new();
        private readonly Dictionary<string, Border> roleRows = new();
        private Slider redSlider, greenSlider, blueSlider, cornerSlider, borderSlider, opacitySlider;
        private TextBlock shareStatusTxt;
        private ComboBox bodyFontCombo, headingFontCombo;
        private TextBox shareBox;

        /// <param name="appearance">Açılıştaki görünüm.</param>
        /// <param name="changed">Her değişiklikte çağrılır (kaydetmek için).</param>
        /// <param name="scaleAllPanels">Tüm panellerin boyutunu verilen ölçeğe getirir.</param>
        public AppearanceWindow(UiAppearance appearance, Action<UiAppearance> changed, Action<double> scaleAllPanels)
        {
            original = (appearance ?? new UiAppearance()).Normalized();
            current = original.Clone();
            this.changed = changed;
            this.scaleAllPanels = scaleAllPanels;

            Title = Loc.T("look.title");
            Width = 620;
            Height = 720;
            MinWidth = 520;
            MinHeight = 480;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            ShowInTaskbar = true;
            SetResourceReference(BackgroundProperty, "DarkBgBrush");
            SetResourceReference(ForegroundProperty, "UiTextBrush");
            SetResourceReference(FontFamilyProperty, "BodyFont");
            FontSize = 10;

            Content = BuildLayout();
            SyncControls();
        }

        // ─────────────────────────────────────────────────────────────────────── kurulum

        private UIElement BuildLayout()
        {
            var root = new DockPanel { Margin = new Thickness(14) };

            var buttons = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 10, 0, 0) };
            buttons.Children.Add(MakeButton(Loc.T("look.defaults"), (_, _) => Update(new UiAppearance()), secondary: true));
            buttons.Children.Add(MakeButton(Loc.T("look.cancel"), (_, _) => { Update(original.Clone()); Close(); }, secondary: true));
            buttons.Children.Add(MakeButton(Loc.T("look.ok"), (_, _) => Close()));
            DockPanel.SetDock(buttons, Dock.Bottom);
            root.Children.Add(buttons);

            var stack = new StackPanel { Margin = new Thickness(0, 0, 10, 0) };
            stack.Children.Add(Heading(Loc.T("look.title"), 12));

            stack.Children.Add(Heading(Loc.T("look.presets")));
            var presets = new WrapPanel();
            foreach (var preset in UiPalettes.Presets) presets.Children.Add(MakePresetButton(preset));
            stack.Children.Add(presets);

            stack.Children.Add(Heading(Loc.T("look.colors")));
            stack.Children.Add(Hint(Loc.T("look.colors_hint")));
            foreach (var role in UiRoles.All) stack.Children.Add(MakeRoleRow(role));
            stack.Children.Add(BuildColorEditor());

            stack.Children.Add(Heading(Loc.T("look.shape")));
            stack.Children.Add(MakeSliderRow(Loc.T("look.corner"), 0, UiAppearance.MaxCornerRadius, out cornerSlider, out _,
                v => current.CornerRadius = (int)v));
            stack.Children.Add(MakeSliderRow(Loc.T("look.border"), 0, UiAppearance.MaxBorderWidth, out borderSlider, out _,
                v => current.BorderWidth = (int)v));
            stack.Children.Add(MakeSliderRow(Loc.T("look.opacity"), UiAppearance.MinPanelOpacity, 100, out opacitySlider, out _,
                v => current.PanelOpacity = (int)v));

            stack.Children.Add(Heading(Loc.T("look.fonts")));
            stack.Children.Add(MakeFontRow(Loc.T("look.body_font"), out bodyFontCombo, id => current.BodyFont = id));
            stack.Children.Add(MakeFontRow(Loc.T("look.heading_font"), out headingFontCombo, id => current.HeadingFont = id));

            if (scaleAllPanels != null)
            {
                stack.Children.Add(Heading(Loc.T("look.panel_size")));
                var sizes = new WrapPanel();
                foreach (double scale in new[] { 0.75, 1.0, 1.25, 1.5 })
                    sizes.Children.Add(MakeButton($"{scale * 100:0}%", (_, _) => scaleAllPanels(scale), secondary: true));
                stack.Children.Add(sizes);
            }

            stack.Children.Add(Heading(Loc.T("look.share")));
            shareBox = new TextBox { Margin = new Thickness(0, 2, 0, 4), TextWrapping = TextWrapping.Wrap };
            if (TryFindResource("ModernTextBox") is Style tbStyle) shareBox.Style = tbStyle;
            stack.Children.Add(shareBox);
            var shareButtons = new WrapPanel();
            shareButtons.Children.Add(MakeButton(Loc.T("look.copy"), (_, _) => CopyShareCode(), secondary: true));
            shareButtons.Children.Add(MakeButton(Loc.T("look.paste_apply"), (_, _) => ApplyShareCode(), secondary: true));
            shareStatusTxt = new TextBlock { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(6, 0, 0, 0) };
            shareStatusTxt.SetResourceReference(TextBlock.ForegroundProperty, "UiAccentSoftBrush");
            shareButtons.Children.Add(shareStatusTxt);
            stack.Children.Add(shareButtons);

            var scroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = stack };
            if (TryFindResource("BeytriumScrollViewer") is Style svStyle) scroll.Style = svStyle;
            root.Children.Add(scroll);
            return root;
        }

        private static TextBlock Heading(string text, double size = 10)
        {
            var t = new TextBlock { Text = text, FontSize = size, FontWeight = FontWeights.Bold, Margin = new Thickness(0, 12, 0, 4) };
            t.SetResourceReference(TextBlock.FontFamilyProperty, "PixelFont");
            t.SetResourceReference(TextBlock.ForegroundProperty, "UiHighlightBrush");
            return t;
        }

        private static TextBlock Hint(string text)
            => new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap, FontSize = 9, Opacity = 0.8, Margin = new Thickness(0, 0, 0, 4) };

        private Button MakeButton(string text, RoutedEventHandler click, bool secondary = false)
        {
            var b = new Button { Content = text, Margin = new Thickness(0, 0, 6, 4), Padding = new Thickness(8, 3, 8, 3), FontSize = 10 };
            if (TryFindResource("ModernButton") is Style style) b.Style = style;
            if (secondary) b.SetResourceReference(BackgroundProperty, "LightBgBrush");
            b.Click += click;
            return b;
        }

        private Button MakePresetButton(UiPalettePreset preset)
        {
            var swatches = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center };
            foreach (var role in new[] { UiRoles.Accent, UiRoles.Secondary, UiRoles.Highlight, UiRoles.PanelDark, UiRoles.PanelLight })
                swatches.Children.Add(new Border
                {
                    Width = 12, Height = 12, Margin = new Thickness(1),
                    Background = BrushOf(preset.ColorOf(role)),
                    BorderBrush = Brushes.Black, BorderThickness = new Thickness(1),
                });

            var content = new StackPanel();
            content.Children.Add(swatches);
            content.Children.Add(new TextBlock { Text = Loc.T(preset.NameKey), FontSize = 9, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 3, 0, 0) });

            var b = MakeButton("", (_, _) =>
            {
                current.PaletteId = preset.Id;
                current.CustomColors.Clear();
                Update(current);
            });
            b.Content = content;
            b.Width = 110;
            return b;
        }

        private UIElement MakeRoleRow(string role)
        {
            var grid = new Grid { Margin = new Thickness(0, 1, 0, 1) };
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(30) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(90) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var swatch = new Border { Width = 22, Height = 18, BorderBrush = Brushes.Black, BorderThickness = new Thickness(2), HorizontalAlignment = HorizontalAlignment.Left };
            roleSwatches[role] = swatch;
            grid.Children.Add(swatch);

            var name = new TextBlock { Text = Loc.T("look.role." + role), VerticalAlignment = VerticalAlignment.Center };
            Grid.SetColumn(name, 1);
            grid.Children.Add(name);

            var hex = new TextBox { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(4, 0, 4, 0) };
            if (TryFindResource("ModernTextBox") is Style tbStyle) hex.Style = tbStyle;
            hex.LostFocus += (_, _) => CommitHex(role, hex.Text);
            hex.KeyDown += (_, e) => { if (e.Key == Key.Enter) CommitHex(role, hex.Text); };
            hex.GotFocus += (_, _) => SelectRole(role);
            roleHexBoxes[role] = hex;
            Grid.SetColumn(hex, 2);
            grid.Children.Add(hex);

            var reset = MakeButton("\u21BA", (_, _) => { current.CustomColors.Remove(role); Update(current); }, secondary: true);
            reset.ToolTip = Loc.T("look.reset_color");
            reset.Margin = new Thickness(0);
            Grid.SetColumn(reset, 3);
            grid.Children.Add(reset);

            var row = new Border { Child = grid, Padding = new Thickness(4, 2, 4, 2), BorderThickness = new Thickness(2), Cursor = Cursors.Hand };
            row.MouseLeftButtonDown += (_, _) => SelectRole(role);
            roleRows[role] = row;
            return row;
        }

        private UIElement BuildColorEditor()
        {
            var panel = new StackPanel { Margin = new Thickness(0, 6, 0, 0) };
            panel.Children.Add(MakeSliderRow(Loc.T("look.red"), 0, 255, out redSlider, out _, _ => CommitRgb()));
            panel.Children.Add(MakeSliderRow(Loc.T("look.green"), 0, 255, out greenSlider, out _, _ => CommitRgb()));
            panel.Children.Add(MakeSliderRow(Loc.T("look.blue"), 0, 255, out blueSlider, out _, _ => CommitRgb()));

            var quick = new WrapPanel { Margin = new Thickness(0, 4, 0, 0) };
            foreach (var hex in QuickColors)
            {
                var chip = new Border
                {
                    Width = 20, Height = 20, Margin = new Thickness(0, 0, 4, 4),
                    Background = BrushOf(hex), BorderBrush = Brushes.Black, BorderThickness = new Thickness(2),
                    Cursor = Cursors.Hand, ToolTip = hex,
                };
                chip.MouseLeftButtonDown += (_, _) => SetRoleColor(selectedRole, hex);
                quick.Children.Add(chip);
            }
            panel.Children.Add(quick);
            return panel;
        }

        private UIElement MakeSliderRow(string label, double min, double max, out Slider slider, out TextBlock valueTxt, Action<double> onChange)
        {
            var grid = new Grid { Margin = new Thickness(0, 2, 0, 2) };
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(150) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(44) });

            grid.Children.Add(new TextBlock { Text = label, VerticalAlignment = VerticalAlignment.Center });

            var s = new Slider { Minimum = min, Maximum = max, IsSnapToTickEnabled = true, TickFrequency = 1, SmallChange = 1, LargeChange = Math.Max(1, (max - min) / 10), VerticalAlignment = VerticalAlignment.Center };
            if (TryFindResource("ThemedSlider") is Style style) s.Style = style;
            Grid.SetColumn(s, 1);
            grid.Children.Add(s);

            var txt = new TextBlock { Text = ((int)min).ToString(), VerticalAlignment = VerticalAlignment.Center, TextAlignment = TextAlignment.Right };
            Grid.SetColumn(txt, 2);
            grid.Children.Add(txt);

            s.ValueChanged += (_, e) =>
            {
                txt.Text = ((int)e.NewValue).ToString();
                if (syncing) return;
                onChange(e.NewValue);
                if (!ReferenceEquals(s, redSlider) && !ReferenceEquals(s, greenSlider) && !ReferenceEquals(s, blueSlider))
                    Update(current);
            };

            slider = s;
            valueTxt = txt;
            return grid;
        }

        private UIElement MakeFontRow(string label, out ComboBox combo, Action<string> onChange)
        {
            var grid = new Grid { Margin = new Thickness(0, 2, 0, 2) };
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(150) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.Children.Add(new TextBlock { Text = label, VerticalAlignment = VerticalAlignment.Center });

            var c = new ComboBox { Width = 180, HorizontalAlignment = HorizontalAlignment.Left };
            foreach (var id in UiAppearance.FontIds)
                c.Items.Add(new ComboBoxItem { Content = Loc.T("look.font." + id), Tag = id });
            c.SelectionChanged += (_, _) =>
            {
                if (syncing || c.SelectedItem is not ComboBoxItem item) return;
                onChange((string)item.Tag);
                Update(current);
            };
            Grid.SetColumn(c, 1);
            grid.Children.Add(c);
            combo = c;
            return grid;
        }

        // ─────────────────────────────────────────────────────────────────────── davranış

        private void SelectRole(string role)
        {
            selectedRole = role;
            SyncControls();
        }

        private void CommitHex(string role, string text)
        {
            if (UiColor.Normalize(text) is string hex) SetRoleColor(role, hex);
            else SyncControls(); // geçersiz kod: kutuyu son geçerli renge döndür
        }

        private void CommitRgb()
        {
            if (syncing) return;
            SetRoleColor(selectedRole, UiColor.ToHex((byte)redSlider.Value, (byte)greenSlider.Value, (byte)blueSlider.Value));
        }

        private void SetRoleColor(string role, string hex)
        {
            selectedRole = role;
            if (string.Equals(UiPalettes.Find(current.PaletteId).ColorOf(role), hex, StringComparison.OrdinalIgnoreCase))
                current.CustomColors.Remove(role);
            else
                current.CustomColors[role] = hex;
            Update(current);
        }

        private void CopyShareCode()
        {
            string code = current.ToShareCode();
            shareBox.Text = code;
            try
            {
                Clipboard.SetText(code);
                shareStatusTxt.Text = Loc.T("look.copied");
            }
            catch (Exception caught)
            {
                // Pano başka bir uygulamada kilitliyse kod yine kutuda durur, elle kopyalanabilir.
                Utilities.ErrorLog.Write(caught, "AppearanceWindow");
            }
        }

        private void ApplyShareCode()
        {
            if (UiAppearance.TryParseShareCode(shareBox.Text, out var parsed))
            {
                shareStatusTxt.Text = "";
                Update(parsed);
            }
            else
            {
                shareStatusTxt.Text = Loc.T("look.code_invalid");
            }
        }

        private void Update(UiAppearance appearance)
        {
            current = appearance.Normalized();
            AppearanceService.ApplyToApplication(current);
            changed?.Invoke(current.Clone());
            SyncControls();
        }

        private void SyncControls()
        {
            syncing = true;
            try
            {
                foreach (var role in UiRoles.All)
                {
                    string hex = current.ResolveColor(role);
                    if (roleSwatches.TryGetValue(role, out var sw)) sw.Background = BrushOf(hex);
                    if (roleHexBoxes.TryGetValue(role, out var box) && !box.IsKeyboardFocused) box.Text = hex;
                    if (roleRows.TryGetValue(role, out var row))
                    {
                        if (role == selectedRole) row.SetResourceReference(Border.BorderBrushProperty, "BeykentYellowBrush");
                        else row.BorderBrush = Brushes.Transparent;
                    }
                }

                if (redSlider != null && UiColor.TryParse(current.ResolveColor(selectedRole), out _, out byte r, out byte g, out byte b))
                {
                    redSlider.Value = r;
                    greenSlider.Value = g;
                    blueSlider.Value = b;
                }

                if (cornerSlider != null) cornerSlider.Value = current.CornerRadius;
                if (borderSlider != null) borderSlider.Value = current.BorderWidth;
                if (opacitySlider != null) opacitySlider.Value = current.PanelOpacity;
                SelectFont(bodyFontCombo, current.BodyFont);
                SelectFont(headingFontCombo, current.HeadingFont);
            }
            finally
            {
                syncing = false;
            }
        }

        private static void SelectFont(ComboBox combo, string id)
        {
            if (combo == null) return;
            combo.SelectedItem = combo.Items.OfType<ComboBoxItem>().FirstOrDefault(i => (string)i.Tag == id);
        }

        private static Brush BrushOf(string hex)
        {
            UiColor.TryParse(hex, out byte a, out byte r, out byte g, out byte b);
            var brush = new SolidColorBrush(Color.FromArgb(a, r, g, b));
            brush.Freeze();
            return brush;
        }
    }
}
