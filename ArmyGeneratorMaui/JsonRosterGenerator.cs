using System.Numerics;
using UnitRosterGenerator;

namespace ArmyGeneratorMaui;

internal static class JsonRosterGenerator
{
    public static List<global::Roster> Generate(Faction faction, int maxPoints, int count)
    {
        var data = GameDataJson.Deserialize(faction.SourceJson)
            ?? throw new InvalidDataException("The faction JSON is empty.");
        var counts = new Dictionary<string, BigInteger>(StringComparer.Ordinal);
        foreach (var unit in faction.units)
        {
            if (string.IsNullOrWhiteSpace(unit.Name) || !counts.TryAdd(unit.Name, unit.AvailableCount))
                throw new InvalidDataException("Unit names must be unique to apply the available counts.");
        }
        if (counts.Values.All(value => value == 0))
            throw new InvalidDataException("Increase the available count for at least one unit.");

        var limits = new UnitsLimits(Array.Empty<UnitLimit>());
        var multiDetach = data.Detachments.Count > 0 && data.Detachments.All(d => d.GetDetachmentCost().HasValue);
        var detachmentLimit = maxPoints <= 1000 ? 2 : 3;
        var result = new List<global::Roster>();
        for (var i = 0; i < count; i++)
        {
            var generated = RandomRosterBuilder.BuildRandomRoster(data.Units, data.Detachments, maxPoints,
                multiDetach, detachmentLimit, 0.4, limits, counts);
            var roster = new global::Roster(maxPoints)
            {
                Detachments = string.Join(", ", generated.SelectedDetaches.Select(d => d.Name))
            };
            foreach (var configuration in generated.UnitConfigurations)
            {
                var weapons = string.Join(", ", configuration.SelectedWeapons.Where(w => w.Value > 0).Select(w => $"{w.Key} x{w.Value}"));
                var upgrades = string.Join(", ", configuration.SelectedUpgrades.Where(u => u.Value > 0).Select(u => $"{u.Key} x{u.Value}"));
                var name = $"{configuration.DisplayName} ({configuration.ModelCount}, {configuration.ExperienceLevel.Level})";
                if (weapons.Length > 0) name += $" - {weapons}";
                var exemplar = new ExemplarUnit(new global::Unit { Name = name, Price = configuration.TotalCost }) { Enchasment = upgrades };
                if (!roster.AddExemplarIfAcceptable(exemplar))
                    throw new InvalidDataException("Generated roster exceeds the configured points limit.");
            }
            result.Add(roster);
        }
        return result;
    }
}
