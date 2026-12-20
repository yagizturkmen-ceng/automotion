using System;
using System.Collections.Generic;
using System.Windows;

namespace AutoMotion.Models;

/// <summary>
/// Masaüstü ikonlarının üzerinden geçmeme kuralı (saf mantık, test edilebilir).
/// Araç merkezi ve yarı genişlik/yükseklik ikon dikdörtgeniyle çakışıyorsa "üstünden geçiyor" sayılır.
/// </summary>
/// <summary>
/// Masaüstündeki bir ikon: görünen adı, ekran koordinatlarında (fiziksel piksel) dikdörtgeni ve
/// bulunabildiyse gerçek yolu (dosya, klasör ya da "::{...}" kabuk klasörü; bulunamazsa null).
/// </summary>
public readonly record struct DesktopIcon(string Name, Rect Bounds, string Path = null);

/// <summary>İkon çarpışması: dışarı itme vektörü ve çarpılan yüzeyin normali.</summary>
public readonly record struct IconHit(bool Hit, double PushX, double PushY, double NormalX, double NormalY);

public static class DesktopIconRules
{
    public static bool Overlaps(Rect icon, double x, double y, double halfWidth, double halfHeight)
    {
        return x + halfWidth > icon.Left && x - halfWidth < icon.Right
            && y + halfHeight > icon.Top && y - halfHeight < icon.Bottom;
    }

    public static bool OverlapsAny(IReadOnlyList<Rect> icons, double x, double y, double halfWidth, double halfHeight)
    {
        if (icons == null) return false;
        for (int i = 0; i < icons.Count; i++)
        {
            if (Overlaps(icons[i], x, y, halfWidth, halfHeight)) return true;
        }
        return false;
    }

    /// <summary>Masaüstü modunda çarpışmada ikonun içe doğru küçültüldüğü pay (etiket boşluğu).</summary>
    public const double HitInsetPx = 6;

    /// <summary>Çarpan ikonun üstündeki sallanma efektinin süresi (saniye).</summary>
    public const double WobbleSeconds = 0.7;

    /// <summary>
    /// UI Automation ikon dikdörtgenini (fiziksel piksel, ekran) pencere-yerel DIP koordinatına çevirir.
    /// Ekran ölçeği %100 değilse bölmeden çevrilen dikdörtgen yanlış yerde kalıyordu.
    /// </summary>
    public static Rect ToLocal(Rect screen, double dpiScaleX, double dpiScaleY, double windowLeft, double windowTop)
    {
        double sx = dpiScaleX > 0 ? dpiScaleX : 1;
        double sy = dpiScaleY > 0 ? dpiScaleY : 1;
        return new Rect(screen.Left / sx - windowLeft, screen.Top / sy - windowTop, screen.Width / sx, screen.Height / sy);
    }

    /// <summary>
    /// Araç kutusu ikonla çakışıyorsa en kısa yoldan dışarı itme vektörünü ve çarpma yüzeyinin
    /// normalini döndürür (normal ikondan araca doğru bakar). Çakışma yoksa Hit=false.
    /// </summary>
    public static IconHit Resolve(Rect icon, double x, double y, double halfWidth, double halfHeight)
    {
        if (!Overlaps(icon, x, y, halfWidth, halfHeight)) return default;

        double pushLeft = (x + halfWidth) - icon.Left;     // sola itilirse gereken mesafe
        double pushRight = icon.Right - (x - halfWidth);   // sağa
        double pushUp = (y + halfHeight) - icon.Top;       // yukarı
        double pushDown = icon.Bottom - (y - halfHeight);  // aşağı

        double minX = Math.Min(pushLeft, pushRight);
        double minY = Math.Min(pushUp, pushDown);
        if (minX <= minY)
        {
            return pushLeft < pushRight
                ? new IconHit(true, -pushLeft, 0, -1, 0)
                : new IconHit(true, pushRight, 0, 1, 0);
        }
        return pushUp < pushDown
            ? new IconHit(true, 0, -pushUp, 0, -1)
            : new IconHit(true, 0, pushDown, 0, 1);
    }

    /// <summary>Hızı yüzey normaline göre yansıtır; yalnızca yüzeye doğru giden bileşen sekme kaybına uğrar.</summary>
    public static (double Vx, double Vy) Reflect(double vx, double vy, double normalX, double normalY, double restitution)
    {
        double into = vx * normalX + vy * normalY;
        if (into >= 0) return (vx, vy); // zaten uzaklaşıyor
        double k = (1 + Math.Clamp(restitution, 0, 1)) * into;
        return (vx - k * normalX, vy - k * normalY);
    }

    /// <summary>
    /// İkon sallanma efekti: sönümlü yatay titreşim (px) ve hafif dönüş (derece). Süre bitince sıfır.
    /// Gerçek ikon hiç taşınmaz; bu yalnızca ikonun üstüne çizilen vurgu çerçevesinin hareketidir.
    /// </summary>
    public static (double OffsetX, double AngleDeg) WobbleOffset(double ageSeconds, double strength)
    {
        if (ageSeconds < 0 || ageSeconds >= WobbleSeconds) return (0, 0);
        double decay = 1 - ageSeconds / WobbleSeconds;
        double s = Math.Clamp(strength, 0, 1) * decay * decay;
        double wave = Math.Sin(ageSeconds * 38.0);
        return (wave * 5.0 * s, wave * 6.0 * s);
    }
}
