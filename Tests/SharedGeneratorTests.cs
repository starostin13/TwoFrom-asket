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

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void NonPositiveCostUnits_AreNeverAdded(bool useCounts)
    {
        var free = new Unit { Name = "Free", MinModels = 1, MaxModels = 1 };
        var negative = new Unit
        {
            Name = "Negative", MinModels = 1, MaxModels = 1,
            Experience = new() { new() { Level = "Regular", BaseCost = -10 } }
        };
        var paid = new Unit
        {
            Name = "Paid", MinModels = 1, MaxModels = 1,
            Experience = new() { new() { Level = "Regular", BaseCost = 25 } }
        };
        var counts = useCounts ? new Dictionary<string, BigInteger>
        {
            ["Free"] = 10, ["Negative"] = 10, ["Paid"] = 2
        } : null;

        var roster = RandomRosterBuilder.BuildRandomRoster(new() { free, negative, paid }, new(), 50,
            limits: new UnitsLimits(System.Array.Empty<UnitLimit>()), unitCounts: counts);

        Assert.Equal(2, roster.UnitConfigurations.Count);
        Assert.All(roster.UnitConfigurations, c => Assert.Equal("Paid", c.Unit.Name));
    }

    [Theory]
    [InlineData("A")]
    [InlineData("Team (A)")]
    public void Leader_AttachesOnlyPermittedVariant(string target)
    {
        var leader = new Unit
        {
            Name = "Leader", MinModels = 1, MaxModels = 1, Lead = new() { target },
            Experience = new() { new() { Level = "Regular", BaseCost = 25 } }
        };
        var team = new Unit
        {
            Name = "Team", MinModels = 1, MaxModels = 1,
            Experience = new() { new() { Level = "Regular", BaseCost = 25 } },
            Variants = new() { new() { Name = "A" }, new() { Name = "B" } }
        };
        var limits = new UnitsLimits(new[] { new UnitLimit { ModelName = "Leader", MinQuantity = 1 } });
        var counts = new Dictionary<string, BigInteger> { ["Leader"] = 1, ["Team (A)"] = 1, ["Team (B)"] = 1 };

        var roster = RandomRosterBuilder.BuildRandomRoster(new() { leader, team }, new(), 50, limits: limits, unitCounts: counts);

        Assert.Equal(new[] { "Leader", "Team (A)" }, roster.UnitConfigurations.Select(c => c.DisplayName));
    }

    [Fact]
    public void Leader_CanAttachAnyAvailableVariantWhenWholeUnitIsNamed()
    {
        var leader = new Unit
        {
            Name = "Leader", MinModels = 1, MaxModels = 1, Lead = new() { "Team" },
            Experience = new() { new() { Level = "Regular", BaseCost = 25 } }
        };
        var team = new Unit
        {
            Name = "Team", MinModels = 1, MaxModels = 1,
            Experience = new() { new() { Level = "Regular", BaseCost = 25 } },
            Variants = new() { new() { Name = "A" }, new() { Name = "B" } }
        };
        var limits = new UnitsLimits(new[] { new UnitLimit { ModelName = "Leader", MinQuantity = 1 } });
        var counts = new Dictionary<string, BigInteger> { ["Leader"] = 1, ["Team (A)"] = 0, ["Team (B)"] = 1 };

        var roster = RandomRosterBuilder.BuildRandomRoster(new() { leader, team }, new(), 50, limits: limits, unitCounts: counts);

        Assert.Equal(new[] { "Leader", "Team (B)" }, roster.UnitConfigurations.Select(c => c.DisplayName));
    }

    [Fact]
    public void UnaffordableAttachment_DoesNotPreventLeaderOrOtherUnits()
    {
        var leader = new Unit
        {
            Name = "Leader", MinModels = 1, MaxModels = 1, Lead = new() { "Squad" },
            Experience = new() { new() { Level = "Regular", BaseCost = 25 } }
        };
        var squad = new Unit
        {
            Name = "Squad", MinModels = 1, MaxModels = 1,
            Experience = new() { new() { Level = "Regular", BaseCost = 100 } }
        };
        var cheap = new Unit
        {
            Name = "Cheap", MinModels = 1, MaxModels = 1,
            Experience = new() { new() { Level = "Regular", BaseCost = 25 } }
        };
        var limits = new UnitsLimits(new[] { new UnitLimit { ModelName = "Leader", MinQuantity = 1 } });
        var counts = new Dictionary<string, BigInteger> { ["Leader"] = 1, ["Squad"] = 1, ["Cheap"] = 1 };

        var roster = RandomRosterBuilder.BuildRandomRoster(new() { leader, squad, cheap }, new(), 50,
            limits: limits, unitCounts: counts);

        Assert.Equal(new[] { "Leader", "Cheap" }, roster.UnitConfigurations.Select(c => c.DisplayName));
    }

    [Fact]
    public void Leader_TriesOtherTargetsAndSkipsFreeAttachments()
    {
        var leader = new Unit
        {
            Name = "Leader", MinModels = 1, MaxModels = 1, Lead = new() { "Free", "Expensive", "Squad" },
            Experience = new() { new() { Level = "Regular", BaseCost = 25 } }
        };
        var free = new Unit { Name = "Free", MinModels = 1, MaxModels = 1 };
        var expensive = new Unit
        {
            Name = "Expensive", MinModels = 1, MaxModels = 1,
            Experience = new() { new() { Level = "Regular", BaseCost = 100 } }
        };
        var squad = new Unit
        {
            Name = "Squad", MinModels = 1, MaxModels = 1,
            Experience = new() { new() { Level = "Regular", BaseCost = 25 } }
        };
        var limits = new UnitsLimits(new[] { new UnitLimit { ModelName = "Leader", MinQuantity = 1 } });
        var counts = new Dictionary<string, BigInteger>
        {
            ["Leader"] = 1, ["Free"] = 1, ["Expensive"] = 1, ["Squad"] = 1
        };

        var roster = RandomRosterBuilder.BuildRandomRoster(new() { leader, free, expensive, squad }, new(), 50,
            limits: limits, unitCounts: counts);

        Assert.Equal(new[] { "Leader", "Squad" }, roster.UnitConfigurations.Select(c => c.DisplayName));
    }

    [Fact]
    public void UnaffordableVariant_DoesNotHideAffordableVariant()
    {
        var unit = new Unit
        {
            Name = "Team", MinModels = 1, MaxModels = 1,
            Variants = new()
            {
                new() { Name = "Expensive", Experience = new() { new() { Level = "Regular", BaseCost = 100 } } },
                new() { Name = "Cheap", Experience = new() { new() { Level = "Regular", BaseCost = 25 } } }
            }
        };
        var roster = RandomRosterBuilder.BuildRandomRoster(new() { unit }, new(), 25,
            limits: new UnitsLimits(System.Array.Empty<UnitLimit>()));

        Assert.Equal("Team (Cheap)", Assert.Single(roster.UnitConfigurations).DisplayName);
    }

    [Fact]
    public void ExplicitLimits_DoNotLeakIntoFollowingDefaultCall()
    {
        var unit = new Unit
        {
            Name = "Test unit without default limit", MinModels = 1, MaxModels = 1,
            Experience = new() { new() { Level = "Regular", BaseCost = 25 } }
        };
        var limits = new UnitsLimits(new[] { new UnitLimit { ModelName = unit.Name, MaxQuantity = 0 } });
        var counts = new Dictionary<string, BigInteger> { [unit.Name] = 1 };

        Assert.Empty(RandomRosterBuilder.BuildRandomRoster(new() { unit }, new(), 25, limits: limits, unitCounts: counts).UnitConfigurations);
        Assert.Single(RandomRosterBuilder.BuildRandomRoster(new() { unit }, new(), 25, unitCounts: counts).UnitConfigurations);
        Assert.Empty(RandomRosterBuilder.BuildRandomRoster(new() { unit }, new(), 25, limits: limits, unitCounts: counts).UnitConfigurations);
    }

    [Fact]
    public void AttachedCopy_UsesPendingUnitForSubsequentPricing()
    {
        var unit = new Unit
        {
            Name = "Self leader", MinModels = 1, MaxModels = 1, Lead = new() { "Self leader" },
            ModelCosts = new() { [1] = 100 }, SubsequentModelCosts = new() { [1] = 50 }
        };
        var roster = RandomRosterBuilder.BuildRandomRoster(new() { unit }, new(), 150,
            limits: new UnitsLimits(System.Array.Empty<UnitLimit>()),
            unitCounts: new Dictionary<string, BigInteger> { [unit.Name] = 2 });

        Assert.Equal(new[] { 100, 50 }, roster.UnitConfigurations.Select(c => c.TotalCost));
        Assert.Equal(150, roster.CalculateTotalCost());
    }

    [Fact]
    public void SubsequentPricing_CountsOtherVariantsOfSameUnit()
    {
        var unit = new Unit
        {
            Name = "Team", MinModels = 1, MaxModels = 1,
            ModelCosts = new() { [1] = 100 }, SubsequentModelCosts = new() { [1] = 50 },
            Variants = new() { new() { Name = "A" }, new() { Name = "B" } }
        };
        var roster = RandomRosterBuilder.BuildRandomRoster(new() { unit }, new(), 150,
            limits: new UnitsLimits(System.Array.Empty<UnitLimit>()),
            unitCounts: new Dictionary<string, BigInteger> { ["Team (A)"] = 1, ["Team (B)"] = 1 });

        Assert.Equal(new[] { 100, 50 }, roster.UnitConfigurations.Select(c => c.TotalCost));
        Assert.Equal(2, roster.UnitConfigurations.Select(c => c.DisplayName).Distinct().Count());
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AffordableSmallerModelCount_IsSelected(bool discreteCosts)
    {
        var unit = new Unit
        {
            Name = "Squad", MinModels = 1, MaxModels = 2,
            ModelCosts = discreteCosts ? new() { [1] = 50, [2] = 100 } : null,
            Experience = new() { new() { Level = "Regular", BaseCost = 50, AdditionalModelCost = 50 } }
        };
        var roster = RandomRosterBuilder.BuildRandomRoster(new() { unit }, new(), 50,
            limits: new UnitsLimits(System.Array.Empty<UnitLimit>()));

        Assert.Equal(1, Assert.Single(roster.UnitConfigurations).ModelCount);
    }

    [Fact]
    public void AffordableAttachmentSize_IsTriedBeforeLeaderGoesAlone()
    {
        var leader = new Unit
        {
            Name = "Leader", MinModels = 1, MaxModels = 1, Lead = new() { "Squad" },
            Experience = new() { new() { Level = "Regular", BaseCost = 25 } }
        };
        var squad = new Unit
        {
            Name = "Squad", ModelCosts = new() { [5] = 25, [10] = 100 }
        };
        var roster = RandomRosterBuilder.BuildRandomRoster(new() { leader, squad }, new(), 50,
            limits: new UnitsLimits(new[] { new UnitLimit { ModelName = "Leader", MinQuantity = 1 } }),
            unitCounts: new Dictionary<string, BigInteger> { ["Leader"] = 1, ["Squad"] = 1 });

        Assert.Equal(new[] { "Leader", "Squad" }, roster.UnitConfigurations.Select(c => c.DisplayName));
        Assert.Equal(5, roster.UnitConfigurations[1].ModelCount);
    }

    [Fact]
    public void ZeroBaseCostCannotBeMadeEligibleByPaidUpgrade()
    {
        var unit = new Unit
        {
            Name = "Free", MinModels = 1, MaxModels = 1,
            Experience = new() { new() { Level = "Regular", BaseCost = 0 } },
            Upgrade = new() { new() { Name = "Paid", Cost = 25, MinCount = 1, MaxCount = 1 } }
        };
        var roster = RandomRosterBuilder.BuildRandomRoster(new() { unit }, new(), 100,
            limits: new UnitsLimits(System.Array.Empty<UnitLimit>()),
            unitCounts: new Dictionary<string, BigInteger> { ["Free"] = 1 });

        Assert.Empty(roster.UnitConfigurations);
    }

    [Fact]
    public void ZeroSubsequentCostCannotBeMadeEligibleByPaidUpgrade()
    {
        var unit = new Unit
        {
            Name = "Unit", ModelCosts = new() { [1] = 50 }, SubsequentModelCosts = new() { [1] = 0 },
            Upgrade = new() { new() { Name = "Paid", Cost = 25, MinCount = 1, MaxCount = 1 } }
        };
        var roster = RandomRosterBuilder.BuildRandomRoster(new() { unit }, new(), 200,
            limits: new UnitsLimits(System.Array.Empty<UnitLimit>()),
            unitCounts: new Dictionary<string, BigInteger> { ["Unit"] = 2 });

        Assert.Equal(75, Assert.Single(roster.UnitConfigurations).TotalCost);
    }

    [Fact]
    public void OptionalUpgrades_DoNotHideAffordableConfiguration()
    {
        var unit = new Unit
        {
            Name = "Unit", MinModels = 1, MaxModels = 1,
            Experience = new() { new() { Level = "Regular", BaseCost = 25 } },
            Upgrade = new() { new() { Name = "Optional", Cost = 100, MinCount = 0, MaxCount = 1 } }
        };
        var roster = RandomRosterBuilder.BuildRandomRoster(new() { unit }, new(), 25,
            limits: new UnitsLimits(System.Array.Empty<UnitLimit>()));

        Assert.Equal(25, Assert.Single(roster.UnitConfigurations).TotalCost);
    }

    [Fact]
    public void AffordableExperience_IsTried()
    {
        var unit = new Unit
        {
            Name = "Unit", MinModels = 1, MaxModels = 1,
            Experience = new()
            {
                new() { Level = "Expensive", BaseCost = 100 },
                new() { Level = "Affordable", BaseCost = 25 }
            }
        };
        var roster = RandomRosterBuilder.BuildRandomRoster(new() { unit }, new(), 25,
            limits: new UnitsLimits(System.Array.Empty<UnitLimit>()));

        Assert.Equal("Affordable", Assert.Single(roster.UnitConfigurations).ExperienceLevel.Level);
    }
}
