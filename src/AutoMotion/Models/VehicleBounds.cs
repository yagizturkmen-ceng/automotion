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
    }
}
