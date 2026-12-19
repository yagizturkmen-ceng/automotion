using System;
using System.Linq;
using AutoMotion.Models;
using Xunit;

namespace AutoMotion.Tests;

public class DailyChallengesTests
{
    [Fact]
    public void Update_GorevlerBitinceOdulVeSeriArtar()
    {
        var data = new GameData { DailyStreak = 2, DailyLastCompleted = "2026-12-18" };
        var day = new DateTime(2026, 12, 19, 10, 0, 0);
        Assert.Equal(0, DailyChallenges.Update(data, day, out _, out _));
        Assert.Equal(3, data.DailyGoals.Select(g => g.Kind).Distinct().Count());

        foreach (var goal in data.DailyGoals) goal.StartValue -= goal.Target;
        int reward = DailyChallenges.Update(data, day, out var completed, out bool dayCompleted);

        Assert.Equal(3, completed.Count);
        Assert.True(dayCompleted);
        Assert.Equal(3, data.DailyStreak);
        Assert.Equal(data.DailyGoals.Sum(g => g.Reward) + 3 * DailyChallenges.StreakBonusPerDay, reward);
        Assert.Equal(0, DailyChallenges.CurrentStreak(data, day.AddDays(2)));
    }
}
