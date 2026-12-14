using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using AutoMotion.Models;
using AutoMotion.Services;
using AutoMotion.Utilities;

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
        private static readonly Color SparkColor = Color.FromRgb(255, 190, 60);
        private static readonly Color SparkHotColor = Color.FromRgb(255, 244, 190);
        private static readonly Color SparkCoolColor = Color.FromRgb(232, 84, 30);
        private static readonly Color BrokenSmokeColor = Color.FromRgb(90, 90, 96);
        private static readonly Brush SirenRed = Freeze(new SolidColorBrush(Color.FromArgb(230, 255, 40, 40)));
        private static readonly Brush SirenBlue = Freeze(new SolidColorBrush(Color.FromArgb(230, 40, 110, 255)));
        private static Brush Freeze(Brush b) { b.Freeze(); return b; }

        private bool collisionEffectsEnabled = true;
        private bool taskbarRoadEnabled;
        private static readonly Brush RoadLineBrush = Freeze(new SolidColorBrush(Color.FromArgb(200, 255, 214, 64)));
        private static readonly DoubleCollection RoadDash = FreezeDash();
        private static DoubleCollection FreezeDash() { var d = new DoubleCollection { 4, 3 }; d.Freeze(); return d; }

        /// <summary>Görev çubuğunun üst kenarına sarı kesik şerit çizgisi: araçların yolu.</summary>
        private void DrawTaskbarRoad()
        {
            if (!taskbarRoadEnabled) return;
            if (monitorFloors.Count == 0)
            {
                DrawRoadSegment(0, RenderCanvas.ActualWidth, RenderCanvas.ActualHeight);
                return;
            }
            foreach (var (left, right, floorY) in monitorFloors)
                DrawRoadSegment(left, right, floorY);
        }

        private void DrawRoadSegment(double left, double right, double floorY)
        {
            var line = scene.Rent<Line>(ScenePool.RoadLine);
            line.X1 = left; line.X2 = right;
            line.Y1 = line.Y2 = floorY - 2;
            line.Stroke = RoadLineBrush;
            line.StrokeThickness = 2;
            line.StrokeDashArray = RoadDash;
            line.IsHitTestVisible = false;
        }

        /// <summary>Siren ışığı, arıza rozeti/dumanı, çarpışma kıvılcımı ve korna.</summary>
        private void DrawRoadEventEffects(Vehicle vehicle)
        {
            if (vehicle.PendingHonk)
            {
                vehicle.PendingHonk = false;
                soundEngine?.PlayHorn(vehicle.Type);
            }

            if (vehicle.SirenOn)
            {
                bool phase = (Environment.TickCount64 / 180) % 2 == 0;
                var light = scene.Rent<Ellipse>(ScenePool.SirenLight);
                light.Width = 14; light.Height = 8;
                light.Fill = phase ? SirenRed : SirenBlue;
                light.Effect = null;
                Canvas.SetLeft(light, vehicle.X - 7 + (phase ? -6 : 6));
                Canvas.SetTop(light, VehicleTopY(vehicle) - 6);
            }

            if (vehicle.IsBrokenDown)
            {
                var badge = SceneIcons.Apply(scene.Rent<Canvas>(ScenePool.BrokenBadge), SceneIcon.Warning, 16);
                badge.IsHitTestVisible = true;
                badge.Background = Brushes.Transparent;
                badge.ToolTip = Loc.T("ui.ariza_tamir_icin_tikla");
                Canvas.SetLeft(badge, vehicle.X - 8);
                Canvas.SetTop(badge, VehicleTopY(vehicle) - 22);
                if (!lowEffectsMode && Random.Shared.NextDouble() < 0.25)
                {
                    double front = vehicle.FacingLeft ? -1 : 1;
                    particles.Add(new VehicleParticle
                    {
                        X = vehicle.X + front * vehicle.Width * 0.35,
                        Y = vehicle.Y - vehicle.Height * 0.2,
                        VelocityX = (Random.Shared.NextDouble() - 0.5) * 0.4,
                        VelocityY = -(0.5 + Random.Shared.NextDouble() * 0.6),
                        Size = Random.Shared.Next(5, 9),
                        Opacity = 0.6,
                        Color = BrokenSmokeColor,
                        Kind = ParticleKind.Smoke
                    });
                }
            }

            if (vehicle.PendingSpark)
            {
                vehicle.PendingSpark = false;
                if (!lowEffectsMode && collisionEffectsEnabled)
                {
                    // Kıvılcımlar çoğunlukla yukarı saçılır, yerçekimiyle yay çizip düşerken soğur.
                    for (int i = 0; i < 16; i++)
                    {
                        double a = -Math.PI / 2 + (Random.Shared.NextDouble() - 0.5) * Math.PI * 1.6;
                        double v = 2.0 + Random.Shared.NextDouble() * 3.5;
                        particles.Add(new VehicleParticle
                        {
                            X = vehicle.SparkX, Y = vehicle.SparkY,
                            VelocityX = Math.Cos(a) * v, VelocityY = Math.Sin(a) * v - 0.5,
                            Size = 2 + Random.Shared.NextDouble() * 2.5, Opacity = 1, Color = SparkColor,
                            Kind = ParticleKind.Spark
                        });
                    }
                }
            }
        }

        private void SpawnSurfaceEffects(Vehicle vehicle, double speed)
        {
            DrawRoadEventEffects(vehicle);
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
                        // Sürtünmeli toz: hızlı fırlar, yavaşlarken kabarıp dağılır.
                        VelocityX = side * (1.2 + Random.Shared.NextDouble() * 2.6),
                        VelocityY = -(0.2 + Random.Shared.NextDouble() * 0.7),
                        Size = Random.Shared.Next(3, 7),
                        Opacity = 0.75,
                        Color = DustColor,
                        Kind = ParticleKind.Dust
                    });
                }
                vehicle.PendingLandingDust = 0;
            }

            if (vehicle.PendingPullAway)
            {
                vehicle.PendingPullAway = false;
                bool heavy = vehicle.Type is "truck" or "bus" or "tractor" or "train";
                if (!heavy && vehicle.HasEngine && vehicle.EdgeSide == 0)
                {
                    for (int k = 0; k < 3; k++) EmitExhaust(vehicle, 0.5, 1.4);
                }
                else if (heavy && vehicle.EdgeSide == 0)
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
                            Size = Random.Shared.Next(4, 8),
                            Opacity = 0.7,
                            Color = PullAwaySmokeColor,
                            Kind = ParticleKind.Smoke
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
                    Color = SprayColor,
                    Kind = ParticleKind.Droplet
                });
            }
        }
    }
}
