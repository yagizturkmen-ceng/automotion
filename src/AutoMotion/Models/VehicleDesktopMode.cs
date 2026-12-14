using System;

namespace AutoMotion.Models
{
    /// <summary>Masaüstü modu: araçlar ekranın her yerinde, ikonların arasında dolaşır.</summary>
    public partial class Vehicle
    {
        /// <summary>Kullanıcı ayarı (ana pencere günceller): masaüstü modu açık mı.</summary>
        public static bool DesktopModeActive;

        /// <summary>Aracın izlediği rota masaüstü modunun gezinme rotası mı (dosya açma vb. değil).</summary>
        public bool DesktopRoamRoute { get; set; }

        /// <summary>Rota bitince masaüstünde düşmeden bekleme süresi (60 FPS karesi).</summary>
        public double DesktopParkFrames { get; set; }

        /// <summary>İkona son çarpmadan beri geçen süre için bekleme (aynı çarpışma tekrar sayılmasın).</summary>
        public double IconBumpCooldown { get; set; }

        /// <summary>Masaüstü modunu kesen bir durum olunca (sürükleme, sürüş, kapanan ayar) bekleme biter.</summary>
        public void CancelDesktopPark()
        {
            DesktopParkFrames = 0;
            DesktopRoamRoute = false;
        }

        private void UpdateDesktopPark(double canvasWidth, double canvasHeight, double dt)
        {
            // Başka bir akış (dosya açma, pencere kapatma) rotayı bitirip serbest gezinmeyi kapattıysa
            // ya da araç elle tutulduysa masaüstü molası iptal: araç normal fiziğe döner.
            if (!FreeRoamPath || IsDragged || IsDriven || IsFlying || EdgeSide != 0)
            {
                CancelDesktopPark();
                return;
            }

            double speed = Math.Sqrt(VelocityX * VelocityX + VelocityY * VelocityY);
            double damp = Math.Pow(0.88, dt);
            VelocityX *= damp;
            VelocityY *= damp;
            IsBraking = speed > 0.3;

            DesktopParkFrames = Math.Max(0, DesktopParkFrames - dt);
            if (DesktopParkFrames > 0) return;

            if (DesktopModeActive && Fuel > 0 && !IsBrokenDown)
            {
                RoamRules.FillDesktopPath(CustomPath, Random.Shared, canvasWidth, canvasHeight, HalfX, HalfY, SharedRoamAvoid);
                if (CustomPath.Count > 0) return; // yeni rota; DesktopRoamRoute açık kalır
            }

            // Mod kapandıysa (ya da rota bulunamadıysa) araç zemine iner.
            FreeRoamPath = false;
            DesktopRoamRoute = false;
        }
    }
}
