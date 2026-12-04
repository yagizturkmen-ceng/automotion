using System;
using System.Globalization;
using System.Net.Http;
using System.Text.Json;
using System.Threading.Tasks;

namespace AutoMotion.Services
{
    public enum WeatherKind { Clear, Rain, Snow, Fog }

    /// <summary>
    /// Gerçek hava durumu: ücretsiz ve anahtarsız Open-Meteo servisi. Şehir adı önce koordinata
    /// çevrilir (geocoding), sonra anlık WMO hava kodu alınır. Ağ yoksa ya da şehir bulunamazsa
    /// null döner; çağıran taraf mevcut havayı korur.
    /// </summary>
    public static class WeatherService
    {
        private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(8) };

        /// <summary>WMO hava kodunu uygulamanın hava türüne çevirir.</summary>
        public static WeatherKind Classify(int wmoCode) => wmoCode switch
        {
            45 or 48 => WeatherKind.Fog,
            >= 51 and <= 67 => WeatherKind.Rain,
            >= 80 and <= 82 => WeatherKind.Rain,
            >= 95 and <= 99 => WeatherKind.Rain,
            >= 71 and <= 77 => WeatherKind.Snow,
            85 or 86 => WeatherKind.Snow,
            _ => WeatherKind.Clear
        };

        public static async Task<WeatherKind?> FetchAsync(string city)
        {
            if (string.IsNullOrWhiteSpace(city)) return null;
            try
            {
                string geoUrl = "https://geocoding-api.open-meteo.com/v1/search?count=1&language=tr&name=" + Uri.EscapeDataString(city.Trim());
                using var geo = JsonDocument.Parse(await Http.GetStringAsync(geoUrl));
                if (!geo.RootElement.TryGetProperty("results", out var results) || results.GetArrayLength() == 0) return null;
                double lat = results[0].GetProperty("latitude").GetDouble();
                double lon = results[0].GetProperty("longitude").GetDouble();

                string url = string.Format(CultureInfo.InvariantCulture,
                    "https://api.open-meteo.com/v1/forecast?latitude={0}&longitude={1}&current=weather_code", lat, lon);
                using var doc = JsonDocument.Parse(await Http.GetStringAsync(url));
                int code = doc.RootElement.GetProperty("current").GetProperty("weather_code").GetInt32();
                return Classify(code);
            }
            catch
            {
                return null;
            }
        }
    }
}
