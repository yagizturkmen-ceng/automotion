using System;

namespace AutoMotion.Models
{
    /// <summary>
    /// Trafik kuralları (saf mantık, testli): öndeki araca göre takip mesafesi ve trafik ışığına
    /// göre durma çizgisi. Hızlar 60 FPS karesi başına piksel, mesafeler piksel cinsindendir.
    /// </summary>
    internal static class TrafficRules
    {
        /// <summary>Takip mesafesinin bakıldığı en uzak aralık.</summary>
        public const double LookAheadPx = 220;
        /// <summary>Işığın bu kadar önüne durulur (araç ışığın altına girmez).</summary>
        public const double StopLineOffsetPx = 28;
        /// <summary>Durma çizgisini bu kadar geçmiş araç sarıda/kırmızıda geçip gider.</summary>
        public const double StopLineGracePx = 10;
        /// <summary>Duran öndeki aracın arkasında bu kadar beklendikten sonra sollanır (~2 sn).</summary>
        public const double OvertakeAfterFrames = 120;

        /// <summary>Güvenli aralık: duruşta küçük bir boşluk, hızlandıkça yaklaşık 0.6 sn'lik takip.</summary>
        public static double DesiredGap(double leaderSpeed) => 16 + Math.Max(0, leaderSpeed) * 36;

        /// <summary>
        /// Öndeki araca göre izin verilen hız (işaretsiz). Aralık güvenli mesafeden uzunsa kendi hızı,
        /// kısaldıkça öndekinin hızına iner, çok yakınsa durur. Ani fren yerine kademeli yaklaşır.
        /// </summary>
        public static double FollowSpeed(double ownSpeed, double gap, double leaderSpeed)
        {
            ownSpeed = Math.Abs(ownSpeed);
            if (gap <= 6) return 0;
            double desired = DesiredGap(leaderSpeed);
            double allowed = Math.Max(0, leaderSpeed) + (gap - desired) * 0.025;
            return Math.Clamp(allowed, 0, ownSpeed);
        }

        /// <summary>
        /// Trafik ışığına göre izin verilen hız (işaretsiz). <paramref name="ahead"/> ışığa kalan
        /// mesafedir (önde pozitif). Yeşilde ve geçilmiş ışıkta engel yok; sarıda durma mesafesi
        /// yetmiyorsa geçer; kırmızıda durma çizgisine yaklaştıkça yavaşlayıp orada durur.
        /// </summary>
        public static double LightSpeed(double ownSpeed, double ahead, string state, double currentSpeed)
        {
            ownSpeed = Math.Abs(ownSpeed);
            if (state != "red" && state != "yellow") return ownSpeed;
            double toLine = ahead - StopLineOffsetPx;
            if (toLine < -StopLineGracePx || toLine > LookAheadPx) return ownSpeed;
            if (state == "yellow" && toLine < Math.Abs(currentSpeed) * 14) return ownSpeed;
            if (toLine <= 2) return 0;
            return Math.Min(ownSpeed, 0.12 + toLine * 0.022);
        }
    }
}
