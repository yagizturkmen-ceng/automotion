using System;

namespace AutoMotion.Models
{
    /// <summary>
    /// Motor hararet modeli (°C). Motor normalde 90 °C'de çalışır. Yüksek devirde gaz, duvar tırmanma
    /// gibi zorlanmalar suyu ısıtır; hızla gelen hava radyatörü soğutur. 115 °C üstünde motor gücü
    /// düşmeye başlar, 130 °C'de yarıya iner.
    /// </summary>
    public static class EngineHeat
    {
        public const double Normal = 90, Warning = 110, PowerLoss = 115, Max = 130, Cold = 60;

        /// <summary>Hararetin bir kare sonraki değeri.</summary>
        public static double Step(double temp, double rpmFraction, double load, bool climbing, double speedKmh, double dt)
        {
            load = Math.Clamp(load, 0, 1);
            double strain = Math.Clamp((rpmFraction - 0.7) / 0.3, 0, 1) * load;
            double target = Normal + 45 * strain + (climbing ? 25 * load : 0);
            double airflow = Math.Clamp(speedKmh / 80.0, 0, 1);
            double k = target > temp ? 0.0006 : 0.0008 + 0.0015 * airflow;
            temp += (target - temp) * (1 - Math.Pow(1 - k, Math.Max(0, dt)));
            return Math.Clamp(temp, 0, Max);
        }

        /// <summary>Hararete göre motor gücü çarpanı: 115 °C'ye kadar tam, 130 °C'de yarım.</summary>
        public static double PowerFactor(double temp) =>
            1.0 - 0.5 * Math.Clamp((temp - PowerLoss) / (Max - PowerLoss), 0, 1);
    }
}
