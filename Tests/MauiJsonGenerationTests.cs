using System.Collections.Generic;
using System.IO;
using System.Linq;
using ArmyGeneratorMaui;
using Xunit;

namespace ArmyGeneratorMaui
{
    public class Faction
    {
        public string FactionName { get; set; } = "";
        public string SourceJson { get; set; } = "";
        public List<global::Unit> units = new();
    }
}

namespace UnitRosterGenerator.Tests
{
    public class MauiJsonGenerationTests
    {
        [Fact]
        public void RealFaction_GeneratesUsingOnlyAvailableSquadsAndPreservesCounts()
        {
            var json = File.ReadAllText(Path.Combine(System.AppContext.BaseDirectory, "GreyKnights copy.json"));
            var faction = JsonFactionReader.Read("GreyKnights.json", json);
            foreach (var unit in faction.units)
                unit.AvailableCount = unit.Name == "Brotherhood Terminator Squad" ? 2 : 0;

            var rosters = JsonRosterGenerator.Generate(faction, 2000, 3);
            Assert.Equal(3, rosters.Count);
            foreach (var roster in rosters)
            {
                Assert.Equal(2, roster.ArmyList.Count);
                Assert.All(roster.ArmyList, unit => Assert.StartsWith("Brotherhood Terminator Squad (", unit.Name));
                Assert.InRange(roster.Price, 300, 800);
                Assert.NotEmpty(roster.Detachments);
            }
            Assert.Equal(2, (int)faction.units.Single(u => u.Name == "Brotherhood Terminator Squad").AvailableCount);
        }
    }
}
