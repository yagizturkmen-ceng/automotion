using System;
using System.Windows;
using System.Windows.Threading;
using AutoMotion.Models;
using AutoMotion.Services;
using AutoMotion.Utilities;
using Windows.Media.Control;

namespace AutoMotion;

// Çalan şarkı: Windows medya oturumundan (Spotify, tarayıcı, Medya Oynatıcı...) şarkı değişince
// pankartlı araç şarkının adını ekrandan geçirir.
public partial class MainWindow
{
    private GlobalSystemMediaTransportControlsSessionManager mediaManager;
    private DispatcherTimer nowPlayingTimer;
    private string lastNowPlaying = "";
    private bool nowPlayingPrimed;
    private bool nowPlayingBusy;
    private bool nowPlayingUnavailable;

    private void NowPlayingCheckBox_Click(object sender, RoutedEventArgs e)
    {
        SetNowPlayingEnabled(NowPlayingCheckBox.IsChecked == true);
        settings.Current.ShowNowPlaying = NowPlayingCheckBox.IsChecked == true;
        settings.Save();
        PlayUiClick();
    }

    private void SetNowPlayingEnabled(bool enabled)
    {
        if (NowPlayingCheckBox != null) NowPlayingCheckBox.IsChecked = enabled;
        if (!enabled)
        {
            nowPlayingTimer?.Stop();
            return;
        }
        if (nowPlayingUnavailable) return;
        if (nowPlayingTimer == null)
        {
            nowPlayingTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };
            nowPlayingTimer.Tick += NowPlayingTimer_Tick;
        }
        // Açılışta zaten çalan şarkı için pankart çıkmasın; yalnızca sonraki değişiklikler gösterilir.
        nowPlayingPrimed = false;
        nowPlayingTimer.Start();
    }

    private async void NowPlayingTimer_Tick(object sender, EventArgs e)
    {
        if (nowPlayingBusy) return;
        nowPlayingBusy = true;
        try
        {
            mediaManager ??= await GlobalSystemMediaTransportControlsSessionManager.RequestAsync();
            var session = mediaManager?.GetCurrentSession();
            string current = "";
            if (session != null && session.GetPlaybackInfo()?.PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing)
            {
                var properties = await session.TryGetMediaPropertiesAsync();
                current = NowPlayingRules.Format(properties?.Artist, properties?.Title);
            }

            if (!nowPlayingPrimed)
            {
                nowPlayingPrimed = true;
                lastNowPlaying = current;
            }
            else if (NowPlayingRules.IsNewSong(lastNowPlaying, current))
            {
                lastNowPlaying = current;
                ShowBannerVehicle(Loc.T("msg.calan_sarki", current));
            }
        }
        catch (Exception caught)
        {
            // Medya oturumu API'si bu sistemde yoksa ya da erişim reddedildiyse bu oturum için kapat.
            nowPlayingUnavailable = true;
            nowPlayingTimer?.Stop();
            ErrorLog.Write(caught, "NowPlaying");
        }
        finally
        {
            nowPlayingBusy = false;
        }
    }
}
