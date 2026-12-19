using System;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using AutoMotion.Models;
using AutoMotion.Services;

namespace AutoMotion;

// Zamana karşı tur: sürerken T ile başlar/biter. Başlangıç çizgisinden uzaklaşıp geri dönünce tur
// biter; en iyi tur kaydedilir ve sonraki turlarda yarı saydam hayalet araç o turu tekrar sürer.
public partial class MainWindow
{
    private readonly LapTimer lapTimer = new();
    private readonly Stopwatch lapClock = new();
    private Border lapHud;
    private TextBlock lapHudText;
    private Border lapStartLine;
    private Image ghostImage;
    private ScaleTransform ghostMirror;

    private void ToggleTimeTrial()
    {
        if (lapTimer.Running) { StopTimeTrial(); return; }
        if (drivenVehicle == null) return;

        lapTimer.Start(drivenVehicle.X);
        lapClock.Restart();
        EnsureLapVisuals();
        double floor = monitorFloors.Count > 0 ? monitorFloors[0].FloorY : RenderCanvas.ActualHeight;
        Canvas.SetLeft(lapStartLine, drivenVehicle.X - 2);
        Canvas.SetTop(lapStartLine, floor - 120);
        lapStartLine.Height = 120;
        lapHud.Visibility = Visibility.Visible;
        lapStartLine.Visibility = Visibility.Visible;
        ShowToast(Loc.T("msg.tur_basladi"));
    }

    private void StopTimeTrial()
    {
        lapTimer.Stop();
        lapClock.Reset();
        if (lapHud != null) lapHud.Visibility = Visibility.Collapsed;
        if (lapStartLine != null) lapStartLine.Visibility = Visibility.Collapsed;
        if (ghostImage != null) ghostImage.Visibility = Visibility.Collapsed;
    }

    private void EnsureLapVisuals()
    {
        if (lapHud != null) return;
        lapHudText = new TextBlock { FontWeight = FontWeights.Bold, FontSize = 14, Foreground = Brushes.White };
        lapHud = new Border
        {
            Background = new SolidColorBrush(Color.FromArgb(200, 15, 26, 44)),
            BorderBrush = new SolidColorBrush(Color.FromRgb(61, 169, 252)),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(4),
            Padding = new Thickness(10, 4, 10, 4),
            Child = lapHudText,
            IsHitTestVisible = false,
        };
        Canvas.SetTop(lapHud, 12);
        Panel.SetZIndex(lapHud, 9000);
        RenderCanvas.Children.Add(lapHud);

        lapStartLine = new Border
        {
            Width = 4,
            Background = new LinearGradientBrush(Colors.Transparent, Color.FromRgb(255, 214, 64), 90),
            IsHitTestVisible = false,
        };
        Panel.SetZIndex(lapStartLine, 8999);
        RenderCanvas.Children.Add(lapStartLine);

        ghostMirror = new ScaleTransform(1, 1);
        ghostImage = new Image
        {
            Opacity = 0.4,
            Stretch = Stretch.Fill,
            IsHitTestVisible = false,
            RenderTransformOrigin = new Point(0.5, 0.5),
            RenderTransform = ghostMirror,
            Visibility = Visibility.Collapsed,
        };
        Panel.SetZIndex(ghostImage, 8998);
        RenderCanvas.Children.Add(ghostImage);
    }

    /// <summary>Oyun döngüsünden her karede çağrılır.</summary>
    private void UpdateTimeTrial()
    {
        if (!lapTimer.Running) return;
        if (drivenVehicle == null) { StopTimeTrial(); return; }

        double dt = lapClock.Elapsed.TotalSeconds;
        lapClock.Restart();
        var vehicle = drivenVehicle;
        var finished = lapTimer.Tick(dt, vehicle.X, vehicle.Y, vehicle.FacingLeft);
        if (finished is var (seconds, samples)) OnLapFinished(vehicle, seconds, samples);

        var best = settings.Current.BestLap;
        lapHudText.Text = Loc.T("ui.tur_sayaci", LapTimer.Format(lapTimer.Elapsed),
            best != null && best.Seconds > 0 ? LapTimer.Format(best.Seconds) : "-");
        lapHud.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        Canvas.SetLeft(lapHud, (RenderCanvas.ActualWidth - lapHud.DesiredSize.Width) / 2);
        UpdateGhost(best);
    }

    private void OnLapFinished(Vehicle vehicle, double seconds, System.Collections.Generic.List<GhostSample> samples)
    {
        var best = settings.Current.BestLap;
        if (best == null || best.Seconds <= 0 || seconds < best.Seconds)
        {
            var visual = GetVisualForVehicle(vehicle);
            double width = vehicle.Width * 1.8;
            settings.Current.BestLap = new BestLap
            {
                Seconds = seconds,
                ImagePath = visual?.ImagePath ?? "",
                DisplayWidth = width,
                DisplayHeight = visual != null && visual.AspectRatio > 0 ? width / visual.AspectRatio : vehicle.Height,
                VehicleHeight = vehicle.Height,
                Samples = samples,
            };
            settings.Save();
            soundEngine.PlayCash();
            ShowBannerVehicle(Loc.T("msg.tur_en_iyi", LapTimer.Format(seconds)));
        }
        else
        {
            ShowToast(Loc.T("msg.tur_bitti", LapTimer.Format(seconds), LapTimer.Format(seconds - best.Seconds)));
        }
    }

    private void UpdateGhost(BestLap best)
    {
        var sample = best != null && !string.IsNullOrEmpty(best.ImagePath) && best.Samples.Count > 1
            ? LapTimer.SampleAt(best.Samples, lapTimer.Elapsed)
            : null;
        if (sample == null || lapTimer.Elapsed > best.Seconds)
        {
            ghostImage.Visibility = Visibility.Collapsed;
            return;
        }
        if (ghostImage.Source == null || ghostImage.Tag as string != best.ImagePath)
        {
            ghostImage.Source = GetVehicleBitmap(best.ImagePath);
            ghostImage.Tag = best.ImagePath;
        }
        ghostImage.Width = best.DisplayWidth;
        ghostImage.Height = best.DisplayHeight;
        ghostMirror.ScaleX = sample.FacingLeft ? 1 : -1;
        Canvas.SetLeft(ghostImage, sample.X - best.DisplayWidth / 2);
        Canvas.SetTop(ghostImage, sample.Y + best.VehicleHeight / 2 - best.DisplayHeight);
        ghostImage.Visibility = Visibility.Visible;
    }
}
