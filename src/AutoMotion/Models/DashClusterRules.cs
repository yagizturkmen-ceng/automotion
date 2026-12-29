using System;

namespace AutoMotion.Models
{
    /// <summary>Yüzen gösterge panelinin kenardan boyutlandırma kuralları (saf mantık, test edilebilir).</summary>
    public static class DashClusterRules
    {
        public const double MinScale = 0.5;
        public const double MaxScale = 2.0;

        /// <summary>Kenarın dışına taşan tutma payı (panel ölçeğinden bağımsız).</summary>
        private const double OuterBand = 9;
        /// <summary>Kenarın içindeki tutma payı; başlık ve düğmelerin başladığı yerden dardır, sürükleme bozulmaz.</summary>
        private const double InnerBand = 8;
        /// <summary>Köşe tutma karesi: köşeler yuvarlak olduğundan kenar bandından geniştir.</summary>
        private const double CornerBox = 16;

        /// <summary>
        /// Ölçeği en küçük/en büyük sınıra ve ekrana sığacak en büyük değere kırpar. Panel henüz
        /// ölçülmediyse (boyut 0) yalnız sabit sınırlar geçerlidir. Bozuk kayıt 1'e döner.
        /// </summary>
        public static double ClampScale(double scale, double panelWidth, double panelHeight, double areaWidth, double areaHeight)
        {
            if (!double.IsFinite(scale) || scale <= 0) scale = 1;
            double max = MaxScale;
            if (panelWidth > 0 && areaWidth > 0) max = Math.Min(max, areaWidth / panelWidth);
            if (panelHeight > 0 && areaHeight > 0) max = Math.Min(max, areaHeight / panelHeight);
            return Math.Clamp(scale, MinScale, Math.Max(MinScale, max));
        }

        /// <summary>
        /// Panelin sol üstüne göre (x, y) noktası hangi kenarı tutar? Yatay: -1 sol, 1 sağ;
        /// dikey: -1 üst, 1 alt; 0 hiçbiri. Boyutlar ekrandaki (ölçekli) boyutlardır.
        /// </summary>
        public static (int Horizontal, int Vertical) EdgeAt(double x, double y, double width, double height, double scale)
        {
            if (x < -OuterBand || y < -OuterBand || x > width + OuterBand || y > height + OuterBand) return (0, 0);

            double corner = CornerBox * scale;
            int cornerX = Side(x, width, corner), cornerY = Side(y, height, corner);
            if (cornerX != 0 && cornerY != 0) return (cornerX, cornerY);

            double band = InnerBand * scale;
            int sideX = Side(x, width, band);
            return sideX != 0 ? (sideX, 0) : (0, Side(y, height, band));
        }

        private static int Side(double position, double length, double band) =>
            position < band ? -1 : position > length - band ? 1 : 0;
    }
}
