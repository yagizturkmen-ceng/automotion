using System;

namespace AutoMotion.Models
{
    /// <summary>Hız kadranının ölçeği (saf mantık, test edilebilir).</summary>
    public static class DashGauge
    {
        private static readonly int[] LabelSteps = { 10, 20, 30, 40, 50, 60, 80, 100, 150, 200 };

        /// <summary>
        /// Tepe hızın biraz üstünde biten kadran: en büyük değer etiket adımının katıdır ve kadranda
        /// en fazla 8 etiket aralığı olur (bisiklette 0-40, otomobilde 0-210, uçakta 0-1000 gibi).
        /// </summary>
        public static (double Max, double LabelEvery) SpeedoScale(double topSpeedKmh)
        {
            double target = Math.Max(30, double.IsFinite(topSpeedKmh) ? topSpeedKmh : 0) * 1.1;
            foreach (int step in LabelSteps)
            {
                double max = Math.Ceiling(target / step) * step;
                if (max / step <= 8) return (max, step);
            }
            double big = Math.Ceiling(target / 8 / 100) * 100;
            return (big * 8, big);
        }
    }
}
