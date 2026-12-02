using System;
using System.Collections.Generic;

namespace AutoMotion.Models
{
    /// <summary>Araçların üstünde durabildiği bir pencere üst kenarı parçası (sahne koordinatlarında).
    /// Aynı pencere başka pencerelerce kısmen örtülürse birden çok parçaya bölünür; parçalar aynı
    /// <see cref="Id"/>'yi taşır. Delta, pencerenin son ölçümden bu yana ne kadar kaydığıdır -
    /// üstündeki araçlar pencereyle birlikte taşınsın diye.</summary>
    public readonly record struct WindowPlatform(long Id, double Left, double Right, double Top, double DeltaX = 0, double DeltaY = 0)
    {
        public WindowPlatform WithoutDelta() => this with { DeltaX = 0, DeltaY = 0 };
    }

    /// <summary>Masaüstündeki bir pencerenin sahne koordinatlarındaki dikdörtgeni (z-sırasıyla verilir).</summary>
    public readonly record struct DesktopWindowRect(long Id, double Left, double Top, double Right, double Bottom, bool CanBePlatform);

    public static class WindowPlatforms
    {
        /// <summary>Windows 11 pencere köşeleri yuvarlak: köşede araç havada kalmasın diye üst kenarın
        /// iki ucundan bu kadar pay bırakılır.</summary>
        public const double CornerInset = 8;

        /// <summary>Daha dar kalan parçalar (ör. iki pencere arasında kalan ince şerit) zemin sayılmaz.</summary>
        public const double MinSegmentWidth = 30;

        /// <summary>
        /// Pencereleri (en üstteki ilk sırada) alıp araçların durabileceği üst kenar parçalarını üretir.
        /// Bir pencerenin üst kenarını, kendisinden üstte duran ve o kenar çizgisini kapsayan her pencere
        /// keser. Tam ekran/büyütülmüş pencereler zemin olmaz (<see cref="DesktopWindowRect.CanBePlatform"/>
        /// false) ama altındakileri örtmeye devam eder.
        /// </summary>
        public static List<WindowPlatform> Compute(IReadOnlyList<DesktopWindowRect> zOrdered)
        {
            var result = new List<WindowPlatform>();
            for (int i = 0; i < zOrdered.Count; i++)
            {
                var w = zOrdered[i];
                if (!w.CanBePlatform) continue;

                var segments = new List<(double L, double R)> { (w.Left + CornerInset, w.Right - CornerInset) };
                for (int j = 0; j < i && segments.Count > 0; j++)
                {
                    var above = zOrdered[j];
                    if (above.Top <= w.Top && above.Bottom >= w.Top)
                        segments = Subtract(segments, above.Left, above.Right);
                }

                foreach (var (l, r) in segments)
                    if (r - l >= MinSegmentWidth)
                        result.Add(new WindowPlatform(w.Id, l, r, w.Top));
            }
            return result;
        }

        private static List<(double L, double R)> Subtract(List<(double L, double R)> segments, double cutL, double cutR)
        {
            var output = new List<(double L, double R)>();
            foreach (var (l, r) in segments)
            {
                if (cutR <= l || cutL >= r) { output.Add((l, r)); continue; }
                if (cutL > l) output.Add((l, cutL));
                if (cutR < r) output.Add((cutR, r));
            }
            return output;
        }

        /// <summary>Verilen noktanın altındaki en yakın zemin parçası (araç tabanı yüzeyin en fazla
        /// <paramref name="tolerance"/> kadar altındaysa hâlâ üstünde sayılır).</summary>
        public static bool TryFindUnder(IReadOnlyList<WindowPlatform> platforms, double x, double bottomY, double tolerance, out WindowPlatform found)
        {
            found = default;
            bool any = false;
            if (platforms == null) return false;
            foreach (var p in platforms)
            {
                if (x < p.Left || x > p.Right || bottomY > p.Top + tolerance || p.Top <= 0) continue;
                if (!any || p.Top < found.Top) { found = p; any = true; }
            }
            return any;
        }
    }
}
