using System;
using System.Windows;
using System.Windows.Controls;
using AutoMotion.Models;

namespace AutoMotion
{
    // Davranış profilleri: Ayarlar'daki Sakin / Günlük / Oyuncu düğmeleri mevcut ayarların bir
    // grubunu tek tıkla değiştirir. Kaydırıcılara değer atamak kendi ValueChanged işleyicilerini
    // tetiklediği için motor, etiket ve ayar dosyası o yoldan güncellenir.
    public partial class MainWindow
    {
        private void BehaviorProfileBtn_Click(object sender, RoutedEventArgs e)
        {
            if (sender is not Button { Tag: string id }) return;
            var p = BehaviorProfiles.Get(id);
            if (p == null) return;

            if (MasterVolumeSlider != null) MasterVolumeSlider.Value = p.MasterVolume;
            if (SfxVolumeSlider != null) SfxVolumeSlider.Value = p.SfxVolume;
            if (DirtMultiplierSlider != null) DirtMultiplierSlider.Value = p.DirtMultiplier;
            if (FuelMultiplierSlider != null) FuelMultiplierSlider.Value = p.FuelMultiplier;

            collisionEffectsEnabled = p.CollisionEffects;
            if (CollisionFxCheckBox != null) CollisionFxCheckBox.IsChecked = p.CollisionEffects;
            SetLowEffectsMode(p.LowEffectsMode);

            settings.Current.CollisionEffects = p.CollisionEffects;
            settings.Current.LowEffectsMode = p.LowEffectsMode;
            settings.Current.BehaviorProfile = id;
            settings.Save();

            RefreshBehaviorProfileButtons(id);
            PlayUiClick();
        }

        /// <summary>Seçili profilin düğmesini tam, diğerlerini soluk gösterir.</summary>
        private void RefreshBehaviorProfileButtons(string activeId)
        {
            if (BehaviorProfilePanel == null) return;
            bool any = BehaviorProfiles.Get(activeId) != null;
            foreach (var child in BehaviorProfilePanel.Children)
            {
                if (child is Button b)
                    b.Opacity = !any || string.Equals(b.Tag as string, activeId, StringComparison.Ordinal) ? 1.0 : 0.5;
            }
        }
    }
}
