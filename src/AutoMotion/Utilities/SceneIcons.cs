using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using AutoMotion.Models;

namespace AutoMotion.Utilities
{
    /// <summary>Sahnedeki küçük işaretler için çizilmiş ikonlar (kalp, konum iğnesi, uyarı,
    /// kargo, bidon, konuşma balonu, duygu rozetleri). Emoji yazı tipine bağlı kalmadan araç
    /// görselleriyle uyumlu, keskin ve gölgeli görünürler. Tüm ikonlar 16x16 birimde tasarlanır.</summary>
    public enum SceneIcon { Heart, Pin, Warning, Cargo, FuelCan, Speech, MoodSad, MoodLowFuel, MoodHurt }

    public static class SceneIcons
    {
        private sealed record Def(Geometry Body, Brush Fill, Geometry Glyph, Brush GlyphBrush, bool GlyphStroked);

        private static readonly Dictionary<SceneIcon, Def> defs = new();
        private static readonly Brush Outline = Frozen(new SolidColorBrush(Color.FromArgb(150, 20, 20, 28)));

        static SceneIcons()
        {
            var white = Frozen(new SolidColorBrush(Colors.White));
            var dark = Frozen(new SolidColorBrush(Color.FromRgb(40, 30, 20)));

            Add(SceneIcon.Heart,
                "M 8,15 C 8,15 0.5,10 0.5,5 C 0.5,2.2 2.6,0.8 4.7,0.8 C 6.2,0.8 7.4,1.8 8,3 C 8.6,1.8 9.8,0.8 11.3,0.8 C 13.4,0.8 15.5,2.2 15.5,5 C 15.5,10 8,15 8,15 Z",
                Vertical(Color.FromRgb(255, 120, 160), Color.FromRgb(220, 30, 80)),
                "M 3.5,4.6 C 3.7,3.4 4.6,2.8 5.4,2.8", white, true);
            Add(SceneIcon.Pin,
                "M 8,0.5 C 4.1,0.5 1.5,3.4 1.5,6.8 C 1.5,11 8,15.5 8,15.5 C 8,15.5 14.5,11 14.5,6.8 C 14.5,3.4 11.9,0.5 8,0.5 Z",
                Vertical(Color.FromRgb(255, 95, 80), Color.FromRgb(200, 30, 30)),
                "M 8,4.4 A 2.4,2.4 0 1 1 7.99,4.4 Z", white, false);
            Add(SceneIcon.Warning,
                "M 8,1 C 8.6,1 9,1.3 9.3,1.8 L 15.3,13 C 15.8,14 15.2,15 14,15 L 2,15 C 0.8,15 0.2,14 0.7,13 L 6.7,1.8 C 7,1.3 7.4,1 8,1 Z",
                Vertical(Color.FromRgb(255, 214, 90), Color.FromRgb(240, 160, 20)),
                "M 8,5.5 L 8,9.8 M 8,12.3 L 8,12.4", dark, true);
            Add(SceneIcon.Cargo,
                "M 1,4.5 L 8,1.5 L 15,4.5 L 15,12.5 L 8,15.5 L 1,12.5 Z",
                Vertical(Color.FromRgb(222, 170, 110), Color.FromRgb(170, 115, 60)),
                "M 1,4.5 L 8,7.5 L 15,4.5 M 8,7.5 L 8,15.5 M 4.5,3 L 11.5,6", Frozen(new SolidColorBrush(Color.FromRgb(120, 78, 40))), true);
            Add(SceneIcon.FuelCan,
                "M 4,3 L 11,3 L 14.5,6.5 L 14.5,14 C 14.5,14.6 14.1,15 13.5,15 L 3,15 C 2.4,15 2,14.6 2,14 L 2,5 C 2,3.9 2.9,3 4,3 Z M 4.5,0.8 L 9,0.8 L 9,3 L 4.5,3 Z",
                Vertical(Color.FromRgb(240, 70, 60), Color.FromRgb(170, 25, 25)),
                "M 5,7.5 L 11.5,13 M 11.5,7.5 L 5,13", Frozen(new SolidColorBrush(Color.FromArgb(170, 90, 10, 10))), true);
            Add(SceneIcon.Speech,
                "M 2.5,1 L 13.5,1 C 14.6,1 15.5,1.9 15.5,3 L 15.5,9.5 C 15.5,10.6 14.6,11.5 13.5,11.5 L 7,11.5 L 3.5,15 L 3.5,11.5 L 2.5,11.5 C 1.4,11.5 0.5,10.6 0.5,9.5 L 0.5,3 C 0.5,1.9 1.4,1 2.5,1 Z",
                Vertical(Colors.White, Color.FromRgb(225, 230, 240)),
                "M 4.6,6.3 L 4.7,6.3 M 8,6.3 L 8.1,6.3 M 11.4,6.3 L 11.5,6.3", Frozen(new SolidColorBrush(Color.FromRgb(70, 80, 100))), true);

            const string disc = "M 8,0.5 A 7.5,7.5 0 1 1 7.99,0.5 Z";
            Add(SceneIcon.MoodSad, disc, Vertical(Color.FromRgb(120, 170, 255), Color.FromRgb(50, 100, 220)),
                "M 5.3,6 L 5.3,6.1 M 10.7,6 L 10.7,6.1 M 4.8,11.5 Q 8,8.5 11.2,11.5", white, true);
            Add(SceneIcon.MoodLowFuel, disc, Vertical(Color.FromRgb(255, 190, 80), Color.FromRgb(225, 120, 20)),
                "M 8,3.5 C 8,3.5 4.8,7.6 4.8,9.6 A 3.2,3.2 0 0 0 11.2,9.6 C 11.2,7.6 8,3.5 8,3.5 Z", white, false);
            Add(SceneIcon.MoodHurt, disc, Vertical(Color.FromRgb(255, 110, 110), Color.FromRgb(200, 30, 40)),
                "M 6.6,3.8 L 9.4,3.8 L 9.4,6.6 L 12.2,6.6 L 12.2,9.4 L 9.4,9.4 L 9.4,12.2 L 6.6,12.2 L 6.6,9.4 L 3.8,9.4 L 3.8,6.6 L 6.6,6.6 Z", white, false);
        }

        public static SceneIcon? ForMood(MoodState mood) => mood switch
        {
            MoodState.Sad => SceneIcon.MoodSad,
            MoodState.LowFuel => SceneIcon.MoodLowFuel,
            MoodState.Hurt => SceneIcon.MoodHurt,
            _ => null
        };

        /// <summary>Kapsayıcıyı istenen ikona çevirir (içerik yalnızca ikon değişince yeniden kurulur)
        /// ve <paramref name="size"/> piksele ölçekler. Sol üst köşe Canvas konumudur.</summary>
        public static Canvas Apply(Canvas host, SceneIcon icon, double size)
        {
            if (host.Tag is not SceneIcon current || current != icon)
            {
                host.Children.Clear();
                var d = defs[icon];
                host.Children.Add(new Path { Data = d.Body, Fill = d.Fill, Stroke = Outline, StrokeThickness = 0.8 });
                var glyph = new Path { Data = d.Glyph };
                if (d.GlyphStroked)
                {
                    glyph.Stroke = d.GlyphBrush;
                    glyph.StrokeThickness = 1.7;
                    glyph.StrokeStartLineCap = PenLineCap.Round;
                    glyph.StrokeEndLineCap = PenLineCap.Round;
                    glyph.StrokeLineJoin = PenLineJoin.Round;
                }
                else glyph.Fill = d.GlyphBrush;
                host.Children.Add(glyph);
                host.Width = 16;
                host.Height = 16;
                host.IsHitTestVisible = false;
                host.Tag = icon;
            }
            double k = size / 16.0;
            if (host.LayoutTransform is ScaleTransform st) { st.ScaleX = k; st.ScaleY = k; }
            else host.LayoutTransform = new ScaleTransform(k, k);
            return host;
        }

        private static void Add(SceneIcon icon, string body, Brush fill, string glyph, Brush glyphBrush, bool stroked)
        {
            var b = Geometry.Parse(body); b.Freeze();
            var g = Geometry.Parse(glyph); g.Freeze();
            defs[icon] = new Def(b, fill, g, glyphBrush, stroked);
        }

        private static Brush Vertical(Color top, Color bottom) =>
            Frozen(new LinearGradientBrush(top, bottom, new Point(0, 0), new Point(0, 1)));

        private static Brush Frozen(Brush b) { b.Freeze(); return b; }
    }
}
