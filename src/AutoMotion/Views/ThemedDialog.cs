using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;

namespace AutoMotion.Views
{
    /// <summary>Temalı soru kutusundaki bir düğme.</summary>
    public sealed record DialogChoice(string Label, bool Danger = false, bool Secondary = false);

    /// <summary>
    /// Uygulamanın panelleriyle aynı görünen pencereler: çerçevesiz, kalın siyah kenarlı ve gölgeli
    /// kutu, piksel yazı tipi ve temanın renkleri. Windows'un MessageBox'ı ve sağ tık menüsü yerine.
    /// </summary>
    public static class ThemedDialog
    {
        private static T Res<T>(string key) where T : class => Application.Current?.TryFindResource(key) as T;

        /// <summary>Panel kutusu: içerik, başlık ve kapatma düğmesiyle; pencere sürüklenebilir.</summary>
        public static Window CreateWindow(Window owner, string title, UIElement content, double width, Action onClose = null)
        {
            var root = new StackPanel();

            var header = new DockPanel { Background = Brushes.Transparent, Cursor = Cursors.SizeAll, Margin = new Thickness(0, 0, 0, 10) };
            var close = new Button { Content = "X", Width = 18, Height = 18, FontSize = 8 };
            if (Res<Style>("IconButtonClose") is Style closeStyle) close.Style = closeStyle;
            close.SetResourceReference(Control.FontFamilyProperty, "PixelFont");
            DockPanel.SetDock(close, Dock.Right);
            header.Children.Add(close);
            var grip = new TextBlock { Text = "⠿", FontSize = 10, Margin = new Thickness(0, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center, IsHitTestVisible = false };
            grip.SetResourceReference(TextBlock.ForegroundProperty, "UiHighlightBrush");
            header.Children.Add(grip);
            var caption = new TextBlock { Text = title, FontSize = 8, FontWeight = FontWeights.Bold, Foreground = Brushes.White, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis, IsHitTestVisible = false };
            caption.SetResourceReference(TextBlock.FontFamilyProperty, "PixelFont");
            header.Children.Add(caption);
            root.Children.Add(header);
            root.Children.Add(content);

            var panel = new Border { Child = root, Padding = new Thickness(15), Margin = new Thickness(0, 0, 10, 10) };
            if (Res<Style>("TabbedPanel") is Style panelStyle) panel.Style = panelStyle;
            panel.SetResourceReference(TextElement.FontFamilyProperty, "BodyFont");
            panel.SetResourceReference(TextElement.ForegroundProperty, "UiTextBrush");
            TextElement.SetFontSize(panel, 9);
            TextOptions.SetTextRenderingMode(panel, TextRenderingMode.Aliased);
            panel.UseLayoutRounding = true;
            panel.SnapsToDevicePixels = true;

            var window = new Window
            {
                Title = title,
                Content = panel,
                Width = width,
                SizeToContent = SizeToContent.Height,
                WindowStyle = WindowStyle.None,
                AllowsTransparency = true,
                Background = Brushes.Transparent,
                ResizeMode = ResizeMode.NoResize,
                WindowStartupLocation = WindowStartupLocation.CenterScreen,
                ShowInTaskbar = false,
                Topmost = true,
            };
            close.Click += (s, e) => { onClose?.Invoke(); window.Close(); };
            header.MouseLeftButtonDown += (s, e) => { try { window.DragMove(); } catch (InvalidOperationException) { } };
            window.KeyDown += (s, e) => { if (e.Key == Key.Escape) { onClose?.Invoke(); window.Close(); } };
            return window;
        }

        public static Button Button(string label, RoutedEventHandler click, bool danger = false, bool secondary = false)
        {
            var b = new Button { Content = label, Padding = new Thickness(8, 4, 8, 4), FontSize = 8, Margin = new Thickness(0, 0, 6, 6), HorizontalAlignment = HorizontalAlignment.Left };
            if (Res<Style>("ModernButton") is Style style) b.Style = style;
            if (danger) b.Background = new SolidColorBrush(Color.FromRgb(0xFF, 0x4B, 0x4B));
            else if (secondary) b.SetResourceReference(Control.BackgroundProperty, "LightBgBrush");
            if (click != null) b.Click += click;
            return b;
        }

        /// <summary>Temalı soru kutusu. Basılan düğmenin sırasını döndürür; kapatılırsa ya da Esc ile -1.</summary>
        public static int Ask(Window owner, string title, string message, params DialogChoice[] choices)
        {
            int result = -1;
            var body = new StackPanel();
            body.Children.Add(new TextBlock { Text = message, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 12) });
            var buttons = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Right };
            body.Children.Add(buttons);

            var window = CreateWindow(owner, title, body, 400);
            Button last = null;
            for (int i = 0; i < choices.Length; i++)
            {
                int index = i;
                var c = choices[i];
                last = Button(c.Label, (s, e) => { result = index; window.Close(); }, c.Danger, c.Secondary);
                buttons.Children.Add(last);
            }
            // Güvenli seçenek (son düğme, genelde "Hayır"/"İptal") odakta: yanlışlıkla Enter bir şey yapmaz.
            window.Loaded += (s, e) => last?.Focus();
            if (owner != null && owner.IsVisible) window.Owner = owner;
            window.ShowDialog();
            return result;
        }

        /// <summary>Temalı liste: koyu yüzey, siyah kalın kenar; seçili satır sarı zemin üstünde siyah yazı.</summary>
        public static ListBox List(double height)
        {
            var list = new ListBox { Height = height, BorderThickness = new Thickness(3), Padding = new Thickness(2), FontSize = 9 };
            list.SetResourceReference(Control.BackgroundProperty, "UiSurfaceBrush");
            list.SetResourceReference(Control.ForegroundProperty, "UiTextBrush");
            list.SetResourceReference(Control.BorderBrushProperty, "TextBlackBrush");
            ScrollViewer.SetHorizontalScrollBarVisibility(list, ScrollBarVisibility.Disabled);

            var border = new FrameworkElementFactory(typeof(Border)) { Name = "Bd" };
            border.SetValue(Border.PaddingProperty, new Thickness(4, 3, 4, 3));
            border.SetValue(Border.BackgroundProperty, Brushes.Transparent);
            border.AppendChild(new FrameworkElementFactory(typeof(ContentPresenter)));
            var template = new ControlTemplate(typeof(ListBoxItem)) { VisualTree = border };

            var hover = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true };
            hover.Setters.Add(new Setter(Border.BackgroundProperty, Res<Brush>("NavyDeepBrush") ?? Brushes.MidnightBlue, "Bd"));
            template.Triggers.Add(hover);
            var selected = new Trigger { Property = ListBoxItem.IsSelectedProperty, Value = true };
            selected.Setters.Add(new Setter(Border.BackgroundProperty, Res<Brush>("BeykentYellowBrush") ?? Brushes.Gold, "Bd"));
            selected.Setters.Add(new Setter(Control.ForegroundProperty, Res<Brush>("TextBlackBrush") ?? Brushes.Black));
            template.Triggers.Add(selected);

            var item = new Style(typeof(ListBoxItem));
            item.Setters.Add(new Setter(Control.TemplateProperty, template));
            item.Setters.Add(new Setter(FrameworkElement.CursorProperty, Cursors.Hand));
            list.ItemContainerStyle = item;
            return list;
        }

        /// <summary>
        /// Temalı seçim listesi (sağ tık menüsü yerine): arama kutusu, liste ve Aç düğmesi.
        /// Seçilince <paramref name="picked"/> çağrılır; pencere beklemeden açılır.
        /// </summary>
        public static void Choose(Window owner, string title, string searchLabel, string openLabel,
            IReadOnlyList<string> items, Action<int> picked)
        {
            var body = new StackPanel();
            var search = new TextBox { FontSize = 9, Margin = new Thickness(0, 0, 0, 4) };
            if (Res<Style>("ModernTextBox") is Style tbStyle) search.Style = tbStyle;
            System.Windows.Automation.AutomationProperties.SetName(search, searchLabel);
            body.Children.Add(search);
            var list = List(220);
            body.Children.Add(list);
            var buttons = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 6, 0, 0) };
            body.Children.Add(buttons);

            var window = CreateWindow(owner, title, body, 360);
            void Fill(string filter)
            {
                list.Items.Clear();
                for (int i = 0; i < items.Count; i++)
                    if (string.IsNullOrWhiteSpace(filter) || items[i].Contains(filter.Trim(), StringComparison.CurrentCultureIgnoreCase))
                        list.Items.Add(new ListBoxItem { Content = items[i], Tag = i });
                if (list.Items.Count > 0) list.SelectedIndex = 0;
            }
            void Pick()
            {
                if (list.SelectedItem is ListBoxItem { Tag: int index })
                {
                    window.Close();
                    picked(index);
                }
            }
            search.TextChanged += (s, e) => Fill(search.Text);
            search.KeyDown += (s, e) => { if (e.Key == Key.Enter) Pick(); };
            list.MouseDoubleClick += (s, e) => Pick();
            buttons.Children.Add(Button(openLabel, (s, e) => Pick()));
            Fill("");
            window.Loaded += (s, e) => search.Focus();
            window.Show();
        }
    }
}
