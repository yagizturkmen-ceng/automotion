using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace AutoMotion
{
    // Bildirim aracı: önemli mesajlarda ekranın altından pankart çeken bir araç geçer.
    public partial class MainWindow
    {
        private int activeBanners;

        /// <summary>Mesajı pankartlı bir araçla ekranın altından geçirir. Aynı anda en fazla 2 tane;
        /// fazlası ve "düşük efekt" modunda normal bildirim (toast) gösterilir.</summary>
        private void ShowBannerVehicle(string text)
        {
            if (lowEffectsMode || activeBanners >= 2 || RenderCanvas.ActualWidth <= 0)
            {
                ShowToast(text);
                return;
            }

            var bitmap = GetVehicleBitmap("/Assets/Vehicles/car/car_sedan.png");
            var car = new Image { Source = bitmap, Height = 46, Stretch = Stretch.Uniform };
            var banner = new Border
            {
                Background = new SolidColorBrush(Color.FromRgb(255, 214, 64)),
                BorderBrush = Brushes.Black,
                BorderThickness = new Thickness(2),
                CornerRadius = new CornerRadius(3),
                Padding = new Thickness(10, 4, 10, 4),
                Margin = new Thickness(0, 0, 0, 10),
                VerticalAlignment = VerticalAlignment.Bottom,
                Child = new TextBlock { Text = text, FontWeight = FontWeights.Bold, FontSize = 13, Foreground = Brushes.Black }
            };
            var rope = new Border { Width = 18, Height = 2, Background = Brushes.Black, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 0, 0, 22) };
            // Görsel sola bakıyor: araç önde (solda), pankart arkada (sağda) - sağdan sola geçer.
            var row = new StackPanel { Orientation = Orientation.Horizontal, IsHitTestVisible = false };
            row.Children.Add(car);
            row.Children.Add(rope);
            row.Children.Add(banner);
            row.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));

            double floor = monitorFloors.Count > 0 ? monitorFloors[0].FloorY : RenderCanvas.ActualHeight;
            Canvas.SetTop(row, floor - row.DesiredSize.Height - 2);
            Panel.SetZIndex(row, 9000);
            RenderCanvas.Children.Add(row);
            activeBanners++;

            double from = RenderCanvas.ActualWidth + 20, to = -row.DesiredSize.Width - 20;
            var anim = new DoubleAnimation(from, to, TimeSpan.FromSeconds(Math.Clamp((from - to) / 260.0, 6, 14)));
            anim.Completed += (_, _) => { RenderCanvas.Children.Remove(row); activeBanners--; };
            row.BeginAnimation(Canvas.LeftProperty, anim);
            soundEngine?.PlayHorn("car");
        }
    }
}
