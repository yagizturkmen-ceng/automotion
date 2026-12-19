namespace AutoMotion.Models
{
    /// <summary>Çalan şarkı bilgisinin biçimi ve "yeni şarkı mı" kararı (saf mantık, testli).</summary>
    public static class NowPlayingRules
    {
        public const int MaxLength = 60;

        /// <summary>"Sanatçı - Şarkı"; sanatçı yoksa yalnızca şarkı adı; ikisi de yoksa boş.</summary>
        public static string Format(string artist, string title)
        {
            artist = (artist ?? "").Trim();
            title = (title ?? "").Trim();
            if (title.Length == 0) return "";
            string text = artist.Length > 0 ? $"{artist} - {title}" : title;
            return text.Length > MaxLength ? text[..(MaxLength - 1)] + "…" : text;
        }

        public static bool IsNewSong(string previous, string current)
            => !string.IsNullOrEmpty(current) && current != previous;
    }
}
