using System;

namespace AutoMotion.Models
{
    /// <summary>Bir motor türünün sıcaklık değerleri (°C) ve ısınma/soğuma hızı çarpanları.</summary>
    public sealed record HeatProfile(double Normal, double Warning, double PowerLoss, double Max, double HeatRate, double CoolRate);

    /// <summary>
    /// Motor hararet modeli (°C). Yüksek devirde gaz ve duvar tırmanma gibi zorlanmalar suyu ısıtır;
    /// hızla gelen hava radyatörü soğutur. PowerLoss üstünde güç düşer, Max'ta yarıya iner.
    /// Ağır dizellerin (kamyon, otobüs, traktör) soğutma suyu çok olduğundan geç ısınır; 85 °C'de çalışır
    /// ve 105 °C civarında hararet yapar. Otomobil 90 °C'de çalışır, 115 °C'de hararet yapar.
    /// </summary>
    public static class EngineHeat
    {
        public const double Cold = 60;

        public static readonly HeatProfile Car = new(90, 110, 115, 130, 1.0, 1.0);
        public static readonly HeatProfile HeavyDiesel = new(85, 102, 105, 115, 0.35, 0.6);
        public static readonly HeatProfile Tractor = new(85, 100, 104, 112, 0.4, 0.5);
        public static readonly HeatProfile Motorcycle = new(95, 112, 118, 130, 1.4, 1.6);

        public static HeatProfile For(string type) => type switch
        {
            "truck" or "bus" => HeavyDiesel,
            "tractor" => Tractor,
            "motorcycle" => Motorcycle,
            _ => Car
        };

        /// <summary>Hararetin bir kare sonraki değeri.</summary>
        public static double Step(HeatProfile p, double temp, double rpmFraction, double load, bool climbing, double speedKmh, double dt)
        {
            load = Math.Clamp(load, 0, 1);
            double strain = Math.Clamp((rpmFraction - 0.7) / 0.3, 0, 1) * load;
            double target = p.Normal + (p.Max - p.Normal + 5) * strain + (climbing ? (p.Max - p.Normal) * 0.6 * load : 0);
            double airflow = Math.Clamp(speedKmh / 80.0, 0, 1);
            double k = target > temp ? 0.0006 * p.HeatRate : (0.0008 + 0.0015 * airflow) * p.CoolRate;
            temp += (target - temp) * (1 - Math.Pow(1 - k, Math.Max(0, dt)));
            return Math.Clamp(temp, 0, p.Max);
        }

        /// <summary>Hararete göre motor gücü çarpanı: PowerLoss'a kadar tam, Max'ta yarım.</summary>
        public static double PowerFactor(HeatProfile p, double temp) =>
            1.0 - 0.5 * Math.Clamp((temp - p.PowerLoss) / Math.Max(1, p.Max - p.PowerLoss), 0, 1);
    }
}
