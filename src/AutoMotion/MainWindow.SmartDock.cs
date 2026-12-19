using System.Windows;
using System.Windows.Controls;
using AutoMotion.Models;
using AutoMotion.Services;

namespace AutoMotion
{
    // Akıllı Dock: üst dock'ta yazılı bölüm düğmeleri (Araç ekle / Garaj / Mağaza / Ortam / Ayarlar /
    // Eklenti) ve para + araç sayısı göstergesi. Bir bölüme basınca tek panel (MasterPanel) o sekmede
    // açılır, aynı bölüme yeniden basınca kapanır. Klasik düzende bu şerit gizlenir ve eski davranış
    // olduğu gibi kalır (Ayarlar > Arayüz düzeni).
    public partial class MainWindow
    {
        private UiLayout uiLayout = UiLayout.SmartDock;

        /// <summary>Açılışta kayıtlı düzeni uygular (ApplyPersistedPreferences içinden çağrılır).</summary>
        private void ApplyPersistedUiLayout(AppSettings prefs)
        {
            var layout = UiLayoutRules.FromKey(prefs.UiLayout);

            UiLayoutCombo.SelectionChanged -= UiLayoutCombo_SelectionChanged;
            foreach (var obj in UiLayoutCombo.Items)
            {
                if (obj is ComboBoxItem item && UiLayoutRules.FromKey(item.Tag as string) == layout)
                {
                    UiLayoutCombo.SelectedItem = item;
                    break;
                }
            }
            UiLayoutCombo.SelectionChanged += UiLayoutCombo_SelectionChanged;

            MasterPanel.IsVisibleChanged -= MasterPanel_IsVisibleChanged;
            MasterPanel.IsVisibleChanged += MasterPanel_IsVisibleChanged;

            ApplyUiLayout(layout);
            // Klasik dışındaki düzenlerde açılışta panel kapalı başlar: masaüstünde yalnızca dock ve
            // araçlar kalır, panel bir düğmeye basılınca açılır.
            if (layout != UiLayout.Classic) MasterPanel.Visibility = Visibility.Collapsed;
        }


        private void UiLayoutCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (UiLayoutCombo.SelectedItem is not ComboBoxItem item) return;
            var layout = UiLayoutRules.FromKey(item.Tag as string);
            settings.Current.UiLayout = UiLayoutRules.ToKey(layout);
            settings.Save();
            ApplyUiLayout(layout);
            PlayUiClick();
        }

        private TabItem SectionTab(object sender)
        {
            if (sender == DockGarageBtn) return TabVehicle;
            if (sender == DockShopBtn) return TabShop;
            if (sender == DockSettingsBtn) return TabQuick;
            return TabExpansions;
        }

        private void DockSection_Click(object sender, RoutedEventArgs e)
        {
            var tab = SectionTab(sender);
            PlayUiClick();

            bool alreadyOpen = PanelsContainer.Visibility == Visibility.Visible
                && MasterPanel.Visibility == Visibility.Visible
                && MasterTabControl.SelectedItem == tab;
            if (alreadyOpen)
            {
                AnimateVisibility(MasterPanel, false);
                UpdateSmartDockHighlights(closing: true);
                return;
            }

            if (PanelsContainer.Visibility != Visibility.Visible)
            {
                panelsVisible = true;
                AnimateVisibility(PanelsContainer, true);
            }
            ShowMasterPanelTab(tab);

            // Ayarlar katlanmış gelir; düğmeye basan kişi ayarları görmek istiyor.
            if (tab == TabQuick && SettingsBody.Visibility != Visibility.Visible)
            {
                SettingsBody.Visibility = Visibility.Visible;
                SettingsToggleBtn.Content = "⏷";
                SettingsBody.BringIntoView();
            }
            UpdateSmartDockHighlights();
        }

        private void DockEnvironmentBtn_Click(object sender, RoutedEventArgs e)
        {
            EnvironmentPopup.IsOpen = !EnvironmentPopup.IsOpen;
            PlayUiClick();
        }

        private void MasterPanel_IsVisibleChanged(object sender, DependencyPropertyChangedEventArgs e) => UpdateSmartDockHighlights();

        /// <summary>Açık olan bölümün düğmesini sarı yapar, diğerlerini normale döndürür.</summary>
        private void UpdateSmartDockHighlights(bool closing = false)
        {
            if (SmartDockBar == null) return;
            bool open = !closing && uiLayout == UiLayout.SmartDock && MasterPanel.IsVisible;
            bool panelOpen = !closing && MasterPanel.IsVisible;
            foreach (var button in new[] { DockGarageBtn, DockShopBtn, DockSettingsBtn, DockExpansionsBtn })
                SetDockHighlight(button, open && MasterTabControl.SelectedItem == SectionTab(button));
            SetDockHighlight(DockCenterBtn, panelOpen && uiLayout == UiLayout.ControlCenter);
            SetDockHighlight(DrawerHandleBtn, panelOpen && uiLayout == UiLayout.EdgeDrawer);
        }

        private void SetDockHighlight(Button button, bool on)
        {
            if (on) button.SetResourceReference(BackgroundProperty, "AccentBrush"); // palet değişince güncellensin
            else button.ClearValue(BackgroundProperty);
        }

        /// <summary>Dock'taki para ve araç sayısı göstergesi (UpdateUI içinden).</summary>
        private void UpdateSmartDockStats()
        {
            if (uiLayout != UiLayout.SmartDock) return;
            SmartDockStatsTxt.Text = $"${gameCore.GameData.Money} · " + Loc.T("dock.vehicle_count", gameCore.AutoMotions.Count);
        }
    }
}
