using System;

namespace AutoMotion.Models
{
    /// <summary>
    /// Aracın ekranda ÇİZİLEN gövdesinin fizik merkezine göre kapladığı alan. Marka görseli fizik
    /// kutusunun <see cref="ArtScale"/> katı uzunlukta, alt kenarı kutunun altına hizalı çiziliyor
    /// (bkz. MainWindow.DrawVehicleImage). Ekran sınırları eskiden yalnızca kutuya (Width/2) bakıyordu;
    /// görselin kalan kısmı ekran kenarının dışına taşıyor, araç ekranın içine giriyormuş gibi
    /// görünüyordu. Kenar ve tavan hesapları artık bu değerleri kullanır.
    /// </summary>
    public partial class Vehicle
    {
        /// <summary>Görselin fizik genişliğine göre çizim katsayısı.</summary>
        public const double ArtScale = 1.8;

        /// <summary>Çizilen görselin en/boy oranı; görsel yoksa 0 (çizim katmanı her karede yazar).</summary>
        public double ArtAspectRatio { get; set; }

        private bool HasArt => ArtAspectRatio > 0;

        /// <summary>Gövde boyunca yarı uzunluk (görselli araçta çizilen boy).</summary>
        public double HalfLength => HasArt ? Width * ArtScale / 2.0 : Width / 2.0;

        /// <summary>Çizilen gövde yüksekliği.</summary>
        private double ArtHeight => HasArt ? Width * ArtScale / ArtAspectRatio : Height;

        /// <summary>Görsel merkezinin fizik merkezinden dikey sapması (görsel alta hizalı, yukarı uzar).</summary>
        private double ArtCenterOffset => Height / 2.0 - ArtHeight / 2.0;

        private static double Blend(double ground, double wall, double t) => ground + (wall - ground) * t;

        /// <summary>Görsel kendi merkezi etrafında döndüğünden gövde dik dururken (duvarda) yatay
        /// yarı genişlik çizim yüksekliğinin yarısı, dikeyde ise yarı uzunluktur.</summary>
        private double SideExtent(double wallBlend) => Blend(HalfLength, ArtHeight / 2.0, wallBlend);
        private double UpExtent(double wallBlend) => Blend(ArtHeight / 2.0, HalfLength, wallBlend) - ArtCenterOffset;
        private double DownExtent(double wallBlend) => Blend(ArtHeight / 2.0, HalfLength, wallBlend) + ArtCenterOffset;

        /// <summary>Fizik merkezinden görselin üst kenarına uzaklık (mevcut yönelimde).</summary>
        public double ExtentUp => UpExtent(OnVerticalWall ? 1 : 0);

        /// <summary>Fizik merkezinden görselin alt kenarına uzaklık (mevcut yönelimde).</summary>
        public double ExtentDown => DownExtent(OnVerticalWall ? 1 : 0);

        /// <summary>Fizik merkezinden görselin sol/sağ kenarına uzaklık (mevcut yönelimde).</summary>
        public double ExtentSide => SideExtent(OnVerticalWall ? 1 : 0);

        /// <summary>Tutma/sağ tık alanına görselin çevresinde eklenen pay (piksel).</summary>
        public const double HitMargin = 8;

        // Çizim katmanının her karede yazdığı, ekranda GÖRÜNEN gövde ve dorse kutuları (merkez,
        // yarı boyutlar, dönüş açısı). Tutma ve sağ tık alanı eskiden yalnızca fizik kutusuna
        // bakıyordu; görsel kutunun 1,8 katı uzunlukta ve yukarı doğru uzun çizildiği için tır gibi
        // araçların gövdesinin çoğu fareye "boş masaüstü" gibi davranıyordu.
        private bool hasDrawnBody;
        private double bodyCx, bodyCy, bodyHw, bodyHh, bodyAngle;
        private bool hasDrawnTrailer;
        private double trailerCx, trailerCy, trailerHw, trailerHh, trailerAngle;

        /// <summary>Çizilen gövde kutusunu kaydeder (görselin merkezi etrafında döner).</summary>
        public void SetDrawnBody(double cx, double cy, double halfWidth, double halfHeight, double angleDegrees)
        {
            hasDrawnBody = true;
            (bodyCx, bodyCy, bodyHw, bodyHh, bodyAngle) = (cx, cy, halfWidth, halfHeight, angleDegrees);
        }

        public void ClearDrawnBody() => hasDrawnBody = false;

        /// <summary>Çizilen dorse kutusunu kaydeder.</summary>
        public void SetDrawnTrailer(double cx, double cy, double halfWidth, double halfHeight, double angleDegrees)
        {
            hasDrawnTrailer = true;
            (trailerCx, trailerCy, trailerHw, trailerHh, trailerAngle) = (cx, cy, halfWidth, halfHeight, angleDegrees);
        }

        public void ClearDrawnTrailer() => hasDrawnTrailer = false;

        /// <summary>Nokta, aracın ekranda görünen gövdesinin (ve takılı dorsesinin) üstünde mi?
        /// Görsel henüz çizilmediyse fizik kutusu ve görsel boyu üzerinden hesaplanır.</summary>
        public bool ContainsDrawnPoint(double px, double py, double margin = HitMargin)
        {
            if (hasDrawnTrailer && InRotatedBox(px, py, trailerCx, trailerCy, trailerHw, trailerHh, trailerAngle, margin))
                return true;
            if (hasDrawnBody)
                return InRotatedBox(px, py, bodyCx, bodyCy, bodyHw, bodyHh, bodyAngle, margin);
            double dx = px - X, dy = py - Y;
            return dx >= -ExtentSide - margin && dx <= ExtentSide + margin
                && dy >= -ExtentUp - margin && dy <= ExtentDown + margin;
        }

        /// <summary>Merkezi etrafında açıyla dönmüş kutuya, kenarlarına pay eklenerek nokta testi.</summary>
        public static bool InRotatedBox(double px, double py, double cx, double cy, double halfWidth, double halfHeight,
                                        double angleDegrees, double margin)
        {
            double rad = -angleDegrees * Math.PI / 180.0;
            double dx = px - cx, dy = py - cy;
            double lx = dx * Math.Cos(rad) - dy * Math.Sin(rad);
            double ly = dx * Math.Sin(rad) + dy * Math.Cos(rad);
            return Math.Abs(lx) <= halfWidth + margin && Math.Abs(ly) <= halfHeight + margin;
        }
    }
}
