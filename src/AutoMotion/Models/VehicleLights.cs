namespace AutoMotion.Models
{
    /// <summary>Araç lambalarının yumuşak yanıp sönme durumu (bkz. LightRules).</summary>
    public partial class Vehicle
    {
        /// <summary>Ortam karanlığı (0 gündüz, 1 gece); ana pencere her karede günceller.</summary>
        public static double AmbientNight;

        /// <summary>Kullanıcı ayarı: farlar gündüz de yansın.</summary>
        public static bool HeadlightsAlwaysOn;

        /// <summary>Farların anlık parlaklığı (0-1).</summary>
        public double HeadlightLevel { get; private set; }

        /// <summary>Çizilecek far parlaklığı: yumuşak seviye, far kırpma anında keskin yanar.</summary>
        public double HeadlightIntensity => System.Math.Max(HeadlightLevel, MotionComfort.Damp(System.Math.Clamp(HeadlightFlash / 10.0, 0, 1)));

        /// <summary>Stop lambalarının anlık parlaklığı (0-1).</summary>
        public double BrakeLevel { get; private set; }

        /// <summary>Kısa fren darbesi (kare): çarpışma gibi anlık olaylarda stop lambası bir an yanar.</summary>
        public double BrakePulseFrames { get; set; }

        private void UpdateLights(double dt)
        {
            if (BrakePulseFrames > 0) BrakePulseFrames = System.Math.Max(0, BrakePulseFrames - dt);
            bool canShine = HasEngine && Fuel > 0 && !IsDestroyed;
            double headTarget = canShine
                ? LightRules.HeadlightTarget(AmbientNight, 0, HeadlightsAlwaysOn)
                : 0;
            HeadlightLevel = LightRules.Approach(HeadlightLevel, headTarget, dt);
            double brakeTarget = LightRules.BrakeTarget(IsBraking || BrakePulseFrames > 0, HeadlightLevel);
            BrakeLevel = LightRules.Approach(BrakeLevel, brakeTarget, dt);
        }
    }
}
