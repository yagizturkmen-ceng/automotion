using System;

namespace AutoMotion.Utilities
{
    /// <summary>Parçacığın nasıl davrandığı: eski düz parıltı, yerçekimine düşen kıvılcım, yayılıp
    /// yavaşlayan toz, yükselip genişleyen duman ve geri düşen su damlası.</summary>
    public enum ParticleKind { Glow, Spark, Dust, Smoke, Droplet }

    /// <summary>
    /// Sahnedeki tek bir efekt parçacığının saf sayısal durumu. Çizim tarafı (MainWindow) buna yalnızca
    /// renk ekler; hareket kuralları burada, WPF'ten bağımsız ve test edilebilir.
    /// </summary>
    public class MovingParticle
    {
        public double X { get; set; }
        public double Y { get; set; }
        public double VelocityX { get; set; }
        public double VelocityY { get; set; }
        public double Size { get; set; }
        public double Opacity { get; set; }
        public ParticleKind Kind { get; set; }

        /// <summary>Doğuştan bu yana geçen süre (60 FPS karesi).</summary>
        public double Age { get; set; }

        /// <summary>Doğuş anındaki opaklık; ilk adımda Opacity'den alınır.</summary>
        public double StartOpacity { get; set; } = double.NaN;
    }

    /// <summary>
    /// Parçacık türlerine göre fizik: yerçekimi, hava sürtünmesi, büyüme/küçülme ve ömür boyunca
    /// yumuşak sönme. Eskiden tüm parçacıklar sabit hızla düz çizgide gidip doğrusal sönüyordu;
    /// kıvılcımlar yay çizmiyor, toz yayılmıyor, su damlası havada asılı kalıyordu.
    /// Tüm adımlar kare hızından bağımsızdır (bkz. <see cref="Easing"/>).
    /// </summary>
    public static class ParticleMotion
    {
        /// <param name="Gravity">Kare başına dikey hız değişimi (+ aşağı, - yukarı).</param>
        /// <param name="Drag">60 FPS'te kare başına hız çarpanı.</param>
        /// <param name="Growth">Kare başına boyut değişimi (piksel).</param>
        /// <param name="LifeFrames">Ömür (kare).</param>
        /// <param name="FadeExponent">Sönme eğrisi: 1 doğrusal, büyük değer sona kadar parlak kalır.</param>
        public readonly record struct Profile(double Gravity, double Drag, double Growth, double LifeFrames, double FadeExponent);

        public static Profile For(ParticleKind kind) => kind switch
        {
            ParticleKind.Spark => new Profile(0.16, 0.965, -0.05, 34, 2.2),
            ParticleKind.Dust => new Profile(-0.006, 0.93, 0.22, 46, 1.0),
            ParticleKind.Smoke => new Profile(-0.018, 0.97, 0.16, 70, 1.4),
            ParticleKind.Droplet => new Profile(0.14, 0.985, -0.03, 30, 1.6),
            _ => new Profile(0, 1, 0, 25, 1)
        };

        /// <summary>Parçacığı dt kare ilerletir. Ömrü bittiyse false döner.</summary>
        public static bool Step(MovingParticle p, double dt)
        {
            if (double.IsNaN(p.StartOpacity)) p.StartOpacity = p.Opacity;
            p.Age += dt;

            if (p.Kind == ParticleKind.Glow)
            {
                // Eski davranış birebir korunur (neon iz, geri tepme alevi vb.).
                p.X += p.VelocityX * dt;
                p.Y += p.VelocityY * dt;
                p.Opacity -= 0.04 * dt;
                return p.Opacity > 0;
            }

            var profile = For(p.Kind);
            p.VelocityY += profile.Gravity * dt;
            double drag = Easing.Damp(profile.Drag, dt);
            p.VelocityX *= drag;
            p.VelocityY *= drag;
            p.X += p.VelocityX * dt;
            p.Y += p.VelocityY * dt;
            p.Size = Math.Max(0.6, p.Size + profile.Growth * dt);

            double life = Easing.Clamp01(p.Age / profile.LifeFrames);
            p.Opacity = p.StartOpacity * (1 - Math.Pow(life, profile.FadeExponent));
            return life < 1 && p.Opacity > 0.005;
        }

        /// <summary>Kıvılcımın sıcaklığı: 1 yeni doğmuş (beyaz-sarı), 0 sönmek üzere (kızıl).</summary>
        public static double Heat(MovingParticle p)
            => 1 - Easing.Clamp01(p.Age / For(p.Kind).LifeFrames);
    }
}
