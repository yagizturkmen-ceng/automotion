using System;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using AutoMotion.Models;

namespace AutoMotion
{
    // Gelişmiş çift kadranlı gösterge: solda hız kadranı, ortada vites kolu, sağda devir saati,
    // altta hararet ve yakıt. Vites sekmesi bu düzeni dar halde kullanır; sadece araçlar modunda
    // sürüş sırasında aynı gövde yüzen panele taşınır ve geniş (tek sıra) hale geçer. Gövde taşındığı
    // için vites kolu, otomatik düğmesi ve kadranlar tek kopya kalır, iki yerde ayrı güncelleme yok.
    public partial class MainWindow
    {
        private double speedoMax = 200;
        private double speedoNeedleAngle = -TachoSweep;
        private int fuelShownPercent = -1;

        private double SpeedoAngle(double kmh) => -TachoSweep + 2 * TachoSweep * Math.Clamp(kmh / speedoMax, 0, 1.04);

        private Path SpeedoArc(double from, double to, double radius, Brush brush, double thickness)
        {
            double a0 = SpeedoAngle(from), a1 = SpeedoAngle(to);
            var figure = new PathFigure { StartPoint = TachoPoint(a0, radius), IsClosed = false };
            figure.Segments.Add(new ArcSegment(TachoPoint(a1, radius), new Size(radius, radius), 0, a1 - a0 > 180, SweepDirection.Clockwise, true));
            var geometry = new PathGeometry();
            geometry.Figures.Add(figure);
            geometry.Freeze();
            return new Path { Data = geometry, Stroke = brush, StrokeThickness = thickness };
        }

        /// <summary>Hız kadranını aracın gerçek tepe hızına göre çizer (devir saatiyle aynı geometri).</summary>
        private void BuildSpeedometer(Vehicle vehicle)
        {
            SpeedoDialCanvas.Children.Clear();
            var (max, labelEvery) = DashGauge.SpeedoScale(vehicle.RealTopSpeedKmh);
            speedoMax = max;
            double minor = labelEvery / 2;
            var textBrush = Hex("#C9D6E8");

            SpeedoDialCanvas.Children.Add(SpeedoArc(0, speedoMax, TachoRadius, Hex("#2A3F5F"), 2));
            SpeedoDialCanvas.Children.Add(SpeedoArc(0, Math.Min(vehicle.RealTopSpeedKmh, speedoMax), TachoRadius + 3, (Brush)FindResource("BeykentYellowBrush"), 2.5));

            int steps = (int)Math.Round(speedoMax / minor);
            for (int i = 0; i <= steps; i++)
            {
                double value = i * minor;
                bool labelled = i % 2 == 0;
                double angle = SpeedoAngle(value);
                var outer = TachoPoint(angle, TachoRadius + 1);
                var inner = TachoPoint(angle, TachoRadius - (labelled ? 8 : 4));
                SpeedoDialCanvas.Children.Add(new Line
                {
                    X1 = outer.X, Y1 = outer.Y, X2 = inner.X, Y2 = inner.Y,
                    Stroke = textBrush,
                    StrokeThickness = labelled ? 1.6 : 0.9
                });
                if (!labelled) continue;

                var pos = TachoPoint(angle, TachoRadius - 16);
                var label = new TextBlock
                {
                    Text = value.ToString("0", CultureInfo.InvariantCulture),
                    FontSize = 9,
                    Foreground = textBrush,
                    Width = 24,
                    TextAlignment = TextAlignment.Center
                };
                Canvas.SetLeft(label, pos.X - 12);
                Canvas.SetTop(label, pos.Y - 6);
                SpeedoDialCanvas.Children.Add(label);
            }

            speedoNeedleAngle = SpeedoAngle(SpeedKmh(vehicle));
            SpeedoNeedleRotate.Angle = speedoNeedleAngle;
            fuelShownPercent = -1;
        }

        private static double SpeedKmh(Vehicle v) =>
            Math.Sqrt(v.VelocityX * v.VelocityX + v.VelocityY * v.VelocityY) * Vehicle.SpeedDisplayScale;

        /// <summary>Her karede hız ibresini ve yakıt çubuğunu tazeler (UpdateTachometer içinden).</summary>
        private void UpdateSpeedoAndFuel(Vehicle vehicle, double dt)
        {
            double target = SpeedoAngle(SpeedKmh(vehicle));
            speedoNeedleAngle += (target - speedoNeedleAngle) * (1.0 - Math.Pow(1.0 - 0.35, dt));
            SpeedoNeedleRotate.Angle = speedoNeedleAngle;

            if (vehicle.MaxFuel <= 0)
            {
                FuelGaugePanel.Visibility = Visibility.Collapsed;
                return;
            }
            FuelGaugePanel.Visibility = Visibility.Visible;
            double fraction = UiLayoutRules.BarFraction(vehicle.Fuel, vehicle.MaxFuel);
            int percent = (int)Math.Round(fraction * 100);
            if (percent == fuelShownPercent) return;
            fuelShownPercent = percent;
            FuelGaugeBar.Value = fraction;
            FuelGaugeTxt.Text = "%" + percent.ToString(CultureInfo.InvariantCulture);
        }

        // ---------------- Yüzen panel ----------------

        private Panel gearBodyHome;
        private int gearBodyHomeIndex;
        private Visibility gearBodyHomeVisibility = Visibility.Visible;
        private bool dashClusterDocked;

        /// <summary>
        /// Yüzen paneli duruma göre açar ya da kapatır: sadece araçlar modunda bir araç sürülürken
        /// görünür; kullanıcı kapattıysa yerinde yeniden açma düğmesi kalır.
        /// </summary>
        private void UpdateDashClusterMode()
        {
            bool wanted = allUIHidden && drivenVehicle != null;
            bool open = wanted && !settings.Current.DashClusterClosed;
            bool wasOpen = DashCluster.Visibility == Visibility.Visible;

            if (open && !dashClusterDocked) DockGearBodyToCluster();
            else if (!open && dashClusterDocked) ReturnGearBodyToPanel();

            DashCluster.Visibility = open ? Visibility.Visible : Visibility.Collapsed;
            DashReopenBtn.Visibility = wanted && !open ? Visibility.Visible : Visibility.Collapsed;
            if (open)
            {
                DashClusterTitle.Text = GearVehicleNameTxt.Text;
                if (!wasOpen) PlaceDashCluster();
            }
            else if (wanted)
            {
                Canvas.SetLeft(DashReopenBtn, Math.Max(0, settings.Current.DashClusterLeft));
                Canvas.SetTop(DashReopenBtn, settings.Current.DashClusterTop >= 0 ? settings.Current.DashClusterTop : Math.Max(0, DashLayer.ActualHeight - 140));
            }
            renderedRectCache.Remove(DashCluster);
            renderedRectCache.Remove(DashReopenBtn);
        }

        private void DockGearBodyToCluster()
        {
            gearBodyHome = GearPanelBody.Parent as Panel;
            if (gearBodyHome == null) return;
            gearBodyHomeIndex = gearBodyHome.Children.IndexOf(GearPanelBody);
            gearBodyHomeVisibility = GearPanelBody.Visibility;
            gearBodyHome.Children.Remove(GearPanelBody);
            GearPanelBody.Visibility = Visibility.Visible;
            DashClusterHost.Child = GearPanelBody;
            SetDashClusterWide(true);
            dashClusterDocked = true;
        }

        private void ReturnGearBodyToPanel()
        {
            DashClusterHost.Child = null;
            if (gearBodyHome != null)
                gearBodyHome.Children.Insert(Math.Clamp(gearBodyHomeIndex, 0, gearBodyHome.Children.Count), GearPanelBody);
            GearPanelBody.Visibility = gearBodyHomeVisibility;
            SetDashClusterWide(false);
            dashClusterDocked = false;
        }

        /// <summary>Geniş: kadranlar ve kol tek sırada. Dar (vites sekmesi): kadranlar yan yana, kol altlarında.</summary>
        private void SetDashClusterWide(bool wide)
        {
            Grid.SetRow(GearCenterStack, wide ? 0 : 1);
            Grid.SetColumn(GearCenterStack, wide ? 1 : 0);
            Grid.SetColumnSpan(GearCenterStack, wide ? 1 : 3);
            GearCenterStack.Margin = wide ? new Thickness(16, 0, 6, 0) : new Thickness(0, 10, 0, 0);
            SpeedoDial.VerticalAlignment = wide ? VerticalAlignment.Center : VerticalAlignment.Top;
            TachoDial.VerticalAlignment = SpeedoDial.VerticalAlignment;
            GearHintsStack.Visibility = wide ? Visibility.Collapsed : Visibility.Visible;
            GearVehicleNameTxt.Visibility = wide ? Visibility.Collapsed : Visibility.Visible;
        }

        /// <summary>Kayıtlı konuma, yoksa ekranın alt ortasına yerleştirir; ekran dışına taşmaz.</summary>
        private void PlaceDashCluster()
        {
            SetPanelScale(DashCluster, settings.Current.DashClusterScale);
            DashCluster.UpdateLayout();
            // Boyut artık ölçüldü: daha küçük bir ekranda açıldıysa sığacak ölçeğe iner (kayıt değişmez).
            SetPanelScale(DashCluster, settings.Current.DashClusterScale);
            double scale = GetPanelScale(DashCluster);
            double w = DashCluster.ActualWidth * scale, h = DashCluster.ActualHeight * scale;
            double areaW = DashLayer.ActualWidth, areaH = DashLayer.ActualHeight;
            double left = settings.Current.DashClusterLeft;
            double top = settings.Current.DashClusterTop;
            if (left < 0 || top < 0)
            {
                left = (areaW - w) / 2;
                top = areaH - h - 90;
            }
            if (areaW > 0) left = Math.Clamp(left, 0, Math.Max(0, areaW - w));
            if (areaH > 0) top = Math.Clamp(top, 0, Math.Max(0, areaH - h));
            Canvas.SetLeft(DashCluster, left);
            Canvas.SetTop(DashCluster, top);
        }

        private void DashClusterHeader_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
        {
            PanelHeader_MouseLeftButtonUp(sender, e);
            SaveDashClusterPlacement();
            renderedRectCache.Remove(DashCluster);
        }

        private void SaveDashClusterPlacement()
        {
            settings.Current.DashClusterLeft = Canvas.GetLeft(DashCluster);
            settings.Current.DashClusterTop = Canvas.GetTop(DashCluster);
            settings.Save();
        }

        // ---------------- Kenardan boyutlandırma (sürükleme akışı MainWindow.Panels.cs'de ortak) ----------------

        /// <summary>Panelin pencere koordinatındaki kutusu (gölge hariç, ölçek dahil).</summary>
        private Rect DashClusterRect() => DashCluster.TransformToAncestor(this)
            .TransformBounds(new Rect(0, 0, DashCluster.ActualWidth, DashCluster.ActualHeight));

        private ResizeEdge DashClusterEdgeAt(Point windowPoint)
        {
            var r = DashClusterRect();
            return DashClusterRules.EdgeAt(windowPoint.X - r.X, windowPoint.Y - r.Y, r.Width, r.Height, GetPanelScale(DashCluster)) switch
            {
                (-1, -1) => ResizeEdge.TopLeft,
                (1, -1) => ResizeEdge.TopRight,
                (-1, 1) => ResizeEdge.BottomLeft,
                (1, 1) => ResizeEdge.BottomRight,
                (-1, _) => ResizeEdge.Left,
                (1, _) => ResizeEdge.Right,
                (_, -1) => ResizeEdge.Top,
                (_, 1) => ResizeEdge.Bottom,
                _ => ResizeEdge.None
            };
        }

        private void DashClusterClose_Click(object sender, RoutedEventArgs e)
        {
            settings.Current.DashClusterLeft = Canvas.GetLeft(DashCluster);
            settings.Current.DashClusterTop = Canvas.GetTop(DashCluster);
            settings.Current.DashClusterClosed = true;
            settings.Save();
            UpdateDashClusterMode();
            PlayUiClick();
        }

        private void DashReopen_Click(object sender, RoutedEventArgs e)
        {
            settings.Current.DashClusterClosed = false;
            settings.Save();
            UpdateDashClusterMode();
            PlayUiClick();
        }
    }
}
