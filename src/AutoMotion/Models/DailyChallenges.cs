using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace AutoMotion.Models
{
    public enum DailyGoalKind { Mileage, Earnings, Wash, Repair, CarMeet }

    /// <summary>Günün görevlerinden biri. İlerleme, gün başındaki sayaç değerine göre ölçülür.</summary>
    public class DailyGoal
    {
        public DailyGoalKind Kind { get; set; }
        public int Target { get; set; }
        public double StartValue { get; set; }
        public int Reward { get; set; }
        public bool Done { get; set; }
    }

    /// <summary>Günlük görevler ve art arda gün serisi (saf mantık, testli).</summary>
    public static class DailyChallenges
    {
        public const int GoalsPerDay = 3;
        public const int StreakBonusPerDay = 100;
        public const int MaxStreakBonusDays = 7;

        private static readonly Dictionary<DailyGoalKind, (int[] Targets, int RewardPerUnit)> Table = new()
        {
            [DailyGoalKind.Mileage] = (new[] { 200, 500, 1000 }, 1),
            [DailyGoalKind.Earnings] = (new[] { 300, 600, 1000 }, 0),
            [DailyGoalKind.Wash] = (new[] { 1, 2, 3 }, 80),
            [DailyGoalKind.Repair] = (new[] { 1, 2 }, 120),
            [DailyGoalKind.CarMeet] = (new[] { 1 }, 200),
        };

        public static string DayKey(DateTime day) => day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

        public static double Read(GameData data, DailyGoalKind kind) => kind switch
        {
            DailyGoalKind.Mileage => data.TotalMileage,
            DailyGoalKind.Earnings => data.TotalEarnings,
            DailyGoalKind.Wash => data.VehiclesWashedClean,
            DailyGoalKind.Repair => data.RepairMinigameSuccessCount,
            DailyGoalKind.CarMeet => data.CarMeetsAttended,
            _ => 0,
        };

        /// <summary>Tarihten türetilen tohumla 3 farklı görev seçer; aynı gün hep aynı görevler çıkar.</summary>
        public static List<DailyGoal> Generate(GameData data, DateTime day)
        {
            var random = new Random(day.Year * 1000 + day.DayOfYear);
            return Table.Keys.OrderBy(_ => random.Next()).Take(GoalsPerDay).Select(kind =>
            {
                var (targets, perUnit) = Table[kind];
                int target = targets[random.Next(targets.Length)];
                return new DailyGoal
                {
                    Kind = kind,
                    Target = target,
                    StartValue = Read(data, kind),
                    Reward = kind == DailyGoalKind.Earnings ? target / 4 : Math.Max(50, target * perUnit),
                };
            }).ToList();
        }

        public static double Progress(GameData data, DailyGoal goal)
            => Math.Clamp(Read(data, goal.Kind) - goal.StartValue, 0, goal.Target);

        /// <summary>Gün değiştiyse görevleri yeniler, biten görevleri işaretler. Kazanılan parayı döndürür;
        /// <paramref name="completedGoals"/> bu çağrıda biten görevlerdir, <paramref name="dayCompleted"/> bugünün
        /// son görevi bu çağrıda bittiyse true olur (seri o anda artar).</summary>
        public static int Update(GameData data, DateTime now, out List<DailyGoal> completedGoals, out bool dayCompleted)
        {
            completedGoals = new List<DailyGoal>();
            dayCompleted = false;
            string today = DayKey(now);
            if (data.DailyDay != today || data.DailyGoals == null || data.DailyGoals.Count == 0)
            {
                data.DailyDay = today;
                data.DailyGoals = Generate(data, now);
            }

            int reward = 0;
            foreach (var goal in data.DailyGoals)
            {
                if (goal.Done || Progress(data, goal) < goal.Target) continue;
                goal.Done = true;
                reward += goal.Reward;
                completedGoals.Add(goal);
            }

            if (completedGoals.Count > 0 && data.DailyGoals.All(g => g.Done) && data.DailyLastCompleted != today)
            {
                data.DailyStreak = data.DailyLastCompleted == DayKey(now.AddDays(-1)) ? data.DailyStreak + 1 : 1;
                data.DailyLastCompleted = today;
                reward += StreakBonusPerDay * Math.Min(data.DailyStreak, MaxStreakBonusDays);
                dayCompleted = true;
            }
            return reward;
        }

        /// <summary>Dün tamamlanmadıysa seri bozulmuştur; gösterim için geçerli seri.</summary>
        public static int CurrentStreak(GameData data, DateTime now)
        {
            string today = DayKey(now), yesterday = DayKey(now.AddDays(-1));
            return data.DailyLastCompleted == today || data.DailyLastCompleted == yesterday ? data.DailyStreak : 0;
        }
    }
}
