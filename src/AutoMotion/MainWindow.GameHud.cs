using System;
using System.Windows;
using AutoMotion.Models;
using AutoMotion.Services;

namespace AutoMotion
{
    // Oyun HUD şeridi: sol üstte para, araç sayısı ve seçili ya da sürülen aracın yakıt, sağlık ve hız
    // bilgisi. Tıklamaları geçirdiği için tıklanabilir yüzeylere (InteractiveSurfaces) eklenmez.
    public partial class MainWindow
    {
        private const double GameHudBarWidth = 62;

        private void ApplyGameHudPreference(AppSettings prefs)
        {
            GameHudCheckBox.IsChecked = prefs.GameHud;
            GameHudStrip.Visibility = prefs.GameHud ? Visibility.Visible : Visibility.Collapsed;
        }

        private void GameHudCheckBox_Click(object sender, RoutedEventArgs e)
        {
            bool on = GameHudCheckBox.IsChecked == true;
            GameHudStrip.Visibility = on ? Visibility.Visible : Visibility.Collapsed;
            settings.Current.GameHud = on;
            settings.Save();
            if (on) UpdateGameHud();
            PlayUiClick();
        }

        /// <summary>Şeridi tazeler (UpdateUI içinden).</summary>
        private void UpdateGameHud()
        {
            if (GameHudStrip.Visibility != Visibility.Visible) return;

            GameHudMoneyTxt.Text = $"${gameCore.GameData.Money}";
            GameHudCountTxt.Text = Loc.T("dock.vehicle_count", gameCore.AutoMotions.Count);

            var vehicle = drivenVehicle ?? selectedVehicle;
            if (vehicle == null || !gameCore.AutoMotions.Contains(vehicle))
            {
                GameHudVehicleTxt.Text = Loc.T("hud.no_vehicle");
                GameHudVehicleStats.Visibility = Visibility.Collapsed;
                return;
            }

            GameHudVehicleTxt.Text = string.IsNullOrWhiteSpace(vehicle.Name) ? vehicle.Type.ToUpperInvariant() : vehicle.Name;
            GameHudVehicleStats.Visibility = Visibility.Visible;
            GameHudFuelFill.Width = GameHudBarWidth * UiLayoutRules.BarFraction(vehicle.Fuel, vehicle.MaxFuel);
            GameHudHpFill.Width = GameHudBarWidth * UiLayoutRules.BarFraction(vehicle.HP, vehicle.MaxHP);
            double speedKmh = Math.Sqrt(vehicle.VelocityX * vehicle.VelocityX + vehicle.VelocityY * vehicle.VelocityY) * Vehicle.SpeedDisplayScale;
            GameHudSpeedTxt.Text = Loc.T("hud.speed", (int)Math.Round(speedKmh));
        }
    }
}
