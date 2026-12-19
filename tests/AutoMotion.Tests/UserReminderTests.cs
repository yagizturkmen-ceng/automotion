using System;
using AutoMotion.Models;
using Xunit;

namespace AutoMotion.Tests;

public class UserReminderTests
{
    [Fact]
    public void IsDue_SaatGelinceBirKezCalar()
    {
        var reminder = new UserReminder { Time = "14:30", Text = "Toplantı" };
        var day = new DateTime(2026, 12, 19);
        Assert.False(ReminderRules.IsDue(reminder, day.AddHours(14).AddMinutes(29)));
        Assert.True(ReminderRules.IsDue(reminder, day.AddHours(14).AddMinutes(31)));
        Assert.False(ReminderRules.IsDue(reminder, day.AddHours(16)));
        reminder.LastFired = ReminderRules.DayKey(day);
        Assert.False(ReminderRules.IsDue(reminder, day.AddHours(14).AddMinutes(31)));
        Assert.False(ReminderRules.TryParseTime("25:00", out _));
    }
}
