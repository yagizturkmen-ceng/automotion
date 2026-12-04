using System;
using AutoMotion.Models;
using Xunit;

namespace AutoMotion.Tests;

/// <summary>Pet-pet selamlaşma kuralları: yakınlık ve bekleme süresi.</summary>
public class PetEncounterRulesTests
{
    [Fact]
    public void Vehicles_next_to_each_other_are_close_far_ones_are_not()
    {
        Assert.True(PetEncounterRules.IsClose(100, 500, 180, 505, 60, 60));
        Assert.False(PetEncounterRules.IsClose(100, 500, 400, 500, 60, 60));
        Assert.False(PetEncounterRules.IsClose(100, 500, 110, 600, 60, 60));
    }

    [Fact]
    public void Greeting_respects_cooldown()
    {
        var first = new DateTime(2026, 12, 4, 12, 0, 0, DateTimeKind.Utc);
        Assert.True(PetEncounterRules.CanGreet(DateTime.MinValue, first, PetEncounterRules.GreetCooldown));
        Assert.False(PetEncounterRules.CanGreet(first, first.AddSeconds(10), PetEncounterRules.GreetCooldown));
        Assert.True(PetEncounterRules.CanGreet(first, first.AddSeconds(31), PetEncounterRules.GreetCooldown));
    }
}
