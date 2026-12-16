using System;
using System.Net;
using System.Net.Http;
using System.Text.Json;
using System.Threading.Tasks;

namespace AutoMotion.Services
{
    public enum UpdateCheckStatus { UpToDate, NewVersion, Failed }

    public sealed record UpdateCheckResult(UpdateCheckStatus Status, Version Latest, string PageUrl);

    /// <summary>
    /// GitHub Releases üzerinden yeni sürüm denetimi. Anahtarsız, herkese açık API kullanılır;
    /// ağ yoksa ya da yanıt okunamazsa Failed döner, uygulamanın akışını hiçbir zaman bozmaz.
    /// </summary>
    public static class UpdateService
    {
        public const string ReleasesPage = "https://github.com/yagizturkmen-ceng/automotion/releases/latest";
        private const string LatestApi = "https://api.github.com/repos/yagizturkmen-ceng/automotion/releases/latest";

        private static readonly HttpClient Http = CreateClient();

        private static HttpClient CreateClient()
        {
            var client = new HttpClient { Timeout = TimeSpan.FromSeconds(8) };
            client.DefaultRequestHeaders.UserAgent.ParseAdd("AutoMotion");
            client.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
            return client;
        }

        /// <summary>Uygulamanın kendi sürümü (csproj içindeki Version).</summary>
        public static Version CurrentVersion =>
            Normalize(typeof(UpdateService).Assembly.GetName().Version) ?? new Version(1, 0, 0);

        /// <summary>"v1.2.0", "1.2" gibi etiketleri sürüme çevirir; okunamazsa null.</summary>
        public static Version ParseTag(string tag)
        {
            if (string.IsNullOrWhiteSpace(tag)) return null;
            string s = tag.Trim().TrimStart('v', 'V');
            int cut = s.IndexOfAny(new[] { '-', '+', ' ' });
            if (cut >= 0) s = s[..cut];
            if (!s.Contains('.')) s += ".0";
            return Version.TryParse(s, out var v) ? Normalize(v) : null;
        }

        /// <summary>Etiketteki sürüm şimdikinden yeniyse true.</summary>
        public static bool IsNewer(string latestTag, Version current)
        {
            var latest = ParseTag(latestTag);
            return latest != null && current != null && latest > Normalize(current);
        }

        public static async Task<UpdateCheckResult> CheckAsync()
        {
            var current = CurrentVersion;
            try
            {
                using var response = await Http.GetAsync(LatestApi);
                // Henüz yayımlanmış sürüm yoksa GitHub 404 döner: kullanıcı güncel sayılır.
                if (response.StatusCode == HttpStatusCode.NotFound)
                    return new UpdateCheckResult(UpdateCheckStatus.UpToDate, current, ReleasesPage);
                if (!response.IsSuccessStatusCode)
                    return new UpdateCheckResult(UpdateCheckStatus.Failed, null, ReleasesPage);

                using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
                var root = doc.RootElement;
                string tag = root.TryGetProperty("tag_name", out var t) ? t.GetString() : null;
                string page = root.TryGetProperty("html_url", out var u) ? u.GetString() : null;
                if (page == null || !page.StartsWith("https://github.com/", StringComparison.OrdinalIgnoreCase))
                    page = ReleasesPage;

                var latest = ParseTag(tag);
                if (latest == null) return new UpdateCheckResult(UpdateCheckStatus.Failed, null, ReleasesPage);
                return latest > current
                    ? new UpdateCheckResult(UpdateCheckStatus.NewVersion, latest, page)
                    : new UpdateCheckResult(UpdateCheckStatus.UpToDate, current, page);
            }
            catch
            {
                return new UpdateCheckResult(UpdateCheckStatus.Failed, null, ReleasesPage);
            }
        }

        /// <summary>Eksik bileşenleri 0 sayar: 1.2 ile 1.2.0.0 eşit olur.</summary>
        private static Version Normalize(Version v) => v == null ? null
            : new Version(v.Major, Math.Max(v.Minor, 0), Math.Max(v.Build, 0), Math.Max(v.Revision, 0));
    }
}
