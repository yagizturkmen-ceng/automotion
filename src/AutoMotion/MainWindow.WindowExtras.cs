using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using AutoMotion.Models;
using AutoMotion.Services;

namespace AutoMotion;

/// <summary>
/// Pencere ekleri: araç pencereyi halatla çeker, sallar, öne getirir; tek dokunuşla masaüstünü
/// gösterir ve küçülttüklerini geri getirir. Hepsi geri alınabilir işlerdir.
/// </summary>
public partial class MainWindow
{
    [DllImport("user32.dll")] private static extern bool SetForegroundWindow(IntPtr hWnd);

    private readonly List<IntPtr> desktopShownWindows = new();

    /// <summary>Araç yerde durur, başlık çubuğuna halat atar ve pencereyi ekranın ortasına doğru çeker.</summary>
    private void StartTow(IntPtr hwnd, Vehicle v)
    {
        if (IsZoomed(hwnd) || !GetWindowRect(hwnd, out var wr) || !TryGetWorkArea(hwnd, out var work)) return;

        // İş bu noktadan sonra çekme zamanlayıcısının: pencere işi bırakılır ama araç yolu korunur.
        windowJob = null;

        var dpi = VisualTreeHelper.GetDpi(this);
        double sx = dpi.DpiScaleX, sy = dpi.DpiScaleY;
        int widthPx = wr.Right - wr.Left;
        double grabX = (wr.Left + widthPx / 2.0) / sx - Left;
        double grabY = wr.Top / sy - Top + WindowButtonRules.CaptionHeight / 2;
        double destX = WindowButtonRules.DragDestinationX(grabX, RenderCanvas.ActualWidth);

        v.CustomPath.Clear();
        v.CustomPath.Add(new Point(destX, v.Y));
        v.FreeRoamPath = true;
        soundEngine?.PlayRev(v.Type);

        var rope = new Line { StrokeThickness = 3, IsHitTestVisible = false, StrokeDashArray = new DoubleCollection { 2, 1 } };
        rope.SetResourceReference(Shape.StrokeProperty, "BeykentYellowBrush");
        RenderCanvas.Children.Add(rope);

        var started = DateTime.UtcNow;
        var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(30) };
        timer.Tick += (s, e) =>
        {
            bool vehicleGone = !gameCore.AutoMotions.Contains(v) || v.IsDestroyed || v.IsDragged || v.IsDriven;
            bool done = Math.Abs(v.X - destX) < 20 && Math.Abs(grabX - v.X) < 6;
            if (vehicleGone || done || !IsWindow(hwnd) || DateTime.UtcNow - started > TimeSpan.FromSeconds(7))
            {
                timer.Stop();
                RenderCanvas.Children.Remove(rope);
                if (!vehicleGone)
                {
                    v.FreeRoamPath = false;
                    v.CustomPath.Clear();
                }
                return;
            }

            grabX += (v.X - grabX) * 0.18; // halat gergin ama esnek: pencere biraz geriden gelir
            int left = (int)Math.Round((grabX + Left) * sx - widthPx / 2.0);
            left = (int)Math.Clamp(left, work.Left - widthPx / 2.0, work.Right - widthPx / 2.0);
            SetWindowPos(hwnd, IntPtr.Zero, left, wr.Top, 0, 0, SwpNoSize | SwpNoZOrder | SwpNoActivate | SwpAsync);

            rope.X1 = v.X;
            rope.Y1 = v.Y - v.Height / 2;
            rope.X2 = grabX;
            rope.Y2 = grabY;
        };
        timer.Start();
    }

    /// <summary>Pencereyi sağa sola sönümlü sallar, sonra yerine bırakır.</summary>
    private void ShakeWindow(IntPtr hwnd)
    {
        if (IsZoomed(hwnd) || !GetWindowRect(hwnd, out var wr)) return;
        int[] offsets = { 14, -14, 11, -11, 7, -7, 3, -3, 0 };
        int step = 0;
        var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(35) };
        timer.Tick += (s, e) =>
        {
            if (step >= offsets.Length || !IsWindow(hwnd))
            {
                timer.Stop();
                return;
            }
            SetWindowPos(hwnd, IntPtr.Zero, wr.Left + offsets[step++], wr.Top, 0, 0, SwpNoSize | SwpNoZOrder | SwpNoActivate | SwpAsync);
        };
        timer.Start();
    }

    private void BringWindowToFront(IntPtr hwnd)
    {
        if (IsIconic(hwnd)) ShowWindowAsync(hwnd, SwRestore);
        SetForegroundWindow(hwnd);
    }

    /// <summary>Dokunulabilir bütün açık pencereleri küçültür; neyi küçülttüğünü hatırlar.</summary>
    private void ShowDesktopWithVehicle(Vehicle vehicle)
    {
        var targets = lastDesktopWindowRects
            .Select(w => new IntPtr(w.Id))
            .Where(h => !IsIconic(h) && CanTouchWindow(h, out _))
            .ToList();
        if (targets.Count == 0)
        {
            ShowToast(Loc.T("msg.win_none_near"));
            return;
        }
        var v = vehicle ?? PickNearestVehicle(new Point(RenderCanvas.ActualWidth / 2, RenderCanvas.ActualHeight));
        if (v != null) HonkBurst(v, Color.FromRgb(0x3D, 0xA9, 0xFC));
        desktopShownWindows.Clear();
        foreach (var h in targets)
        {
            ShowWindowAsync(h, SwMinimize);
            desktopShownWindows.Add(h);
        }
        ShowToast(Loc.T("msg.desktop_shown", targets.Count));
    }

    private void RestoreDesktopWindows(Vehicle vehicle)
    {
        var alive = desktopShownWindows.Where(IsWindow).ToList();
        desktopShownWindows.Clear();
        if (alive.Count == 0) return;
        var v = vehicle ?? PickNearestVehicle(new Point(RenderCanvas.ActualWidth / 2, RenderCanvas.ActualHeight));
        if (v != null) HonkBurst(v, Color.FromRgb(0xFB, 0xCA, 0x1F));
        foreach (var h in alive) ShowWindowAsync(h, SwRestore);
    }
}
