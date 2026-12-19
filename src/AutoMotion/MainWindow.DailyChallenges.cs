using System;
using System.Linq;
using AutoMotion.Models;
using AutoMotion.Services;

namespace AutoMotion;

// Günlük görevler: her gün 3 görev, hepsi bitince art arda gün serisine göre ek ödül.
public partial class MainWindow
{
    private DateTime lastDailyCheck = DateTime.MinValue.AddDays(1);

    /// <summary>UpdateUI'dan çağrılır; saniyede bir ilerlemeyi denetler ve paneli yeniler.</summary>
    private void UpdateDailyChallenges()
    {
        var now = DateTime.Now;
        if (now - lastDailyCheck < TimeSpan.FromSeconds(1)) return;
        lastDailyCheck = now;

        var data = gameCore.GameData;
        int reward = DailyChallenges.Update(data, now, out var completed, out bool dayCompleted);
        if (reward > 0)
        {
            gameCore.AddMoney(reward);
            soundEngine.PlayCash();
            if (dayCompleted)
                ShowBannerVehicle(Loc.T("msg.gunluk_tamam", data.DailyStreak, reward));
            else
                ShowToast(Loc.T("msg.gunluk_gorev_bitti", GoalLabel(data, completed[0]), reward));
        }

        if (DailyGoalsTxt == null) return;
        DailyGoalsTxt.Text = string.Join("\n", data.DailyGoals.Select(goal =>
            (goal.Done ? "✓ " : "• ") + GoalLabel(data, goal)));
        DailyStreakTxt.Text = Loc.T("ui.gunluk_seri", DailyChallenges.CurrentStreak(data, now));
    }

    private static string GoalLabel(GameData data, DailyGoal goal)
        => Loc.T("daily." + goal.Kind.ToString().ToLowerInvariant(), (int)DailyChallenges.Progress(data, goal), goal.Target, goal.Reward);
}
