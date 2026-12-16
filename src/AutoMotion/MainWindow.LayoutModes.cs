using System.Windows;
using System.Windows.Controls;
using AutoMotion.Models;

namespace AutoMotion
{
    // Arayüz düzenleri arasında geçiş: Klasik ve Akıllı Dock'ta panel kullanıcının bıraktığı yerde
    // durur; Kontrol Merkezi'nde ekranın ortasında geniş açılır, kenar çekmecesinde sağ kenara
    // yaslanır. Sabit yerleşimli düzene geçerken serbest konum saklanır, geri dönünce geri konur ve
    // panel düzeni kaydedilirken de o serbest konum yazılır (bkz. SavePanelLayout).
    public partial class MainWindow
    {
        private Point? freePanelPosition;

        private void ApplyUiLayout(UiLayout layout)
        {
            bool wasFree = UiLayoutRules.IsFreePlacement(uiLayout);
            bool isFree = UiLayoutRules.IsFreePlacement(layout);
            if (wasFree && !isFree)
            {
                freePanelPosition = new Point(Canvas.GetLeft(MasterPanel), Canvas.GetTop(MasterPanel));
            }
            else if (!wasFree && isFree && freePanelPosition is Point p)
            {
                Canvas.SetLeft(MasterPanel, p.X);
                Canvas.SetTop(MasterPanel, p.Y);
                freePanelPosition = null;
            }

            uiLayout = layout;
            SmartDockBar.Visibility = layout == UiLayout.SmartDock ? Visibility.Visible : Visibility.Collapsed;
            DockCenterBtn.Visibility = layout == UiLayout.ControlCenter ? Visibility.Visible : Visibility.Collapsed;
            DrawerHandleBtn.Visibility = layout == UiLayout.EdgeDrawer ? Visibility.Visible : Visibility.Collapsed;
            MasterPanel.Width = layout == UiLayout.ControlCenter ? UiLayoutRules.ControlCenterWidth : UiLayoutRules.DefaultPanelWidth;

            if (MasterPanel.IsVisible) PlaceMasterPanelForLayout();
            UpdateSmartDockHighlights();
        }

        /// <summary>Sabit yerleşimli düzende paneli yerine koyar; serbest düzende dokunmaz.</summary>
        private void PlaceMasterPanelForLayout()
        {
            double panelWidth = MasterPanel.Width * GetPanelScale(MasterPanel);
            var place = UiLayoutRules.PanelPlacement(uiLayout, RenderCanvas.ActualWidth, panelWidth);
            if (place is not (double left, double top)) return;
            Canvas.SetLeft(MasterPanel, left);
            Canvas.SetTop(MasterPanel, top);
        }

        /// <summary>Kontrol Merkezi düğmesi ve çekmece tutamacı: paneli açar ya da kapatır.</summary>
        private void LayoutPanelToggle_Click(object sender, RoutedEventArgs e)
        {
            PlayUiClick();
            bool open = PanelsContainer.Visibility == Visibility.Visible && MasterPanel.Visibility == Visibility.Visible;
            if (open)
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
            ShowMasterPanelTab(MasterTabControl.SelectedItem as TabItem ?? TabStats);
            UpdateSmartDockHighlights();
        }

        /// <summary>Kaydedilecek panel konumu: sabit yerleşimli düzende saklanan serbest konum.</summary>
        private (double left, double top) MasterPanelSavePosition()
        {
            if (!UiLayoutRules.IsFreePlacement(uiLayout) && freePanelPosition is Point p) return (p.X, p.Y);
            return (Canvas.GetLeft(MasterPanel), Canvas.GetTop(MasterPanel));
        }
    }
}
