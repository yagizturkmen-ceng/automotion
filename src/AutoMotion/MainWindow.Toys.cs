using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using AutoMotion.Models;
using AutoMotion.Utilities;

namespace AutoMotion;

/// <summary>
/// Fırlatılan top ve koni: kullanıcı oyuncağı atar ya da tutup fırlatır, yakındaki araçlar
/// peşinden gidip ona çarptıkça oyuncak sekerek kaçar.
/// </summary>
public partial class MainWindow
{
    private const int MaxThrowToys = 3;
    private const int MaxChasersPerToy = 4;

    private readonly List<ThrowToy> throwToys = new();
    private readonly Dictionary<Vehicle, (ThrowToy Toy, Point Waypoint)> toyChasers = new();
    private ThrowToy heldToy;
    private Point heldToyLastPos;
    private DateTime heldToyLastTime;
    private Vector heldToyVelocity;

    private void ThrowBallBtn_Click(object sender, RoutedEventArgs e) => ThrowToyFromSide(ThrowToyKind.Ball);
    private void ThrowConeBtn_Click(object sender, RoutedEventArgs e) => ThrowToyFromSide(ThrowToyKind.Cone);

    /// <summary>Oyuncak ekranın bir kenarından yay çizerek masaüstüne atılır.</summary>
    private void ThrowToyFromSide(ThrowToyKind kind)
    {
        double w = RenderCanvas.ActualWidth, h = RenderCanvas.ActualHeight;
        if (w <= 0 || h <= 0) return;

        bool fromLeft = Random.Shared.NextDouble() < 0.5;
        var toy = new ThrowToy(kind, fromLeft ? 40 : w - 40, h * 0.4)
        {
            VelocityX = (fromLeft ? 1 : -1) * (7 + Random.Shared.NextDouble() * 6),
            VelocityY = -(6 + Random.Shared.NextDouble() * 4)
        };
        if (throwToys.Count >= MaxThrowToys) RemoveThrowToy(throwToys[0]);
        throwToys.Add(toy);
        PlayUiClick();
    }

    private void RemoveThrowToy(ThrowToy toy)
    {
        throwToys.Remove(toy);
        if (heldToy == toy) heldToy = null;
        foreach (var v in toyChasers.Where(p => p.Value.Toy == toy).Select(p => p.Key).ToList())
            ReleaseToyChaser(v, true);
    }

    private void ReleaseToyChaser(Vehicle v, bool clearPath)
    {
        toyChasers.Remove(v);
        if (!clearPath) return;
        v.CustomPath.Clear();
        if (Vehicle.DesktopModeActive)
        {
            // Masaüstü modunda araç olduğu yerde kısa mola verip gezinmeye döner, düşmez.
            v.FreeRoamPath = true;
            v.DesktopRoamRoute = true;
            v.DesktopParkFrames = 60;
        }
        else
        {
            v.FreeRoamPath = false;
        }
    }

    private bool CanChaseToy(Vehicle v) =>
        !v.IsDestroyed && !v.IsDragged && !v.IsDriven && !v.IsFlying && !v.IsPolice
        && v.ChaseTarget == null && v.EdgeSide == 0 && v.TargetX <= 0 && v != openFileVehicle;

    /// <summary>Her karede: oyuncak fiziği, kovalayan araçların hedefi ve çarpmalar.</summary>
    private void UpdateThrowToys()
    {
        foreach (var pair in toyChasers.ToList())
        {
            var v = pair.Key;
            bool alive = gameCore.AutoMotions.Contains(v);
            // Başka bir akış (dosya açma, pencere kapatma vb.) aracın rotasını değiştirdiyse ona bırakılır.
            bool pathTaken = v.CustomPath.Count > 0 && v.CustomPath[0] != pair.Value.Waypoint;
            if (!alive || pathTaken || !CanChaseToy(v) || !throwToys.Contains(pair.Value.Toy))
                ReleaseToyChaser(v, alive && !pathTaken);
        }
        if (throwToys.Count == 0) return;

        double dt = gameCore.DeltaFrames;
        double w = RenderCanvas.ActualWidth, floorY = RenderCanvas.ActualHeight;
        foreach (var toy in throwToys.ToList())
        {
            toy.Step(dt, w, floorY);
            if (toy.Expired) RemoveThrowToy(toy);
        }
        if (throwToys.Count == 0) return;

        foreach (var v in gameCore.AutoMotions)
        {
            foreach (var toy in throwToys)
            {
                if (toy.TryKick(v.X, v.Y, v.Width / 2, v.Height / 2, v.VelocityX, v.Mass))
                    v.VelocityX *= 1 - toy.Mass / (toy.Mass + Math.Max(0.1, v.Mass)) * 0.5;
            }

            if (toyChasers.ContainsKey(v) || !CanChaseToy(v)) continue;
            // Yalnızca serbest gezen araçlar katılır; görevdeki rotası olanlar işini bitirsin.
            if (v.CustomPath.Count > 0 && !v.DesktopRoamRoute) continue;
            var nearest = throwToys
                .Where(t => toyChasers.Count(p => p.Value.Toy == t) < MaxChasersPerToy)
                .OrderBy(t => Math.Abs(t.X - v.X) + Math.Abs(t.Y - v.Y))
                .FirstOrDefault();
            if (nearest != null) toyChasers[v] = (nearest, new Point(double.NaN, double.NaN));
        }

        foreach (var v in toyChasers.Keys.ToList())
        {
            var toy = toyChasers[v].Toy;
            v.CustomPath.Clear();
            v.DesktopRoamRoute = false;
            Point waypoint;
            if (Vehicle.DesktopModeActive)
            {
                // Masaüstü modunda araçlar yerçekimsiz dolaşır; oyuncağa doğrudan gider.
                waypoint = new Point(toy.X, toy.Y - v.Height / 2);
                v.FreeRoamPath = true;
            }
            else
            {
                // Normalde araç yerde kalır: yalnız yatayda kovalar, yerçekimi işlemeye devam eder.
                v.FreeRoamPath = false;
                if (Math.Abs(v.VelocityY) > 1.0)
                {
                    toyChasers[v] = (toy, new Point(double.NaN, double.NaN));
                    continue; // havadayken direksiyon yok
                }
                waypoint = new Point(toy.X, v.Y);
            }
            v.CustomPath.Add(waypoint);
            toyChasers[v] = (toy, waypoint);
        }
    }

    private ThrowToy ThrowToyAt(Point pos) =>
        throwToys.LastOrDefault(t => Math.Abs(pos.X - t.X) <= t.Radius + 6 && Math.Abs(pos.Y - t.Y) <= t.Radius + 6);

    private bool IsPointOverThrowToy(Point pt) => ThrowToyAt(pt) != null;

    private bool TryGrabThrowToy(Point pos)
    {
        var toy = ThrowToyAt(pos);
        if (toy == null) return false;
        heldToy = toy;
        toy.IsHeld = true;
        toy.VelocityX = toy.VelocityY = 0;
        heldToyLastPos = pos;
        heldToyLastTime = DateTime.Now;
        heldToyVelocity = new Vector();
        RenderCanvas.CaptureMouse();
        RenderCanvas.Cursor = Cursors.Hand;
        return true;
    }

    private bool DragThrowToy(Point pos, MouseEventArgs e)
    {
        if (heldToy == null || e.LeftButton != MouseButtonState.Pressed) return false;
        double frames = Math.Max(0.25, (DateTime.Now - heldToyLastTime).TotalMilliseconds / (1000.0 / 60));
        var v = (pos - heldToyLastPos) / frames;
        heldToyVelocity = heldToyVelocity * 0.4 + v * 0.6;
        heldToyLastPos = pos;
        heldToyLastTime = DateTime.Now;
        heldToy.X = pos.X;
        heldToy.Y = pos.Y;
        return true;
    }

    private bool ReleaseThrowToy()
    {
        if (heldToy == null) return false;
        // Fare bırakılmadan önce durduysa oyuncak hızla fırlamaz, olduğu yerden düşer.
        bool stale = (DateTime.Now - heldToyLastTime).TotalMilliseconds > 120;
        heldToy.Release(stale ? 0 : heldToyVelocity.X, stale ? 0 : heldToyVelocity.Y);
        heldToy = null;
        RenderCanvas.Cursor = Cursors.Arrow;
        return true;
    }

    private static readonly Brush ToyBallBrush = FrozenToyBrush(new RadialGradientBrush(Colors.White, Color.FromRgb(0xC8, 0xC8, 0xC8)) { GradientOrigin = new Point(0.35, 0.3) });
    private static readonly Brush ToyDarkBrush = FrozenToyBrush(new SolidColorBrush(Color.FromRgb(0x22, 0x22, 0x22)));
    private static readonly Brush ToyConeBrush = FrozenToyBrush(new SolidColorBrush(Color.FromRgb(0xFF, 0x6D, 0x00)));
    private static readonly Brush ToyStripeBrush = FrozenToyBrush(new SolidColorBrush(Colors.White));

    private static Brush FrozenToyBrush(Brush b)
    {
        b.Freeze();
        return b;
    }

    private void DrawThrowToys()
    {
        foreach (var toy in throwToys)
        {
            var box = scene.Rent<Canvas>(ScenePool.ThrowToy);
            if (box.Tag is not ThrowToyKind kind || kind != toy.Kind) BuildToyVisual(box, toy.Kind);
            box.Width = box.Height = toy.Radius * 2;
            box.Opacity = toy.Opacity;
            box.RenderTransformOrigin = new Point(0.5, 0.5);
            if (box.RenderTransform is not RotateTransform rotate)
            {
                rotate = new RotateTransform();
                box.RenderTransform = rotate;
            }
            rotate.Angle = toy.Angle;
            Canvas.SetLeft(box, toy.X - toy.Radius);
            Canvas.SetTop(box, toy.Y - toy.Radius);
        }
    }

    private static void BuildToyVisual(Canvas box, ThrowToyKind kind)
    {
        box.Children.Clear();
        box.Tag = kind;
        box.IsHitTestVisible = false;
        if (kind == ThrowToyKind.Ball)
        {
            box.Children.Add(new Ellipse { Width = 22, Height = 22, Fill = ToyBallBrush, Stroke = ToyDarkBrush, StrokeThickness = 1.2 });
            var pentagon = new Polygon { Fill = ToyDarkBrush };
            for (int i = 0; i < 5; i++)
            {
                double a = -Math.PI / 2 + i * 2 * Math.PI / 5;
                pentagon.Points.Add(new Point(11 + Math.Cos(a) * 4.5, 11 + Math.Sin(a) * 4.5));
                box.Children.Add(new Line
                {
                    X1 = 11 + Math.Cos(a) * 4.5, Y1 = 11 + Math.Sin(a) * 4.5,
                    X2 = 11 + Math.Cos(a) * 10.5, Y2 = 11 + Math.Sin(a) * 10.5,
                    Stroke = ToyDarkBrush, StrokeThickness = 1
                });
            }
            box.Children.Add(pentagon);
        }
        else
        {
            box.Children.Add(new Polygon
            {
                Points = new PointCollection { new(13, 1), new(21, 22), new(5, 22) },
                Fill = ToyConeBrush, Stroke = ToyDarkBrush, StrokeThickness = 1
            });
            box.Children.Add(new Polygon
            {
                Points = new PointCollection { new(10.4, 9), new(15.6, 9), new(17.5, 14), new(8.5, 14) },
                Fill = ToyStripeBrush
            });
            var foot = new Rectangle { Width = 24, Height = 4, Fill = ToyConeBrush, Stroke = ToyDarkBrush, StrokeThickness = 1 };
            Canvas.SetLeft(foot, 1);
            Canvas.SetTop(foot, 21);
            box.Children.Add(foot);
        }
    }
}
