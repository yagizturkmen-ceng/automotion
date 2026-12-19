using AutoMotion.Utilities;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Threading;
using AutoMotion.Services;

namespace AutoMotion
{
    // Dış (DLL) eklentiler: Ayarlar'dan aç/kapa, yüklemeden önce uyarı, hata yakalama.
    public partial class MainWindow
    {
        private void ApplyExternalPluginsPreference(AppSettings prefs)
        {
            if (ExternalPluginsCheckBox != null) ExternalPluginsCheckBox.IsChecked = prefs.ExternalPluginsEnabled;
            expansionManager.PluginFailed += (expansion, ex) =>
            {
                Debug.WriteLine($"Plugin {expansion.Id}: {ex}"); // loc:ignore - yalnızca hata ayıklama çıktısı
                ShowToast(Loc.T("msg.eklenti_hata_kapatildi", expansion.Name));
                RefreshExpansionsList();
            };
            if (prefs.ExternalPluginsEnabled)
                Dispatcher.BeginInvoke(new Action(LoadExternalPlugins), DispatcherPriority.ApplicationIdle);
        }

        /// <summary>Klasördeki DLL'leri yükler; onaylanmamış (yeni ya da değişmiş) olanlar için önce uyarı gösterir.</summary>
        private void LoadExternalPlugins()
        {
            string folder = PluginLoader.DefaultFolder;
            try { Directory.CreateDirectory(folder); } catch (Exception caught) { ErrorLog.Write(caught, "MainWindow.Plugins"); /* klasör açılamazsa aşağıda boş liste döner */ }

            var dlls = PluginLoader.FindDlls(folder);
            var approved = settings.Current.ApprovedPlugins ??= new List<string>();
            var pending = PluginLoader.Unapproved(dlls, approved);
            var rejected = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            if (pending.Count > 0)
            {
                string names = string.Join(Environment.NewLine, pending.Select(p => "• " + Path.GetFileName(p))); // loc:ignore - madde işareti
                var answer = MessageBox.Show(this, Loc.T("msg.eklenti_uyari", names), Loc.T("ui.dis_eklentiler"),
                    MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No);
                if (answer == MessageBoxResult.Yes)
                {
                    foreach (var path in pending)
                    {
                        try { approved.Add(PluginLoader.Fingerprint(path)); }
                        catch { rejected.Add(path); }
                    }
                    settings.Save();
                }
                else
                {
                    rejected.UnionWith(pending);
                }
            }

            var result = PluginLoader.Load(dlls.Where(p => !rejected.Contains(p)));
            int added = 0;
            foreach (var expansion in result.Loaded)
                if (expansionManager.RegisterExternal(expansion)) added++;

            foreach (var error in result.Errors)
                ShowToast(Loc.T("msg.eklenti_yuklenemedi", error));
            if (added > 0)
                ShowToast(Loc.T("msg.eklenti_yuklendi", added));
            else if (dlls.Count == 0)
                ShowToast(Loc.T("msg.eklenti_klasoru_bos", folder));

            RefreshExpansionsList();
        }

        private void ExternalPluginsCheckBox_Click(object sender, RoutedEventArgs e)
        {
            bool enabled = ExternalPluginsCheckBox.IsChecked == true;
            settings.Current.ExternalPluginsEnabled = enabled;
            settings.Save();
            if (enabled)
            {
                LoadExternalPlugins();
            }
            else
            {
                expansionManager.RemoveExternal(gameCore);
                RefreshExpansionsList();
            }
            PlayUiClick();
        }

        private void OpenPluginFolder_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                string folder = PluginLoader.DefaultFolder;
                Directory.CreateDirectory(folder);
                Process.Start(new ProcessStartInfo("explorer.exe", "\"" + folder + "\"") { UseShellExecute = true });
            }
            catch (Exception ex)
            {
                ShowToast(ex.Message);
            }
            PlayUiClick();
        }
    }
}
