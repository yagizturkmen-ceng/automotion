using System;
using System.Collections.Generic;

namespace AutoMotion.Models;

/// <summary>
/// Yazma hızı tepkisi için saf sayaç. Yalnızca tuş vuruşlarının ZAMANINI tutar; hangi tuşa
/// basıldığı hiçbir yerde kaydedilmez. Son 10 saniyedeki vuruşlardan WPM hesaplar.
/// </summary>
public class TypingPulse
{
    public const double FastWpm = 80;
    public static readonly TimeSpan Window = TimeSpan.FromSeconds(10);
    public static readonly TimeSpan Cooldown = TimeSpan.FromSeconds(60);

    private readonly Queue<DateTime> keystrokeTimes = new();
    private DateTime lastAnnounceAt = DateTime.MinValue;

    public void RegisterKeystroke(DateTime now)
    {
        keystrokeTimes.Enqueue(now);
        Trim(now);
    }

    public double CurrentWpm(DateTime now)
    {
        Trim(now);
        return (keystrokeTimes.Count / 5.0) / Window.TotalMinutes;
    }

    /// <summary>Hızlı yazım sürerken ve bekleme süresi dolmuşsa true döner.</summary>
    public bool TryAnnounce(DateTime now)
    {
        if (CurrentWpm(now) < FastWpm) return false;
        if (lastAnnounceAt != DateTime.MinValue && now - lastAnnounceAt < Cooldown) return false;
        lastAnnounceAt = now;
        return true;
    }

    private void Trim(DateTime now)
    {
        while (keystrokeTimes.Count > 0 && now - keystrokeTimes.Peek() > Window)
            keystrokeTimes.Dequeue();
    }
}
