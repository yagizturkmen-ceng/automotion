namespace AutoMotion.Models;

/// <summary>
/// Yakıt dengesi: yeni doğan araç dolu depoyla başlar, tüketim önceki değerin altıda biri kadardır
/// (eskiden 0.1 idi; tam gazda bir otomobilin deposu ~15 saniyede bitiyordu) ve yakıt ücretsizdir.
/// </summary>
public static class FuelRules
{
    /// <summary>Doğuşta deponun dolu kısmı (1 = tam).</summary>
    public const double SpawnFraction = 1.0;

    /// <summary>Kare başına, hız birimi başına temel tüketim (bkz. Vehicle.Update).</summary>
    public const double BaseConsumption = 0.015;

    /// <summary>Yakıt alımının fiyatı: ücretsiz.</summary>
    public const int Price = 0;
}
