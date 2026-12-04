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
}
