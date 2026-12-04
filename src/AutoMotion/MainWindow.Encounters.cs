using System;
using System.Collections.Generic;
using System.Linq;
using AutoMotion.Models;
using AutoMotion.Services;

namespace AutoMotion;

public partial class MainWindow
{
    private readonly Dictionary<(Vehicle, Vehicle), DateTime> encounterGreetedAt = new();
    private DateTime lastEncounterToastUtc = DateTime.MinValue;

    /// <summary>Yakın duran iki zemin aracı birbirine selam verir: ikisi de zıplar, balon bir kez çıkar.</summary>
    private void UpdatePetEncounters()
    {
        var now = DateTime.UtcNow;
        var ground = gameCore.AutoMotions
            .Where(v => !v.IsDragged && !v.IsFlying && !v.IsDriven && v.EdgeSide == 0)
            .ToList();

        if (encounterGreetedAt.Count > 200) encounterGreetedAt.Clear();

        for (int i = 0; i < ground.Count; i++)
        {
            for (int j = i + 1; j < ground.Count; j++)
            {
                var a = ground[i];
                var b = ground[j];
                if (!PetEncounterRules.IsClose(a.X, a.Y, b.X, b.Y, a.Width, b.Width)) continue;

                var key = (a, b);
                DateTime last = encounterGreetedAt.TryGetValue(key, out var t) ? t : DateTime.MinValue;
                if (!PetEncounterRules.CanGreet(last, now, PetEncounterRules.GreetCooldown)) continue;

                encounterGreetedAt[key] = now;
                a.VelocityY -= 2.0;
                b.VelocityY -= 2.0;

                if (PetEncounterRules.CanGreet(lastEncounterToastUtc, now, PetEncounterRules.BubbleCooldown))
                {
                    lastEncounterToastUtc = now;
                    ShowToast(Loc.T("pet.encounter"));
                }
            }
        }
    }
}
