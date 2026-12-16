using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using AutoMotion.Models;
using AutoMotion.Services;
using AutoMotion.Utilities;

namespace AutoMotion
{
    // Masaüstü modu (araçlar ikonların arasında gezip onlara çarpar) ve far ayarı.
    // Gerçek masaüstü ikonları HİÇ taşınmaz: çarpma efekti ikonun üstüne çizilen bir vurgu çerçevesidir.
    public partial class MainWindow
    {
        private bool desktopModeEnabled;
        private bool headlightsAlwaysOn;

        private sealed class IconBump
        {
            public Rect Bounds;
            public double StartSeconds;
            public double Strength;
        }

        private readonly List<IconBump> iconBumps = new();
        private readonly Stopwatch desktopModeClock = Stopwatch.StartNew();
        private double lastDesktopModeSeconds;
        private double lastIconBumpSoundSeconds = -10;

        /// <summary>Lamba parlamasının titreşimi için süre (saniye).</summary>
        private double LightClockSeconds => desktopModeClock.Elapsed.TotalSeconds;

        private static readonly Brush IconBumpFillBrush = CreateFrozenBrush(Color.FromArgb(34, 255, 255, 255));
        private static readonly Brush IconBumpBorderBrush = CreateFrozenBrush(Color.FromArgb(190, 255, 236, 170));

        /// <summary>
        /// Her oyun karesinde: lambaların ortam bilgisini araçlara verir, masaüstü modunda ikon
        /// çarpışmalarını çözer.
        /// </summary>
        private void UpdateLightsAndDesktopMode()
        {
            Vehicle.AmbientNight = IsNightActive() ? System.Math.Clamp(GetNightFactor(), 0, 1) : 0;
            Vehicle.HeadlightsAlwaysOn = headlightsAlwaysOn;
            Vehicle.DesktopModeActive = desktopModeEnabled;

            double now = desktopModeClock.Elapsed.TotalSeconds;
            double dtSeconds = Math.Clamp(now - lastDesktopModeSeconds, 0, 0.25);
            lastDesktopModeSeconds = now;

            iconBumps.RemoveAll(b => now - b.StartSeconds >= DesktopIconRules.WobbleSeconds);
            if (!desktopModeEnabled) return;

            var icons = Vehicle.SharedRoamAvoid;
            if (icons == null || icons.Count == 0) return;

            foreach (var vehicle in gameCore.AutoMotions)
            {
                if (vehicle.IconBumpCooldown > 0) vehicle.IconBumpCooldown = Math.Max(0, vehicle.IconBumpCooldown - dtSeconds);

                // Yalnızca masaüstünde serbestçe dolaşan ya da kullanıcının sürdüğü araçlar ikonlara çarpar;
                // dosya açma/pencere kapatma rotaları hedef ikona ulaşabilsin diye muaf.
                bool roaming = vehicle.DesktopRoamRoute && (vehicle.CustomPath.Count > 0 || vehicle.DesktopParkFrames > 0);
                if (!(roaming || vehicle.IsDriven)) continue;
                if (vehicle.IsDragged || vehicle.IsFlying || vehicle.IsDestroyed || vehicle.EdgeSide != 0) continue;

                double halfW = vehicle.Width / 2.0 * 0.85;
                double halfH = vehicle.Height / 2.0 * 0.7;
                for (int i = 0; i < icons.Count; i++)
                {
                    var icon = icons[i];
                    if (icon.Width <= DesktopIconRules.HitInsetPx * 2 || icon.Height <= DesktopIconRules.HitInsetPx * 2) continue;
                    icon.Inflate(-DesktopIconRules.HitInsetPx, -DesktopIconRules.HitInsetPx);

                    var hit = DesktopIconRules.Resolve(icon, vehicle.X, vehicle.Y, halfW, halfH);
                    if (!hit.Hit) continue;

                    vehicle.X += hit.PushX;
                    vehicle.Y += hit.PushY;
                    double impact = -(vehicle.VelocityX * hit.NormalX + vehicle.VelocityY * hit.NormalY);
                    var (vx, vy) = DesktopIconRules.Reflect(vehicle.VelocityX, vehicle.VelocityY, hit.NormalX, hit.NormalY, 0.55);
                    vehicle.VelocityX = vx;
                    vehicle.VelocityY = vy;

                    // İkonun içindeki ara durağa ulaşılamaz: çarpınca o durak rotadan düşer.
                    if (vehicle.CustomPath.Count > 0 && icon.Contains(vehicle.CustomPath[0]))
                    {
                        vehicle.CustomPath.RemoveAt(0);
                        if (vehicle.CustomPath.Count == 0 && vehicle.DesktopRoamRoute)
                            vehicle.DesktopParkFrames = 30;
                    }

                    if (impact > 0.6 && vehicle.IconBumpCooldown <= 0)
                    {
                        vehicle.IconBumpCooldown = 0.35;
                        OnIconBumped(vehicle, icons[i], hit, impact, now);
                    }
                    break; // aynı karede tek ikon yeter
                }
            }
        }

        private void OnIconBumped(Vehicle vehicle, Rect icon, IconHit hit, double impact, double now)
        {
            double strength = Math.Clamp(impact / 4.0, 0.25, 1.0);
            iconBumps.Add(new IconBump { Bounds = icon, StartSeconds = now, Strength = strength });
            vehicle.BrakePulseFrames = 18; // çarpınca stop lambası bir an yanar

            double contactX = vehicle.X - hit.NormalX * vehicle.Width * 0.45;
            double contactY = vehicle.Y - hit.NormalY * vehicle.Height * 0.35;
            if (impact > 2.0)
            {
                vehicle.SparkX = contactX;
                vehicle.SparkY = contactY;
                vehicle.PendingSpark = true;
            }
            if (impact > 5.0) vehicle.ApplyImpactDamage(impact);

            if (!lowEffectsMode)
            {
                int count = (int)Math.Round(3 + 5 * strength);
                for (int i = 0; i < count; i++)
                {
                    particles.Add(new VehicleParticle
                    {
                        X = contactX,
                        Y = contactY,
                        VelocityX = hit.NormalX * (0.5 + Random.Shared.NextDouble()) + (Random.Shared.NextDouble() - 0.5) * 1.2,
                        VelocityY = hit.NormalY * (0.5 + Random.Shared.NextDouble()) - Random.Shared.NextDouble() * 0.8,
                        Size = Random.Shared.Next(4, 8),
                        Opacity = 0.55,
                        Color = DustColor,
                        Kind = ParticleKind.Dust
                    });
                }
            }

            if (impact > 2.5 && now - lastIconBumpSoundSeconds > 0.2)
            {
                lastIconBumpSoundSeconds = now;
                soundEngine.PlayCrash();
            }
        }

        /// <summary>Çarpılan ikonların üstünde sönümlü sallanan vurgu çerçevesi.</summary>
        private void DrawIconBumps()
        {
            if (iconBumps.Count == 0) return;
            double now = desktopModeClock.Elapsed.TotalSeconds;
            foreach (var bump in iconBumps)
            {
                double age = now - bump.StartSeconds;
                if (age < 0 || age >= DesktopIconRules.WobbleSeconds) continue;
                var (offsetX, angle) = DesktopIconRules.WobbleOffset(age, MotionComfort.Damp(bump.Strength));

                var frame = scene.Rent<Border>(ScenePool.IconBump);
                frame.IsHitTestVisible = false;
                frame.Width = bump.Bounds.Width;
                frame.Height = bump.Bounds.Height;
                frame.CornerRadius = new CornerRadius(6);
                frame.BorderThickness = new Thickness(2);
                frame.BorderBrush = IconBumpBorderBrush;
                frame.Background = IconBumpFillBrush;
                frame.Opacity = 1 - age / DesktopIconRules.WobbleSeconds;
                frame.RenderTransformOrigin = new Point(0.5, 1.0);
                frame.RenderTransform = new RotateTransform(angle);
                Canvas.SetLeft(frame, bump.Bounds.Left + offsetX);
                Canvas.SetTop(frame, bump.Bounds.Top);
            }
        }

        private void HeadlightsCheckBox_Click(object sender, RoutedEventArgs e)
        {
            headlightsAlwaysOn = HeadlightsCheckBox.IsChecked == true;
            settings.Current.HeadlightsAlwaysOn = headlightsAlwaysOn;
            settings.Save();
            PlayUiClick();
        }

        private void DesktopModeCheckBox_Click(object sender, RoutedEventArgs e)
        {
            SetDesktopMode(DesktopModeCheckBox.IsChecked == true);
            settings.Current.DesktopMode = desktopModeEnabled;
            settings.Save();
            PlayUiClick();
            ShowToast(Loc.T(desktopModeEnabled ? "msg.masaustu_modu_acildi" : "msg.masaustu_modu_kapandi"));
        }

        private void SetDesktopMode(bool enabled)
        {
            desktopModeEnabled = enabled;
            Vehicle.DesktopModeActive = enabled;
            if (enabled)
            {
                desktopIconsNextScanUtc = DateTime.MinValue; // ikonları hemen tara
                RefreshDesktopIconAvoidance();
            }
        }

        /// <summary>Kayıtlı ayarlardan far ve masaüstü modu tercihlerini uygular.</summary>
        private void ApplyLightAndDesktopPreferences(AppSettings prefs)
        {
            headlightsAlwaysOn = prefs.HeadlightsAlwaysOn;
            SetDesktopMode(prefs.DesktopMode);
            if (HeadlightsCheckBox != null) HeadlightsCheckBox.IsChecked = headlightsAlwaysOn;
            if (DesktopModeCheckBox != null) DesktopModeCheckBox.IsChecked = desktopModeEnabled;
        }
    }
}
