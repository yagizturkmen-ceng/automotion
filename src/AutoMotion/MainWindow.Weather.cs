using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using System.Windows.Threading;
using AutoMotion.Services;

namespace AutoMotion
{
    // Gerçek hava durumu (Open-Meteo) ve sis katmanı.
    public partial class MainWindow
    {
        private DispatcherTimer weatherTimer;
        private bool realWeatherEnabled;
        private string weatherCity = "";
        private bool isFoggy;
        private Rectangle fogOverlay;

        private void InitRealWeather(bool enabled, string city)
        {
            realWeatherEnabled = enabled;
            weatherCity = city ?? "";
            if (RealWeatherCheckBox != null) RealWeatherCheckBox.IsChecked = enabled;
            if (WeatherCityBox != null) WeatherCityBox.Text = weatherCity;
            weatherTimer ??= new DispatcherTimer { Interval = TimeSpan.FromMinutes(15) };
            weatherTimer.Tick -= WeatherTimer_Tick;
            weatherTimer.Tick += WeatherTimer_Tick;
            if (enabled) { weatherTimer.Start(); _ = RefreshWeatherAsync(); }
            else weatherTimer.Stop();
        }

        private void WeatherTimer_Tick(object sender, EventArgs e) => _ = RefreshWeatherAsync();

        private async System.Threading.Tasks.Task RefreshWeatherAsync()
        {
            if (!realWeatherEnabled) return;
            var kind = await WeatherService.FetchAsync(weatherCity);
            // İstek sürerken gerçek hava kapatıldıysa sonucu uygulama: yoksa kapatılan efekt geri gelir
            // ve zamanlayıcı durduğu için oturum boyunca kalırdı.
            if (!realWeatherEnabled) return;
            if (kind is WeatherKind k) ApplyWeather(k);
        }

        private void ApplyWeather(WeatherKind kind)
        {
            isRaining = kind == WeatherKind.Rain;
            isSnowing = kind == WeatherKind.Snow;
            if (!isRaining) rainDrops.Clear();
            if (!isSnowing) snowFlakes.Clear();
            SetFog(kind == WeatherKind.Fog);
        }

        private void SetFog(bool on)
        {
            if (on == isFoggy && fogOverlay != null) return;
            isFoggy = on;
            if (fogOverlay == null)
            {
                fogOverlay = new Rectangle
                {
                    IsHitTestVisible = false,
                    Opacity = 0,
                    Fill = new LinearGradientBrush(
                        new GradientStopCollection
                        {
                            new GradientStop(Color.FromArgb(0, 220, 225, 232), 0.0),
                            new GradientStop(Color.FromArgb(150, 220, 225, 232), 0.75),
                            new GradientStop(Color.FromArgb(190, 220, 225, 232), 1.0)
                        }, 90)
                };
                Panel.SetZIndex(fogOverlay, 8000);
                RenderCanvas.Children.Add(fogOverlay);
                RenderCanvas.SizeChanged += (_, _) => SizeFog();
            }
            SizeFog();
            fogOverlay.BeginAnimation(OpacityProperty, new DoubleAnimation(on ? 0.55 : 0, TimeSpan.FromSeconds(3)));
        }

        private void SizeFog()
        {
            if (fogOverlay == null) return;
            fogOverlay.Width = RenderCanvas.ActualWidth;
            fogOverlay.Height = RenderCanvas.ActualHeight * 0.45;
            Canvas.SetTop(fogOverlay, RenderCanvas.ActualHeight * 0.55);
        }

        private void RealWeatherCheckBox_Click(object sender, RoutedEventArgs e)
        {
            settings.Current.RealWeather = RealWeatherCheckBox.IsChecked == true;
            settings.Current.WeatherCity = WeatherCityBox.Text?.Trim() ?? "";
            settings.Save();
            InitRealWeather(settings.Current.RealWeather, settings.Current.WeatherCity);
            if (!settings.Current.RealWeather) SetFog(false);
            PlayUiClick();
        }

        private void WeatherCityBox_LostFocus(object sender, RoutedEventArgs e)
        {
            string city = WeatherCityBox.Text?.Trim() ?? "";
            if (city == settings.Current.WeatherCity) return;
            settings.Current.WeatherCity = city;
            settings.Save();
            InitRealWeather(realWeatherEnabled, city);
        }
    }
}
