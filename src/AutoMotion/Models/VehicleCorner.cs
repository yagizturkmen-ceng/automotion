using System;

namespace AutoMotion.Models
{
    /// <summary>
    /// Ekran kenarları arası geçiş. Köşede görünmez bir çeyrek yay rampa vardır; aracın ön ve arka ucu
    /// bu yolun üstünde kalır, gövdenin yeri ve açısı iki uçtan hesaplanır. Rampaya düz giden ön taraf
    /// önce kalkar, arka taraf peşinden gelir; hız kesilmeden yeni kenara aktarılır.
    /// Eskiden kenar bir karede değişiyordu: gövde ölçüleri de o karede dik duruma geçtiği için ekran
    /// sınırı kırpması aracı yarım boy kadar ışınlıyor, hızı sıfırlayıp ters çeviriyordu. Araç köşede
    /// bir şeye çarpmış gibi görünüyordu.
    /// </summary>
    public partial class Vehicle
    {
        /// <summary>Rampa yarıçapının aracın yarı boyuna oranı.</summary>
        private const double CornerRadiusPerHalfLength = 2.2;
        private const double CornerMinRadius = 80;

        /// <summary>Sürülmeyen araç rampada eğik durup kalmaz, en az bu hızla geçişi tamamlar.</summary>
        private const double CornerMinSpeed = 0.8;

        /// <summary>Sürülen araç yan kenara tırmanırken hızının rampa sonunda kalan payı.</summary>
        private const double CornerClimbCarry = 0.75;

        /// <summary>Gaz bırakılınca alt köşe rampasından aşağı yuvarlanma ivmesi.</summary>
        private const double CornerRollAccel = 0.05;

        /// <summary>Kenarların çevre sırası: zemin, sağ duvar, tavan, sol duvar.</summary>
        private static readonly int[] EdgeRing = { 0, 1, 2, -1 };

        private int corner = -1;        // EdgeRing sırasına göre köşe; -1 = köşede değil
        private double cornerQ;         // gövde ortasının rampa yolundaki yeri (0 = yayın başı)
        private double cornerRadius;
        private double cornerFloorY;    // alt köşelerde rampanın dayandığı zemin (ya da pencere üstü)
        private int cornerDir;          // girişteki yön: +1 çevre yönünde, -1 tersine

        /// <summary>Araç şu an iki kenar arasındaki rampada mı.</summary>
        public bool IsInCorner => corner >= 0;

        /// <summary>Kenardaki hız ekseninin çevre yönüne göre işareti. Çevre yönü: zeminde sağa, sağ
        /// duvarda yukarı, tavanda sola, sol duvarda aşağı.</summary>
        internal static int SurfaceSign(int edge) => edge == 1 || edge == 2 ? -1 : 1;

        /// <summary>Çevre yönündeki hız (bkz. <see cref="SurfaceSign"/>).</summary>
        private double SurfaceSpeed
        {
            get => SurfaceSign(EdgeSide) * (OnVerticalWall ? VelocityY : VelocityX);
            set
            {
                double along = SurfaceSign(EdgeSide) * value;
                VelocityX = OnVerticalWall ? 0 : along;
                VelocityY = OnVerticalWall ? along : 0;
            }
        }

        private static (double X, double Y) EdgeDirection(int ring) => (ring & 3) switch
        {
            0 => (1, 0),
            1 => (0, -1),
            2 => (-1, 0),
            _ => (0, 1),
        };

        private static (double X, double Y) CornerPoint(int c, double canvasWidth, double floorY) => c switch
        {
            0 => (canvasWidth, floorY),
            1 => (canvasWidth, 0),
            2 => (0, 0),
            _ => (0, floorY),
        };

        private static double EdgeAngle(int edge) => edge switch { -1 => 90, 1 => -90, 2 => 180, _ => 0 };

        /// <summary>Araç bir köşeye yaklaştıysa rampaya sokar. Rampa, aracın köşeye kalan yolu kadar
        /// geniş seçilir; bu yüzden köşenin dibinde bırakılan araç da yerinden sıçramadan döner.</summary>
        private bool TryEnterCorner(double canvasWidth, double floorY)
        {
            double speed = SurfaceSpeed;
            if (Math.Abs(speed) < (EdgeSide == 0 ? EdgeEntrySpeed : 1e-4)) return false;
            int dir = Math.Sign(speed);
            int ring = Array.IndexOf(EdgeRing, EdgeSide);
            if (ring < 0) return false;

            double surfaceY = floorY;
            if (EdgeSide == 0)
            {
                // Pencere üstündeki araç da ekran kenarına yaslanan pencereden rampayla çıkar.
                if (StandingOnId != 0)
                {
                    if (dir > 0 ? StandingRight < canvasWidth - 8 : StandingLeft > 8) return false;
                    surfaceY = Y + DownExtent(0);
                }
                else if (Y < floorY - DownExtent(0) - 1) return false; // havada
                if (Math.Abs(VelocityY) > 1.5 || CornerBlendSmoothed > 0.02) return false; // iniyor / açısı oturmadı
            }
            else if (EdgeSide == 2)
            {
                if (Math.Abs(Y - UpExtent(0)) > 2) return false;
            }
            else
            {
                double wallX = EdgeSide == -1 ? SideExtent(1) : canvasWidth - SideExtent(1);
                if (Math.Abs(X - wallX) > 2 || CornerBlendSmoothed < 0.98) return false;
            }

            double halfLength = HalfLength;
            double limit = (Math.Min(canvasWidth, surfaceY) - 2 * halfLength) / 2; // iki köşeye de yer kalsın
            if (limit <= 0) return false; // araç bu ekrana dik sığmıyor
            double radius = Math.Min(Math.Max(CornerMinRadius, halfLength * CornerRadiusPerHalfLength), limit);

            int c = dir > 0 ? ring : (ring + 3) & 3;
            var (kx, ky) = CornerPoint(c, canvasWidth, surfaceY);
            var (ax, ay) = EdgeDirection(ring);
            double toCorner = ((kx - X) * ax + (ky - (Y + ArtCenterOffset)) * ay) * dir;
            double room = toCorner - halfLength;
            if (room > radius) return false;

            corner = c;
            cornerRadius = Math.Max(0, room);
            cornerFloorY = surfaceY;
            cornerDir = dir;
            cornerQ = dir > 0 ? -halfLength : CornerArc + halfLength;
            StandingOnId = 0;
            edgeTransitionCooldown = 0;
            cornerStuckTimer = 0;
            return true;
        }

        private double CornerArc => Math.PI / 2 * cornerRadius;

        /// <summary>Rampada bir kare ilerletir; konumu, açıyı ve hızı doğrudan yoldan yazar.</summary>
        private void StepCorner(double canvasWidth, double dt)
        {
            double arc = CornerArc;
            double halfLength = HalfLength;
            double total = arc + 2 * halfLength;
            double speed = SurfaceSpeed;

            if (IsDriven)
            {
                // Alt köşelerde yer çekimi hissi: tırmanırken hız kademeli azalır, gaz bırakılınca
                // araç rampada asılı kalmaz, zemine geri yuvarlanır.
                int uphill = corner == 0 ? 1 : corner == 3 ? -1 : 0;
                if (uphill != 0)
                {
                    if (Math.Abs(ThrottleInput) < 0.05)
                        speed -= uphill * CornerRollAccel * Math.Abs(Math.Sin(WallAngleSmoothed * Math.PI / 180)) * dt;
                    else if (Math.Sign(speed) == uphill)
                        speed *= Math.Pow(CornerClimbCarry, Math.Abs(speed) * dt / total);
                }
                if (Gear == 0) speed *= Damp(0.98, dt);
            }
            else if (speed * cornerDir < CornerMinSpeed)
            {
                speed = cornerDir * CornerMinSpeed;
            }

            cornerQ += speed * dt;

            int fromRing = corner, toRing = (corner + 1) & 3;
            bool left = cornerQ <= -halfLength, right = cornerQ >= arc + halfLength;

            // Gövdenin iki ucu yolun üstünde ve aralarındaki uzaklık hep araç boyu kadar.
            double lo = halfLength, hi = halfLength * 1.5;
            if (!left && !right)
            {
                for (int i = 0; i < 24; i++)
                {
                    double mid = (lo + hi) / 2;
                    var a = RampPoint(cornerQ - mid, canvasWidth);
                    var b = RampPoint(cornerQ + mid, canvasWidth);
                    if (Math.Sqrt((b.X - a.X) * (b.X - a.X) + (b.Y - a.Y) * (b.Y - a.Y)) < 2 * halfLength) lo = mid;
                    else hi = mid;
                }
            }
            var rear = RampPoint(cornerQ - lo, canvasWidth);
            var front = RampPoint(cornerQ + lo, canvasWidth);
            double dx = front.X - rear.X, dy = front.Y - rear.Y;
            double len = Math.Max(1e-6, Math.Sqrt(dx * dx + dy * dy));
            dx /= len;
            dy /= len;

            // Görselin merkezi, uçları birleştiren çizginin yarı gövde yüksekliği kadar içinde.
            double halfHeight = ArtHeight / 2.0;
            X = (front.X + rear.X) / 2 + dy * halfHeight;
            Y = (front.Y + rear.Y) / 2 - dx * halfHeight - ArtCenterOffset;

            EdgeSide = EdgeRing[cornerQ < arc / 2 ? fromRing : toRing];
            SurfaceSpeed = speed;
            CornerBlendSmoothed = OnVerticalWall ? 1 : 0;
            WallAngleSmoothed = left || right ? EdgeAngle(EdgeSide) : Math.Atan2(dy, dx) * 180 / Math.PI;
            wallAngleFrom = WallAngleSmoothed;
            wallAngleDeltaTotal = 0;
            if (left || right) corner = -1;
        }

        /// <summary>Rampa yolu: gelinen kenar, çeyrek yay, gidilen kenar. q = 0 yayın başıdır.</summary>
        private (double X, double Y) RampPoint(double q, double canvasWidth)
        {
            var (kx, ky) = CornerPoint(corner, canvasWidth, cornerFloorY);
            var (ax, ay) = EdgeDirection(corner);
            var (bx, by) = EdgeDirection(corner + 1);
            double r = cornerRadius, arc = CornerArc;
            double alongA, alongB; // köşeye göre: -a ve +b yönündeki uzaklıklar
            if (q <= 0) { alongA = q - r; alongB = 0; }
            else if (q >= arc) { alongA = 0; alongB = r + q - arc; }
            else { alongA = r * (Math.Sin(q / r) - 1); alongB = r * (1 - Math.Cos(q / r)); }
            return (kx + ax * alongA + bx * alongB, ky + ay * alongA + by * alongB);
        }
    }
}
