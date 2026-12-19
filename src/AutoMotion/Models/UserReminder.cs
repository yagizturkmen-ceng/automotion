using System;
using System.Globalization;

namespace AutoMotion.Models
{
    /// <summary>Kullanıcının yazdığı bir hatırlatma: saat ("HH:mm"), mesaj ve her gün tekrar edip etmediği.</summary>
    public class UserReminder
    {
        public string Time { get; set; } = "09:00";
        public string Text { get; set; } = "";
        public bool Daily { get; set; } = true;

        /// <summary>Son çalındığı gün ("yyyy-MM-dd"); aynı gün ikinci kez çalmasın diye.</summary>
        public string LastFired { get; set; } = "";
    }

    /// <summary>Hatırlatma zamanlaması (saf mantık, testli).</summary>
    public static class ReminderRules
    {
        /// <summary>Uygulama saat geldiğinde kapalıysa, açıldığında en fazla bu kadar geç çalar.</summary>
        public static readonly TimeSpan Grace = TimeSpan.FromMinutes(60);

        public static bool TryParseTime(string text, out TimeSpan time)
        {
            time = default;
            if (!TimeSpan.TryParseExact((text ?? "").Trim(), new[] { @"h\:mm", @"hh\:mm" }, CultureInfo.InvariantCulture, out var parsed))
                return false;
            if (parsed < TimeSpan.Zero || parsed >= TimeSpan.FromDays(1)) return false;
            time = parsed;
            return true;
        }

        /// <summary>Saati geçmiş, gecikme payı içinde ve bugün henüz çalmamışsa true.</summary>
        public static bool IsDue(UserReminder reminder, DateTime now)
        {
            if (reminder == null || !TryParseTime(reminder.Time, out var time)) return false;
            if (reminder.LastFired == DayKey(now)) return false;
            var due = now.Date + time;
            return now >= due && now - due <= Grace;
        }

        public static string DayKey(DateTime now) => now.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
    }
}
