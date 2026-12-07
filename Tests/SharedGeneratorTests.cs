using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using UnitRosterGenerator;
using Xunit;

namespace UnitRosterGenerator.Tests;

public class SharedGeneratorTests
{
    [Fact]
    public void UnitLimits_CountSquadsNotModels_AndStopAtExhaustion()
    {
        var unit = new UnitRosterGenerator.Unit
        {
            Name = "Squad", ModelCosts = new Dictionary<int, int> { [5] = 100, [10] = 200 },
            Experience = new List<ExperienceLevelData> { new() { Level = "Regular" } }
        };
        var counts = new Dictionary<string, BigInteger> { ["Squad"] = 2 };
        var roster = RandomRosterBuilder.BuildRandomRoster(new() { unit }, new(), 2000,
            limits: new UnitsLimits(System.Array.Empty<UnitLimit>()), unitCounts: counts);
        Assert.Equal(2, roster.UnitConfigurations.Count);
        Assert.All(roster.UnitConfigurations, c => Assert.Contains(c.ModelCount, new[] { 5, 10 }));
        Assert.Equal(roster.UnitConfigurations.Sum(c => c.ModelCount == 5 ? 100 : 200), roster.CalculateTotalCost());
        Assert.Equal(new BigInteger(2), counts["Squad"]);
    }

    [Fact]
    public void ZeroAndVariantLimits_AreAppliedPerVariant()
    {
        var unit = new UnitRosterGenerator.Unit
        {
            Name = "Team", MinModels = 1, MaxModels = 1,
            Experience = new List<ExperienceLevelData> { new() { Level = "Regular", BaseCost = 25 } },
            Variants = new List<UnitVariant> { new() { Name = "A" }, new() { Name = "B" } }
        };
        var roster = RandomRosterBuilder.BuildRandomRoster(new() { unit }, new(), 2000,
            limits: new UnitsLimits(System.Array.Empty<UnitLimit>()),
            unitCounts: new Dictionary<string, BigInteger> { ["Team (A)"] = 0, ["Team (B)"] = 3 });
        Assert.Equal(3, roster.UnitConfigurations.Count);
        Assert.All(roster.UnitConfigurations, c => Assert.Equal("Team (B)", c.DisplayName));
        Assert.Equal(75, roster.CalculateTotalCost());
    }

    [Fact]
    public void AttachedUnits_DoNotExceedAvailability()
    {
        var leader = new UnitRosterGenerator.Unit
        {
            Name = "Leader", MinModels = 1, MaxModels = 1, Lead = new() { "Squad" },
            Experience = new() { new() { Level = "Regular", BaseCost = 25 } }
        };
        var squad = new UnitRosterGenerator.Unit
        {
            Name = "Squad", MinModels = 5, MaxModels = 5,
            Experience = new() { new() { Level = "Regular", BaseCost = 100 } }
        };
        var roster = RandomRosterBuilder.BuildRandomRoster(new() { leader, squad }, new(), 2000,
            limits: new UnitsLimits(System.Array.Empty<UnitLimit>()),
            unitCounts: new Dictionary<string, BigInteger> { ["Leader"] = 2, ["Squad"] = 1 });
        Assert.Equal(2, roster.UnitConfigurations.Count(c => c.Unit.Name == "Leader"));
        Assert.Single(roster.UnitConfigurations.Where(c => c.Unit.Name == "Squad"));
    }

    [Fact]
    public void ZeroAvailable_ReturnsEmptyRoster()
    {
        var unit = new UnitRosterGenerator.Unit { Name = "Unit", MinModels = 1, MaxModels = 1 };
        var roster = RandomRosterBuilder.BuildRandomRoster(new() { unit }, new(), 100,
            limits: new UnitsLimits(System.Array.Empty<UnitLimit>()),
            unitCounts: new Dictionary<string, BigInteger> { ["Unit"] = 0 });
        Assert.Empty(roster.UnitConfigurations);
    }
}
