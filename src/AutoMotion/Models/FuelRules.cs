namespace AutoMotion.Models;

/// <summary>
/// Yakıt dengesi: yeni doğan araç dolu depoyla başlar ve yakıt ücretsizdir. Tüketim deponun
/// kendisine ve aracın kendi azami hızına göre ölçeklenir: her araç türü azami hızda sürekli
/// giderken deposunu yaklaşık <see cref="FullTankMinutesAtTopSpeed"/> dakikada bitirir, yarı
/// hızda bunun iki katı sürer. Eskiden sabit kare başı tüketim kullanılıyordu ve otomobilin
/// deposu azami hızda ~2 dakikada, motosikletinki ~1,5 dakikada bitiyordu.
/// </summary>
public static class FuelRules
{
    /// <summary>Doğuşta deponun dolu kısmı (1 = tam).</summary>
    public const double SpawnFraction = 1.0;

    /// <summary>Tüketim çarpanının başlangıç değeri (verimlilik yükseltmesi bunu düşürür).</summary>
    public const double BaseConsumption = 1.0;

    /// <summary>Azami hızda kesintisiz sürüşte dolu deponun bitme süresi (dakika).</summary>
    public const double FullTankMinutesAtTopSpeed = 40.0;

    /// <summary>Yakıt alımının fiyatı: ücretsiz.</summary>
    public const int Price = 0;

    /// <summary>Saniyedeki fizik karesi (Vehicle.Update dt birimi).</summary>
    private const double FramesPerSecond = 60.0;

    /// <summary>
    /// Bir kare (dt = 1) için harcanacak yakıt. Hız oranı fırlatma gibi anlık aşımlarda en fazla
    /// 1,5'e kırpılır; çarpan oyunun yakıt kaydırıcısı ile aracın verimlilik değerinin çarpımıdır.
    /// </summary>
    public static double PerFrame(double maxFuel, double speed, double maxSpeed, double multiplier)
    {
        if (maxFuel <= 0 || speed <= 0 || maxSpeed <= 0 || multiplier <= 0) return 0;
        double ratio = Math.Min(1.5, speed / maxSpeed);
        return maxFuel / (FullTankMinutesAtTopSpeed * 60.0 * FramesPerSecond) * ratio * multiplier;
    }
}
