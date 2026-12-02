using System;
using System.Windows.Media;
using AutoMotion.Models;

namespace AutoMotion
{
    // Araçların zeminle temas efektleri (marka görselli araçlar dahil).
    public partial class MainWindow
    {
        private static readonly Color DustColor = Color.FromRgb(176, 160, 136);
        private static readonly Color SprayColor = Color.FromRgb(190, 220, 245);
        private static readonly Color PullAwaySmokeColor = Color.FromRgb(70, 70, 74);

        /// <summary>
        /// Sert inişte iki yana toz bulutu, ağır araçlarda kalkışta egzoz duman öbeği, ıslak zeminde
        /// tekerlek arkasından su sıçraması. Mevcut parçacık sistemini (önbellekli parıltı, üst
        /// sınır) kullanır; düşük efekt modunda kapalıdır.
        /// </summary>
        private void SpawnSurfaceEffects(Vehicle vehicle, double speed)
        {
            if (lowEffectsMode)
            {
                vehicle.PendingLandingDust = 0;
                vehicle.PendingPullAway = false;
                return;
            }

            double groundY = vehicle.Y + vehicle.Height / 2.0;

            if (vehicle.PendingLandingDust > 0)
            {
                int count = (int)Math.Clamp(vehicle.PendingLandingDust * 1.5, 6, 18);
                for (int i = 0; i < count; i++)
                {
                    int side = i % 2 == 0 ? -1 : 1;
                    particles.Add(new VehicleParticle
                    {
                        X = vehicle.X + side * vehicle.Width * (0.25 + Random.Shared.NextDouble() * 0.25),
                        Y = groundY - 2,
                        VelocityX = side * (0.6 + Random.Shared.NextDouble() * 1.6),
                        VelocityY = -(0.2 + Random.Shared.NextDouble() * 0.9),
                        Size = Random.Shared.Next(4, 9),
                        Opacity = 0.8,
                        Color = DustColor
                    });
                }
                vehicle.PendingLandingDust = 0;
            }

            if (vehicle.PendingPullAway)
            {
                vehicle.PendingPullAway = false;
                bool heavy = vehicle.Type is "truck" or "bus" or "tractor" or "train";
                if (heavy && vehicle.EdgeSide == 0)
                {
                    // Egzoz aracın arkasında: gideceği yönün tersi.
                    double backSign = vehicle.VelocityX >= 0 ? -1 : 1;
                    for (int i = 0; i < 4; i++)
                    {
                        particles.Add(new VehicleParticle
                        {
                            X = vehicle.X + backSign * vehicle.Width * 0.48,
                            Y = groundY - vehicle.Height * 0.25,
                            VelocityX = backSign * (0.3 + Random.Shared.NextDouble() * 0.5),
                            VelocityY = -(0.4 + Random.Shared.NextDouble() * 0.6),
                            Size = Random.Shared.Next(5, 10),
                            Opacity = 0.7,
                            Color = PullAwaySmokeColor
                        });
                    }
                }
            }

            if (vehicle.IsWet && vehicle.EdgeSide == 0 && speed > 0.8 && Random.Shared.NextDouble() < 0.35)
            {
                double backSign = vehicle.VelocityX >= 0 ? -1 : 1;
                particles.Add(new VehicleParticle
                {
                    X = vehicle.X + backSign * vehicle.Width * 0.35,
                    Y = groundY - 3,
                    VelocityX = backSign * (0.4 + speed * 0.25),
                    VelocityY = -(0.6 + Random.Shared.NextDouble() * 0.8),
                    Size = Random.Shared.Next(2, 5),
                    Opacity = 0.7,
                    Color = SprayColor
                });
            }
        }
    }
}
