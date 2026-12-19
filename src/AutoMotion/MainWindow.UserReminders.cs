using System;
using System.Linq;
using System.Windows;
using AutoMotion.Models;
using AutoMotion.Services;

namespace AutoMotion;

// Kullanıcının kendi hatırlatmaları: saati gelince pankartlı araç mesajı ekrandan geçirir.
public partial class MainWindow
{
    private DateTime lastUserReminderScan = DateTime.MinValue.AddDays(1);

    private void AddReminderBtn_Click(object sender, RoutedEventArgs e)
    {
        string text = ReminderTextBox.Text?.Trim() ?? "";
        if (!ReminderRules.TryParseTime(ReminderTimeBox.Text, out var time) || text.Length == 0)
        {
            ShowToast(Loc.T("msg.hatirlatma_gecersiz"));
            return;
        }
        var reminder = new UserReminder
        {
            Time = $"{time.Hours:00}:{time.Minutes:00}",
            Text = text.Length > 80 ? text[..80] : text,
            Daily = ReminderDailyCheckBox.IsChecked == true,
        };
        // Saati bugün zaten geçtiyse hemen çalmasın, ilk kez yarın (ya da tek seferlikse bir daha) çalsın.
        if (DateTime.Now.TimeOfDay > time) reminder.LastFired = ReminderRules.DayKey(DateTime.Now);
        settings.Current.Reminders.Add(reminder);
        settings.Save();
        ReminderTextBox.Text = "";
        RefreshReminderList();
        PlayUiClick();
    }

    private void DeleteReminderBtn_Click(object sender, RoutedEventArgs e)
    {
        int index = ReminderList.SelectedIndex;
        if (index < 0 || index >= settings.Current.Reminders.Count) return;
        settings.Current.Reminders.RemoveAt(index);
        settings.Save();
        RefreshReminderList();
        PlayUiClick();
    }

    private void RefreshReminderList()
    {
        if (ReminderList == null) return;
        ReminderList.ItemsSource = settings.Current.Reminders
            .Select(r => $"{r.Time}  {r.Text}{(r.Daily ? "  (" + Loc.T("ui.her_gun") + ")" : "")}")
            .ToList();
    }

    /// <summary>Oyun döngüsünden çağrılır; 15 saniyede bir bakar.</summary>
    private void CheckUserReminders()
    {
        var now = DateTime.Now;
        if (now - lastUserReminderScan < TimeSpan.FromSeconds(15)) return;
        lastUserReminderScan = now;

        var reminders = settings.Current.Reminders;
        bool changed = false;
        for (int i = reminders.Count - 1; i >= 0; i--)
        {
            var reminder = reminders[i];
            if (!ReminderRules.IsDue(reminder, now)) continue;
            ShowBannerVehicle(Loc.T("msg.hatirlatma", reminder.Text));
            if (reminder.Daily) reminder.LastFired = ReminderRules.DayKey(now);
            else reminders.RemoveAt(i);
            changed = true;
        }
        if (!changed) return;
        settings.Save();
        RefreshReminderList();
    }
}
