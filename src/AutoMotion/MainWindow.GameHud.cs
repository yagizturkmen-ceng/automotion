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
                GameHudKeysTxt.Visibility = Visibility.Collapsed;
                return;
            }

            // Sürüşte rakam tuşları vites seçtiği için kısayol satırı yalnız sürülmeyen seçili araçta görünür.
            GameHudKeysTxt.Visibility = drivenVehicle == null && shortcutsEnabled ? Visibility.Visible : Visibility.Collapsed;

            GameHudVehicleTxt.Text = string.IsNullOrWhiteSpace(vehicle.Name) ? vehicle.Type.ToUpperInvariant() : vehicle.Name;
            GameHudVehicleStats.Visibility = Visibility.Visible;
            GameHudFuelFill.Width = GameHudBarWidth * UiLayoutRules.BarFraction(vehicle.Fuel, vehicle.MaxFuel);
            GameHudHpFill.Width = GameHudBarWidth * UiLayoutRules.BarFraction(vehicle.HP, vehicle.MaxHP);
            double speedKmh = Math.Sqrt(vehicle.VelocityX * vehicle.VelocityX + vehicle.VelocityY * vehicle.VelocityY) * Vehicle.SpeedDisplayScale;
            GameHudSpeedTxt.Text = Loc.T("hud.speed", (int)Math.Round(speedKmh));

            var engineVisibility = vehicle.HasEngine ? Visibility.Visible : Visibility.Collapsed;
            GameHudRpmTxt.Visibility = engineVisibility;
            GameHudGearTxt.Visibility = engineVisibility;
            if (!vehicle.HasEngine) return;
            GameHudRpmTxt.Text = Loc.T("hud.rpm", (int)(Math.Round(vehicle.EngineRpm / 50) * 50));
            int gear = vehicle == drivenVehicle ? vehicle.Gear : vehicle.AutoGearNow;
            GameHudGearTxt.Text = Loc.T("hud.gear", UiLayoutRules.GearLabel(gear));
        }

        /// <summary>1-8 tuşları: seçili araçta halka menüdeki işlemleri doğrudan yapar.</summary>
        private bool RunQuickAction(int digit)
        {
            var vehicle = selectedVehicle;
            var action = UiLayoutRules.QuickActionForDigit(digit);
            if (action == QuickAction.None || vehicle == null || !gameCore.AutoMotions.Contains(vehicle)) return false;

            switch (action)
            {
                case QuickAction.Lock: ToggleVehicleLock(vehicle); break;
                case QuickAction.Fly: ToggleVehicleFly(vehicle); break;
                case QuickAction.Trailer:
                    if (TrailerHitch.AllowedTrailers(vehicle.Type, vehicle.Brand).Count == 0) return false;
                    ShowVehicleRadialMenu(vehicle, trailerRing: true);
                    break;
                case QuickAction.Fuel: BuyAndUseOn(new Fuel("regular") { Cost = CurrentFuelPrice() }, vehicle); break;
                case QuickAction.Repair: BuyAndUseOn(new RepairKit("standard"), vehicle); break;
                case QuickAction.Item: UseLastItemOn(vehicle); break;
                case QuickAction.Drive: StartDriving(vehicle); break;
                case QuickAction.Delete: DeleteSelectedBtn_Click(null, null); break;
            }
            return true;
        }
    }
}
