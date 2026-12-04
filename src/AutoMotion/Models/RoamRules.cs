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

    /// <summary>Taskbar ve kenar payı: araç ekranın bu kadar içinde kalır.</summary>
    public const double EdgeMarginPx = 10;
    public const double TaskbarReservePx = 60;

    public static void FillPath(List<Point> path, Random random, double canvasWidth, double canvasHeight,
                                double halfWidth, double halfHeight)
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
            double x = minX + random.NextDouble() * (maxX - minX);
            double y = minY + random.NextDouble() * (maxY - minY);
            path.Add(new Point(x, y));
        }
    }
}
