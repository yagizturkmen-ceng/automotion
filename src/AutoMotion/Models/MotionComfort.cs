namespace AutoMotion.Models;

/// <summary>
/// "Hareketi azalt" erişilebilirlik ayarı: açıkken sekme, sarsıntı, titreme ve far
/// parlamaları kısılır. Fizik ve sürüş aynı kalır, yalnızca görsel hareket azalır.
/// </summary>
public static class MotionComfort
{
    /// <summary>Hareket azaltıldığında efektlerin kalan payı.</summary>
    public const double ReducedFactor = 0.2;

    /// <summary>Kullanıcı ayarı (Ayarlar > Görünüm).</summary>
    public static bool Reduced { get; set; }

    /// <summary>Ayar açıksa değeri kısar.</summary>
    public static double Damp(double value) => Damp(value, Reduced);

    /// <summary>Saf hali: verilen duruma göre değeri kısar.</summary>
    public static double Damp(double value, bool reduced) => reduced ? value * ReducedFactor : value;
}
