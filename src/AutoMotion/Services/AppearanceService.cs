using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;
using AutoMotion.Models;

namespace AutoMotion.Services
{
    /// <summary>
    /// <see cref="UiAppearance"/> seçimlerini WPF kaynaklarına uygular.
    ///
    /// Arayüz (Styles.xaml, MainWindow.xaml) renk, köşe, kenarlık ve yazı tipi kaynaklarına
    /// DynamicResource ile bağlıdır. Burada aynı anahtarlar hedef sözlüğün EN ÜST düzeyinde yeniden
    /// tanımlanır; üst düzey tanım birleştirilmiş Styles.xaml'deki varsayılanı gölgeler ve WPF bağlı
    /// tüm öğeleri anında günceller. Uygulama yeniden başlatılmaz.
    /// </summary>
    public static class AppearanceService
    {
        /// <summary>Rol → o rengi kullanan kaynak anahtarları (eski uyumluluk anahtarları dahil).</summary>
        public static readonly IReadOnlyDictionary<string, string[]> RoleKeys = new Dictionary<string, string[]>
        {
            [UiRoles.Accent] = new[] { "BeykentYellowBrush", "AccentBrush" },
            [UiRoles.AccentSoft] = new[] { "UiAccentSoftBrush" },
            [UiRoles.Secondary] = new[] { "BeykentBlueBrush" },
            [UiRoles.Highlight] = new[] { "UiHighlightBrush" },
            [UiRoles.Navy] = new[] { "BeykentNavyBrush", "NavyDeepBrush" },
            [UiRoles.PanelLight] = new[] { "LightBgBrush" },
            [UiRoles.PanelDark] = new[] { "DarkBgBrush", "NavyPanelGradient" },
            [UiRoles.Surface] = new[] { "UiSurfaceBrush" },
            [UiRoles.Outline] = new[] { "TextBlackBrush", "NeonBorderBrush", "WhiteBrush" },
            [UiRoles.Text] = new[] { "UiTextBrush" },
        };

        private static readonly Dictionary<string, string> FontFamilies = new()
        {
            ["segoe"] = "Segoe UI, Segoe UI Emoji",
            ["bahnschrift"] = "Bahnschrift, Segoe UI, Segoe UI Emoji",
            ["consolas"] = "Consolas, Segoe UI Emoji",
            ["verdana"] = "Verdana, Segoe UI Emoji",
            ["georgia"] = "Georgia, Segoe UI Emoji",
        };

        /// <summary>Uygulamanın kendi kaynaklarına uygular (arayüz iş parçacığında çağrılmalı).</summary>
        public static void ApplyToApplication(UiAppearance appearance)
        {
            if (Application.Current?.Resources is ResourceDictionary res)
                Apply(res, appearance);
        }

        public static void Apply(ResourceDictionary target, UiAppearance appearance)
        {
            var a = (appearance ?? new UiAppearance()).Normalized();

            foreach (var role in UiRoles.All)
            {
                if (!UiColor.TryParse(a.ResolveColor(role), out byte alpha, out byte r, out byte g, out byte b)) continue;
                if (UiRoles.IsPanelBackground(role))
                    alpha = (byte)(alpha * a.PanelOpacity / 100);

                var brush = new SolidColorBrush(Color.FromArgb(alpha, r, g, b));
                brush.Freeze();
                foreach (var key in RoleKeys[role])
                    target[key] = brush;
            }

            target["UiCornerRadius"] = new CornerRadius(a.CornerRadius);
            target["UiBorderThin"] = new Thickness(a.BorderWidth);
            target["UiBorderThick"] = new Thickness(a.BorderWidth == 0 ? 0 : a.BorderWidth + 1);

            SetFont(target, "BodyFont", a.BodyFont);
            SetFont(target, "PixelFont", a.HeadingFont);
        }

        private static void SetFont(ResourceDictionary target, string key, string fontId)
        {
            object font = FontFamilies.TryGetValue(fontId, out var family)
                ? new FontFamily(family)
                : FindInMerged(target, key); // "pixel": Styles.xaml'deki gömülü font
            if (font != null) target[key] = font;
        }

        private static object FindInMerged(ResourceDictionary dict, string key)
        {
            foreach (var merged in dict.MergedDictionaries)
            {
                if (merged.Contains(key)) return merged[key];
                if (FindInMerged(merged, key) is object found) return found;
            }
            return null;
        }
    }
}
