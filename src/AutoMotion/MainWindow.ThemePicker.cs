using System;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using AutoMotion.Services;

namespace AutoMotion
{
    // Tema düğmesine (🎨) basılı tutunca (ya da sağ tıklayınca) düğmenin hemen altında küçük bir
    // seçim penceresi açılır: her tema küçük bir önizlemeyle gösterilir, tıklanan tema uygulanır.
    // Kısa tıklama eskisi gibi bir sonraki temaya geçer. Ayrı bir Popup penceresi olduğu için
    // tıklama geçirgenliği (InteractiveSurfaces) ona dokunmaz.
    public partial class MainWindow
    {
        private const double ThemePreviewWidth = 76;
        private const double ThemePreviewHeight = 46;

        private DispatcherTimer themeHoldTimer;
        private bool themeHoldOpened;
        private Popup themePopup;

        private void ThemeBtn_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            themeHoldOpened = false;
            if (themeHoldTimer == null)
            {
                themeHoldTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(450) };
                themeHoldTimer.Tick += (s, a) =>
                {
                    themeHoldTimer.Stop();
                    themeHoldOpened = true;
                    ThemeBtn.ReleaseMouseCapture();
                    ShowThemePicker();
                };
            }
            themeHoldTimer.Stop();
            themeHoldTimer.Start();
        }

        private void ThemeBtn_HoldCancel(object sender, MouseEventArgs e) => themeHoldTimer?.Stop();

        private void ThemeBtn_MouseRightButtonUp(object sender, MouseButtonEventArgs e)
        {
            e.Handled = true;
            ShowThemePicker();
        }

        private void ShowThemePicker()
        {
            if (themePopup != null) themePopup.IsOpen = false;

            var grid = new UniformGrid { Columns = 4 };
            for (int i = 0; i < themeEngine.ThemeCount; i++) grid.Children.Add(MakeThemeTile(i));

            var title = new TextBlock { Text = Loc.T("theme.picker.title"), FontSize = 11, FontWeight = FontWeights.Bold, Margin = new Thickness(4, 0, 0, 6) };
            title.SetResourceReference(TextBlock.ForegroundProperty, "UiTextBrush");

            var stack = new StackPanel();
            stack.Children.Add(title);
            stack.Children.Add(grid);

            var frame = new Border { CornerRadius = new CornerRadius(8), BorderThickness = new Thickness(1.5), Padding = new Thickness(8), Child = stack, Focusable = true };
            frame.SetResourceReference(Border.BackgroundProperty, "UiSurfaceBrush");
            frame.SetResourceReference(Border.BorderBrushProperty, "UiHighlightBrush");
            frame.KeyDown += (s, e) => { if (e.Key == Key.Escape) themePopup.IsOpen = false; };

            themePopup = new Popup
            {
                AllowsTransparency = true,
                StaysOpen = false,
                PlacementTarget = ThemeBtn,
                Placement = PlacementMode.Bottom,
                PopupAnimation = PopupAnimation.Fade,
                Child = frame,
            };
            themePopup.Closed += (s, e) => themePopup = null;
            themePopup.IsOpen = true;
            frame.Focus();
        }

        private FrameworkElement MakeThemeTile(int theme)
        {
            bool selected = theme == currentTheme;

            var preview = new Grid { Width = ThemePreviewWidth, Height = ThemePreviewHeight };
            // Şeffaf temalar masaüstünü gösterdiği için altta masaüstünü andıran bir zemin var.
            preview.Children.Add(new Rectangle { Fill = new LinearGradientBrush(Color.FromRgb(90, 107, 125), Color.FromRgb(47, 59, 72), 90) });
            preview.Children.Add(new Rectangle { Fill = ThemeEngine.BackgroundFor(theme) });
            preview.Children.Add(new Rectangle { Fill = MakeGridTile(ThemeEngine.GridFor(theme)) });
            // Küçük bir araç silüeti: temanın araç üstünde nasıl duracağını gösterir.
            var car = new Canvas { Width = 30, Height = 14, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 0, 0, 6) };
            var body = new Rectangle { Width = 30, Height = 8, RadiusX = 3, RadiusY = 3, Fill = new SolidColorBrush(Color.FromRgb(224, 79, 95)) };
            Canvas.SetTop(body, 3);
            var cabin = new Rectangle { Width = 14, Height = 6, RadiusX = 2, RadiusY = 2, Fill = new SolidColorBrush(Color.FromRgb(190, 60, 76)) };
            Canvas.SetLeft(cabin, 8);
            car.Children.Add(cabin);
            car.Children.Add(body);
            foreach (double x in new[] { 4.0, 20.0 })
            {
                var wheel = new Ellipse { Width = 6, Height = 6, Fill = Brushes.Black };
                Canvas.SetLeft(wheel, x);
                Canvas.SetTop(wheel, 8);
                car.Children.Add(wheel);
            }
            preview.Children.Add(car);

            var previewFrame = new Border { CornerRadius = new CornerRadius(5), BorderThickness = new Thickness(2), Child = preview, ClipToBounds = true };
            if (selected) previewFrame.SetResourceReference(Border.BorderBrushProperty, "UiAccentSoftBrush");
            else previewFrame.BorderBrush = Brushes.Transparent;

            var name = new TextBlock { Text = Loc.T(ThemeEngine.NameKey(theme)), FontSize = 9, TextAlignment = TextAlignment.Center, TextWrapping = TextWrapping.Wrap, Width = ThemePreviewWidth + 4, Margin = new Thickness(0, 2, 0, 0) };
            name.SetResourceReference(TextBlock.ForegroundProperty, "UiTextBrush");
            if (selected) name.FontWeight = FontWeights.Bold;

            var tile = new StackPanel { Margin = new Thickness(3), Cursor = Cursors.Hand, Background = Brushes.Transparent, ToolTip = name.Text };
            tile.Children.Add(previewFrame);
            tile.Children.Add(name);
            if (!selected)
            {
                tile.MouseEnter += (s, e) => previewFrame.SetResourceReference(Border.BorderBrushProperty, "UiHighlightBrush");
                tile.MouseLeave += (s, e) => previewFrame.BorderBrush = Brushes.Transparent;
            }
            tile.MouseLeftButtonUp += (s, e) => SelectThemeFromPicker(theme);
            AutomationProperties.SetName(tile, name.Text);
            return tile;
        }

        private static Brush MakeGridTile(Brush lineBrush)
        {
            var pen = new Pen(lineBrush, 1);
            var lines = new GeometryGroup();
            lines.Children.Add(new LineGeometry(new Point(0, 0), new Point(10, 0)));
            lines.Children.Add(new LineGeometry(new Point(0, 0), new Point(0, 10)));
            var brush = new DrawingBrush(new GeometryDrawing(null, pen, lines))
            {
                TileMode = TileMode.Tile,
                Viewport = new Rect(0, 0, 10, 10),
                ViewportUnits = BrushMappingMode.Absolute,
                Viewbox = new Rect(0, 0, 10, 10),
                ViewboxUnits = BrushMappingMode.Absolute,
            };
            brush.Freeze();
            return brush;
        }

        private void SelectThemeFromPicker(int theme)
        {
            if (themePopup != null) themePopup.IsOpen = false;
            currentTheme = theme;
            themeEngine.SetTheme(theme);
            settings.Current.ThemeIndex = theme;
            settings.Save();
            PlayUiClick();
        }
    }
}
