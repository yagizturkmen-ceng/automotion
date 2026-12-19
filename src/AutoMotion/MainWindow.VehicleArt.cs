using System;
using System.Collections.Generic;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace AutoMotion
{
    // Araç görselinin boyanmış ve/veya piksel sanat sürümleri.
    public partial class MainWindow
    {
        private bool pixelArtVehicles;
        private readonly Dictionary<string, BitmapSource> vehicleArtCache = new();
        private long vehicleArtCacheBytes;

        /// <summary>Boyalı kopyaların toplam bellek sınırı: 4K görsellerin her kopyası yaklaşık 25 MB.</summary>
        private const long VehicleArtCacheMaxBytes = 400L * 1024 * 1024;

        /// <summary>Piksel görünümde bir "piksel" kaç DIP'e karşılık gelir.</summary>
        private const double PixelArtBlock = 2.0;

        private string VehicleArtKey(string imagePath, int hue, double displayWidth) =>
            pixelArtVehicles
                ? $"{imagePath}|{hue}|px{PixelArtWidth(displayWidth)}"
                : $"{imagePath}|{hue}";

        private static int PixelArtWidth(double displayWidth) => Math.Max(12, (int)Math.Round(displayWidth / PixelArtBlock));

        /// <summary>
        /// Görselin bu araç için kullanılacak sürümünü döndürür: boyalıysa gövde rengi verilen tona
        /// çevrilmiş, piksel görünüm açıksa küçük bir çözünürlüğe indirilmiş (çizimde en yakın komşu
        /// ölçeklemeyle büyütülür). Sonuçlar önbelleğe alınır; her kare yeniden hesaplanmaz.
        /// </summary>
        private BitmapSource GetVehicleArt(string imagePath, int hue, double displayWidth)
        {
            var source = GetVehicleBitmap(imagePath);
            if (source == null) return null;
            if (hue < 0 && !pixelArtVehicles) return source;

            string key = VehicleArtKey(imagePath, hue, displayWidth);
            if (vehicleArtCache.TryGetValue(key, out var cached)) return cached;

            BitmapSource result = source;
            try
            {
                if (hue >= 0) result = Recolor(result, hue);
                if (pixelArtVehicles)
                {
                    double scale = PixelArtWidth(displayWidth) / (double)result.PixelWidth;
                    if (scale < 1)
                    {
                        result = new TransformedBitmap(result, new ScaleTransform(scale, scale));
                        result.Freeze();
                    }
                }
            }
            catch
            {
                result = source; // dönüşüm başarısızsa orijinal görsel kullanılır
            }

            long bytes = (long)result.PixelWidth * result.PixelHeight * 4;
            if (vehicleArtCache.Count > 256 || vehicleArtCacheBytes + bytes > VehicleArtCacheMaxBytes)
            {
                vehicleArtCache.Clear();
                vehicleArtCacheBytes = 0;
            }
            vehicleArtCache[key] = result;
            if (!ReferenceEquals(result, source)) vehicleArtCacheBytes += bytes;
            return result;
        }

        /// <summary>
        /// Gövde boyasını verilen tona çevirir. Yalnızca belirgin renkli pikseller (kaporta boyası)
        /// değişir; lastik, cam, krom, kontur gibi gri/siyah/beyaz pikseller olduğu gibi kalır.
        /// </summary>
        internal static BitmapSource Recolor(BitmapSource source, int hue)
        {
            var bgra = new FormatConvertedBitmap(source, PixelFormats.Bgra32, null, 0);
            int w = bgra.PixelWidth, h = bgra.PixelHeight, stride = w * 4;
            var pixels = new byte[stride * h];
            bgra.CopyPixels(pixels, stride, 0);

            for (int i = 0; i < pixels.Length; i += 4)
            {
                if (pixels[i + 3] < 8) continue;
                double b = pixels[i] / 255.0, g = pixels[i + 1] / 255.0, r = pixels[i + 2] / 255.0;
                double max = Math.Max(r, Math.Max(g, b)), min = Math.Min(r, Math.Min(g, b));
                double sat = max <= 0 ? 0 : (max - min) / max;
                if (sat < 0.35 || max < 0.22) continue;

                HsvToRgb(hue, sat, max, out r, out g, out b);
                pixels[i] = (byte)Math.Round(b * 255);
                pixels[i + 1] = (byte)Math.Round(g * 255);
                pixels[i + 2] = (byte)Math.Round(r * 255);
            }

            var result = BitmapSource.Create(w, h, source.DpiX, source.DpiY, PixelFormats.Bgra32, null, pixels, stride);
            result.Freeze();
            return result;
        }

        private static void HsvToRgb(double hue, double sat, double val, out double r, out double g, out double b)
        {
            double c = val * sat;
            double hp = (hue % 360) / 60.0;
            double x = c * (1 - Math.Abs(hp % 2 - 1));
            (r, g, b) = hp switch
            {
                < 1 => (c, x, 0.0),
                < 2 => (x, c, 0.0),
                < 3 => (0.0, c, x),
                < 4 => (0.0, x, c),
                < 5 => (x, 0.0, c),
                _ => (c, 0.0, x)
            };
            double m = val - c;
            r += m; g += m; b += m;
        }
    }
}
