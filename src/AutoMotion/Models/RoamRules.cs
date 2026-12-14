using System;
using System.Collections.Generic;
using System.Windows;

namespace AutoMotion.Models;

/// <summary>
/// Masaüstünde serbest gezinme kuralları: bir gezinme periyodunda araç ekranın rastgele
/// noktalarından oluşan kısa bir rota izler. Saf mantık, test edilebilir.
/// </summary>
public static class RoamRules
{
    /// <summary>Her gezinme periyodunda serbest rota başlatma olasılığı.</summary>
    public const double ChancePerWanderPeriod = 0.12;

    /// <summary>Masaüstü modunda araçlar neredeyse her periyotta masaüstünde dolaşır.</summary>
    public const double DesktopModeChancePerWanderPeriod = 0.85;

    /// <summary>Masaüstü modunda rotanın bir ikonun ortasından geçme (ona çarpma) olasılığı.</summary>
    public const double DesktopModeIconVisitChance = 0.45;

    public static double ChanceFor(bool desktopMode) => desktopMode ? DesktopModeChancePerWanderPeriod : ChancePerWanderPeriod;

    /// <summary>Taskbar ve kenar payı: araç ekranın bu kadar içinde kalır.</summary>
    public const double EdgeMarginPx = 10;
    public const double TaskbarReservePx = 60;

    /// <summary>Bir noktayı ikonlara çarpmadan seçmek için en fazla bu kadar deneme yapılır.</summary>
    public const int MaxPlacementTries = 12;

    public static void FillPath(List<Point> path, Random random, double canvasWidth, double canvasHeight,
                                double halfWidth, double halfHeight, IReadOnlyList<Rect> avoid = null)
    {
        path.Clear();
        if (canvasWidth <= 0 || canvasHeight <= 0) return;

        double minX = halfWidth + EdgeMarginPx;
        double maxX = canvasWidth - halfWidth - EdgeMarginPx;
        double minY = halfHeight + EdgeMarginPx;
        double maxY = canvasHeight - halfHeight - TaskbarReservePx;
        if (maxX <= minX || maxY <= minY) return;

        int count = 2 + random.Next(2);
        for (int i = 0; i < count; i++)
        {
            double x = 0, y = 0;
            for (int attempt = 0; attempt < MaxPlacementTries; attempt++)
            {
                x = minX + random.NextDouble() * (maxX - minX);
                y = minY + random.NextDouble() * (maxY - minY);
                if (!DesktopIconRules.OverlapsAny(avoid, x, y, halfWidth, halfHeight)) break;
            }
            path.Add(new Point(x, y));
        }
    }

    /// <summary>
    /// Masaüstü modu rotası: normal rota gibi ikonların dışında biten noktalar seçer, ama bazen
    /// rastgele bir ikonun ortasını ara durak yapar; araç oraya giderken ikona çarpıp seker.
    /// Çarpışma o durağı rotadan siler (bkz. MainWindow.DesktopMode).
    /// </summary>
    public static void FillDesktopPath(List<Point> path, Random random, double canvasWidth, double canvasHeight,
                                       double halfWidth, double halfHeight, IReadOnlyList<Rect> icons)
    {
        FillPath(path, random, canvasWidth, canvasHeight, halfWidth, halfHeight, icons);
        if (path.Count == 0 || icons == null || icons.Count == 0) return;
        if (random.NextDouble() >= DesktopModeIconVisitChance) return;

        var icon = icons[random.Next(icons.Count)];
        if (icon.IsEmpty || icon.Width <= 0 || icon.Height <= 0) return;
        path.Insert(0, new Point(icon.Left + icon.Width / 2, icon.Top + icon.Height / 2));
    }
}
