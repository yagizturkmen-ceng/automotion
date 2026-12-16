using System;
using System.Threading.Tasks;
using System.Windows;
using AutoMotion.Services;

namespace AutoMotion
{
    // Güncelleme denetimi: açılışta (Ayarlar'dan kapatılabilir) ve "Şimdi denetle" düğmesiyle
    // GitHub Releases'taki en yeni sürüme bakar. Yalnızca haber verir; indirme kullanıcıya bırakılır.
    public partial class MainWindow
    {
        private bool updateCheckRunning;

        private void ApplyUpdatePreference(AppSettings prefs)
        {
            if (UpdateCheckBox != null) UpdateCheckBox.IsChecked = prefs.CheckForUpdates;
            if (prefs.CheckForUpdates) _ = CheckForUpdatesAsync(manual: false, delaySeconds: 10);
        }

        private void UpdateCheckBox_Click(object sender, RoutedEventArgs e)
        {
            settings.Current.CheckForUpdates = UpdateCheckBox.IsChecked == true;
            settings.SaveDeferred();
        }

        private void CheckUpdatesNowBtn_Click(object sender, RoutedEventArgs e) =>
            _ = CheckForUpdatesAsync(manual: true, delaySeconds: 0);

        private async Task CheckForUpdatesAsync(bool manual, int delaySeconds)
        {
            if (updateCheckRunning) return;
            updateCheckRunning = true;
            try
            {
                // Açılışta ağ isteği ilk çizimi yavaşlatmasın diye kısa bir gecikmeyle başlar.
                if (delaySeconds > 0) await Task.Delay(TimeSpan.FromSeconds(delaySeconds));
                var result = await UpdateService.CheckAsync();
                var current = UpdateService.CurrentVersion.ToString(3);

                switch (result.Status)
                {
                    case UpdateCheckStatus.NewVersion:
                        string latest = result.Latest.ToString(3);
                        ShowToast(Loc.T("update.available", latest, current));
                        if (manual && MessageBox.Show(this, Loc.T("update.open_page", latest), "AutoMotion",
                                MessageBoxButton.YesNo, MessageBoxImage.Information) == MessageBoxResult.Yes)
                            OpenUpdatePage(result.PageUrl);
                        break;
                    case UpdateCheckStatus.UpToDate:
                        if (manual) ShowToast(Loc.T("update.up_to_date", current));
                        break;
                    default:
                        if (manual) ShowToast(Loc.T("update.failed"));
                        break;
                }
            }
            finally
            {
                updateCheckRunning = false;
            }
        }

        private static void OpenUpdatePage(string url)
        {
            try
            {
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(url) { UseShellExecute = true });
            }
            catch
            {
                // Tarayıcı açılamazsa sessiz geçilir; bildirim zaten gösterildi.
            }
        }
    }
}
