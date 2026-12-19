using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace AutoMotion.Models;

/// <summary>
/// Arayüz renk rolleri. Her rol arayüzde belli bir işi yapan rengi temsil eder; hazır paletler ve
/// kullanıcının tek tek seçtiği renkler bu rollere atanır (bkz. Services/AppearanceService.cs).
/// </summary>
public static class UiRoles
{
    public const string Accent = "Accent";
    public const string AccentSoft = "AccentSoft";
    public const string Secondary = "Secondary";
    public const string Highlight = "Highlight";
    public const string Navy = "Navy";
    public const string PanelLight = "PanelLight";
    public const string PanelDark = "PanelDark";
    public const string Surface = "Surface";
    public const string Outline = "Outline";
    public const string Text = "Text";

    /// <summary>Paletlerdeki renklerin sırası bu dizinin sırasıdır.</summary>
    public static readonly IReadOnlyList<string> All = new[]
    {
        Accent, AccentSoft, Secondary, Highlight, Navy, PanelLight, PanelDark, Surface, Outline, Text,
    };

    /// <summary>Panel saydamlığı ayarından etkilenen (panel zemini olarak kullanılan) roller.</summary>
    public static bool IsPanelBackground(string role) => role is PanelDark or Surface or Navy;
}

/// <summary>Hazır renk paleti: kimlik, dil anahtarı ve <see cref="UiRoles.All"/> sırasıyla renkler.</summary>
public sealed class UiPalettePreset
{
    public string Id { get; }
    public string NameKey => "ui.palet." + Id;
    public IReadOnlyList<string> Colors { get; }

    public UiPalettePreset(string id, params string[] colors)
    {
        if (colors.Length != UiRoles.All.Count) throw new ArgumentException("color count must match role count", nameof(colors));
        Id = id;
        Colors = colors;
    }

    public string ColorOf(string role)
    {
        for (int i = 0; i < UiRoles.All.Count; i++)
            if (UiRoles.All[i] == role) return Colors[i];
        return null;
    }
}

/// <summary>Hazır paletler. İlk palet ("default") uygulamanın özgün renkleridir.</summary>
public static class UiPalettes
{
    public const string DefaultId = "default";

    //                                         Vurgu      Yumuşak    İkincil    Parlak     Lacivert   Açık zemin Koyu zemin Yüzey      Kenarlık   Yazı
    public static readonly IReadOnlyList<UiPalettePreset> Presets = new[]
    {
        new UiPalettePreset(DefaultId,  "#FBCA1F", "#FFE66D", "#1ABCAA", "#3DA9FC", "#001F5B", "#FFFFCC", "#15202B", "#0A1626", "#000000", "#C9D6E8"),
        new UiPalettePreset("midnight", "#7AA2F7", "#BB9AF7", "#2AC3DE", "#7DCFFF", "#24283B", "#E1E6FA", "#1A1B26", "#16161E", "#000000", "#C0CAF5"),
        new UiPalettePreset("forest",   "#8BC34A", "#C5E1A5", "#26A69A", "#4DD0E1", "#1B3B2A", "#E8F5E9", "#14241B", "#0C1A12", "#000000", "#CFE8D5"),
        new UiPalettePreset("sunset",   "#FF8C42", "#FFD166", "#EF476F", "#FF6B9A", "#3D1A3A", "#FFF1E0", "#2A1424", "#1C0D18", "#000000", "#F2D7E0"),
        new UiPalettePreset("ocean",    "#00B4D8", "#90E0EF", "#0077B6", "#48CAE4", "#03045E", "#CAF0F8", "#0B1E33", "#061425", "#000000", "#CDE7F0"),
        new UiPalettePreset("neon",     "#FF00E5", "#FF8BF4", "#39FF14", "#00E5FF", "#2B0A4A", "#F5E6FF", "#1A0B2E", "#10061E", "#000000", "#E6D4FF"),
        new UiPalettePreset("cherry",   "#FF5C8A", "#FFB3C6", "#C9184A", "#FF8FAB", "#590D22", "#FFF0F3", "#2B0F17", "#1D0A10", "#000000", "#F6D5DE"),
        new UiPalettePreset("desert",   "#E9C46A", "#F4E3B1", "#E76F51", "#F4A261", "#264653", "#FFF8E7", "#2B2118", "#1E1710", "#000000", "#EADBC8"),
        new UiPalettePreset("terminal", "#33FF66", "#A8FFB8", "#00CC88", "#66FFCC", "#003311", "#E6FFE9", "#0A1A0F", "#050F08", "#000000", "#B8F5C6"),
        new UiPalettePreset("ice",      "#A0E7FF", "#E0F7FF", "#5FA8D3", "#8ED1FC", "#1B3A5C", "#F7FCFF", "#15253A", "#0E1A2B", "#000000", "#D9ECF7"),
        new UiPalettePreset("mono",     "#E0E0E0", "#BDBDBD", "#9E9E9E", "#FFFFFF", "#303030", "#F5F5F5", "#1E1E1E", "#121212", "#000000", "#D6D6D6"),
        new UiPalettePreset("contrast", "#FFFF00", "#FFFF66", "#00FFFF", "#00FF00", "#000080", "#FFFFFF", "#000000", "#000000", "#000000", "#FFFFFF"),
    };

    public static UiPalettePreset Find(string id)
        => Presets.FirstOrDefault(p => string.Equals(p.Id, id, StringComparison.OrdinalIgnoreCase)) ?? Presets[0];
}

/// <summary>"#RRGGBB" / "#AARRGGBB" renk metinlerini çözer ve üretir (WPF'ten bağımsız).</summary>
public static class UiColor
{
    public static bool TryParse(string text, out byte a, out byte r, out byte g, out byte b)
    {
        a = 255; r = g = b = 0;
        if (string.IsNullOrWhiteSpace(text)) return false;
        string s = text.Trim();
        if (s.StartsWith('#')) s = s.Substring(1);
        if (s.Length == 3) s = string.Concat(s.Select(c => new string(c, 2)));
        if (s.Length != 6 && s.Length != 8) return false;
        if (!uint.TryParse(s, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out uint v)) return false;
        if (s.Length == 8) a = (byte)(v >> 24);
        r = (byte)(v >> 16); g = (byte)(v >> 8); b = (byte)v;
        return true;
    }

    public static string ToHex(byte r, byte g, byte b) => $"#{r:X2}{g:X2}{b:X2}";

    /// <summary>Geçerli rengi "#RRGGBB" biçimine getirir (saydamlık kanalı atılır); geçersizse null.</summary>
    public static string Normalize(string text)
        => TryParse(text, out _, out byte r, out byte g, out byte b) ? ToHex(r, g, b) : null;
}

/// <summary>
/// Kullanıcının arayüz görünümü seçimleri (settings.json içinde saklanır). Varsayılan değerler
/// uygulamanın özgün görünümünü verir; bu yüzden ayarı hiç açmamış kullanıcı için hiçbir şey değişmez.
/// </summary>
public class UiAppearance
{
    public const int MaxCornerRadius = 16;
    public const int MaxBorderWidth = 4;
    public const int MinPanelOpacity = 40;

    /// <summary>Seçilebilir yazı tipleri (kimlik → yazı tipi ailesi; "pixel" gömülü piksel fonttur).</summary>
    public static readonly IReadOnlyList<string> FontIds = new[] { "pixel", "segoe", "bahnschrift", "consolas", "verdana", "georgia" };

    public string PaletteId { get; set; } = UiPalettes.DefaultId;

    /// <summary>Rol → kullanıcının seçtiği renk. Burada olmayan roller paletten gelir.</summary>
    public Dictionary<string, string> CustomColors { get; set; } = new();

    public int CornerRadius { get; set; }
    public int BorderWidth { get; set; } = 2;
    /// <summary>Panel zeminlerinin örtücülüğü (yüzde).</summary>
    public int PanelOpacity { get; set; } = 100;
    public string BodyFont { get; set; } = "pixel";
    public string HeadingFont { get; set; } = "pixel";

    /// <summary>Elle bozulmuş/eski ayar dosyasına karşı tüm değerleri geçerli aralığa çeker.</summary>
    public UiAppearance Normalized()
    {
        var n = new UiAppearance
        {
            PaletteId = UiPalettes.Find(PaletteId).Id,
            CornerRadius = Math.Clamp(CornerRadius, 0, MaxCornerRadius),
            BorderWidth = Math.Clamp(BorderWidth, 0, MaxBorderWidth),
            PanelOpacity = Math.Clamp(PanelOpacity, MinPanelOpacity, 100),
            BodyFont = FontIds.Contains(BodyFont) ? BodyFont : "pixel",
            HeadingFont = FontIds.Contains(HeadingFont) ? HeadingFont : "pixel",
        };
        if (CustomColors != null)
            foreach (var kv in CustomColors)
                if (UiRoles.All.Contains(kv.Key) && UiColor.Normalize(kv.Value) is string hex)
                    n.CustomColors[kv.Key] = hex;
        return n;
    }

    public UiAppearance Clone() => Normalized();

    /// <summary>Rolün son rengi: kullanıcı seçimi varsa o, yoksa paletin rengi.</summary>
    public string ResolveColor(string role)
    {
        if (CustomColors != null && CustomColors.TryGetValue(role, out var c) && UiColor.Normalize(c) is string hex)
            return hex;
        return UiPalettes.Find(PaletteId).ColorOf(role) ?? "#000000";
    }

    /// <summary>
    /// Görünümü tek satırlık paylaşım koduna çevirir (ör. bir arkadaşa göndermek için):
    /// "AM1;p=ocean;r=4;b=2;o=90;bf=pixel;hf=pixel;Accent=FF8800".
    /// </summary>
    public string ToShareCode()
    {
        var n = Normalized();
        var sb = new StringBuilder("AM1");
        sb.Append(";p=").Append(n.PaletteId)
          .Append(";r=").Append(n.CornerRadius.ToString(CultureInfo.InvariantCulture))
          .Append(";b=").Append(n.BorderWidth.ToString(CultureInfo.InvariantCulture))
          .Append(";o=").Append(n.PanelOpacity.ToString(CultureInfo.InvariantCulture))
          .Append(";bf=").Append(n.BodyFont)
          .Append(";hf=").Append(n.HeadingFont);
        foreach (var role in UiRoles.All)
            if (n.CustomColors.TryGetValue(role, out var hex))
                sb.Append(';').Append(role).Append('=').Append(hex.TrimStart('#'));
        return sb.ToString();
    }

    public static bool TryParseShareCode(string code, out UiAppearance appearance)
    {
        appearance = null;
        if (string.IsNullOrWhiteSpace(code)) return false;
        var parts = code.Trim().Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (parts.Length == 0 || parts[0] != "AM1") return false;

        var a = new UiAppearance();
        foreach (var part in parts.Skip(1))
        {
            int eq = part.IndexOf('=');
            if (eq <= 0) continue;
            string key = part.Substring(0, eq), value = part.Substring(eq + 1);
            int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int num);
            switch (key)
            {
                case "p": a.PaletteId = value; break;
                case "r": a.CornerRadius = num; break;
                case "b": a.BorderWidth = num; break;
                case "o": a.PanelOpacity = num; break;
                case "bf": a.BodyFont = value; break;
                case "hf": a.HeadingFont = value; break;
                default:
                    if (UiRoles.All.Contains(key)) a.CustomColors[key] = "#" + value;
                    break;
            }
        }
        appearance = a.Normalized();
        return true;
    }
}
