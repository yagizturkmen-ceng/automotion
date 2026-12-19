using System.Windows;
using AutoMotion.Views;

namespace AutoMotion
{
    /// <summary>
    /// Arayüz görünümü penceresini açar: palet, ayrıntılı renk seçimi, köşe/kenarlık, yazı tipi ve
    /// tüm panellerin boyutu (bkz. Views/AppearanceWindow.cs, Services/AppearanceService.cs).
    /// </summary>
    public partial class MainWindow
    {
        private AppearanceWindow appearanceWindow;

        private void AppearanceStudioBtn_Click(object sender, RoutedEventArgs e)
        {
            // Tek pencere: açıksa öne getir.
            if (appearanceWindow != null)
            {
                appearanceWindow.Activate();
                return;
            }

            appearanceWindow = new AppearanceWindow(settings.Current.Appearance, appearance =>
            {
                settings.Current.Appearance = appearance;
                settings.SaveDeferred();
            }, ScaleAllPanels) { Owner = this };
            appearanceWindow.Closed += (_, _) => appearanceWindow = null;
            appearanceWindow.Show();
        }

        /// <summary>Tüm panelleri aynı ölçeğe getirir ve düzeni kaydeder.</summary>
        private void ScaleAllPanels(double scale)
        {
            foreach (var panel in AllResizablePanels())
                SetPanelScale(panel, scale);
            SavePanelLayout();
        }
    }
}
