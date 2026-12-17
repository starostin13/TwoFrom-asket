using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Numerics;
using Newtonsoft.Json;
using Xunit;

namespace UnitRosterGenerator.Tests;

public class MauiUnitCountTests
{
    [Fact]
    public void RepeatedChanges_IncrementAndClampAtZero()
    {
        var unit = new global::Unit { AvailableCount = 0 };
        var changes = new List<string?>();
        unit.PropertyChanged += (_, e) => changes.Add(e.PropertyName);

        unit.DecreaseAvailableCount();
        unit.IncreaseAvailableCount();
        unit.IncreaseAvailableCount();
        unit.IncreaseAvailableCount();
        Assert.Equal(new BigInteger(3), unit.AvailableCount);

        unit.DecreaseAvailableCount();
        unit.DecreaseAvailableCount();
        unit.DecreaseAvailableCount();
        unit.DecreaseAvailableCount();
        Assert.Equal(BigInteger.Zero, unit.AvailableCount);
        Assert.Equal(6, changes.Count);
        Assert.All(changes, name => Assert.Equal(nameof(global::Unit.AvailableCount), name));
    }

    [Fact]
    public void Counts_RoundTripWithJson_IndependentlyAndBeyondLongRange()
    {
        var units = new[]
        {
            new global::Unit { Name = "First", AvailableCount = BigInteger.Parse("9223372036854775808123") },
            new global::Unit { Name = "Second", AvailableCount = 2 }
        };
        var restored = JsonConvert.DeserializeObject<global::Unit[]>(JsonConvert.SerializeObject(units));

        Assert.NotNull(restored);
        Assert.Equal(units[0].AvailableCount, restored[0].AvailableCount);
        Assert.Equal(new BigInteger(2), restored[1].AvailableCount);
        restored[0].IncreaseAvailableCount();
        Assert.Equal(units[0].AvailableCount + 1, restored[0].AvailableCount);
        Assert.Equal(new BigInteger(2), restored[1].AvailableCount);
    }

    [Fact]
    public void NewAndOldSavedUnits_DefaultToThree_AndRejectNegativeCount()
    {
        var unit = JsonConvert.DeserializeObject<global::Unit>("{\"Name\":\"Old\"}");
        Assert.NotNull(unit);
        Assert.Equal(new BigInteger(3), new global::Unit().AvailableCount);
        Assert.Equal(new BigInteger(3), unit.AvailableCount);
        Assert.Throws<ArgumentOutOfRangeException>(() => unit.AvailableCount = -1);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(5)]
    public void SavedCount_IsPreservedInsteadOfDefault(int count)
    {
        var original = new global::Unit { AvailableCount = count };
        var restored = JsonConvert.DeserializeObject<global::Unit>(JsonConvert.SerializeObject(original));
        Assert.NotNull(restored);
        Assert.Equal(new BigInteger(count), restored.AvailableCount);
    }

    [Fact]
    public void Availability_RespectsCountsAndDoesNotConsumeSavedValues()
    {
        var first = new global::Unit { Name = "First", AvailableCount = 2 };
        var second = new global::Unit { Name = "Second", AvailableCount = 1 };
        var unavailable = new global::Unit { Name = "Unavailable", AvailableCount = 0 };
        var remaining = new UnitAvailability(new[] { first, second, unavailable });

        Assert.False(remaining.CanUse(unavailable));
        Assert.True(remaining.CanUseTogether(first, first));
        Assert.False(remaining.CanUseTogether(second, second));
        remaining.Use(first);
        Assert.False(remaining.CanUseTogether(first, first));
        Assert.True(remaining.CanUseTogether(first, second));
        remaining.Use(first);
        Assert.False(remaining.CanUse(first));
        Assert.Throws<InvalidOperationException>(() => remaining.Use(first));
        Assert.Equal(new BigInteger(2), first.AvailableCount);
        Assert.True(new UnitAvailability(new[] { first }).CanUseTogether(first, first));
    }

    [Fact]
    public void Clone_DoesNotNotifyOriginalSubscribers()
    {
        var unit = new global::Unit { AvailableCount = 2 };
        var changes = 0;
        unit.PropertyChanged += (_, _) => changes++;
        var clone = (global::Unit)unit.Clone();

        clone.IncreaseAvailableCount();

        Assert.Equal(0, changes);
        Assert.Equal(new BigInteger(2), unit.AvailableCount);
        Assert.Equal(new BigInteger(3), clone.AvailableCount);
    }
}
