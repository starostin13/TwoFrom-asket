using System.Text.Json;

namespace UnitRosterGenerator
{
    public record JsonUnitPreview(string Name, int Price, List<string>? Lead);

    public static class JsonFactionPreview
    {
        public static List<JsonUnitPreview> Create(GameData? data)
        {
            if (data?.Units == null || data.Units.Count == 0 || data.Detachments == null)
                throw new JsonException("The faction must contain units and a valid Detachments array.");

            if (data.Detachments.Any(d => d == null || d.Upgrades == null || d.Upgrades.Any(u => u == null)))
                throw new JsonException("The faction contains invalid detachments or upgrades.");

            var result = new List<JsonUnitPreview>();
            foreach (var unit in data.Units)
            {
                if (unit == null || string.IsNullOrWhiteSpace(unit.Name) || unit.Experience == null)
                    throw new JsonException("A unit has a missing name or invalid experience list.");

                var variants = unit.HasVariants ? unit.Variants! : new List<UnitVariant> { unit.ResolveVariant(null) };
                foreach (var variant in variants)
                {
                    if (variant == null || string.IsNullOrWhiteSpace(variant.Name))
                        throw new JsonException($"Unit '{unit.Name}' has an invalid variant.");

                    var costs = unit.GetModelCosts(variant);
                    if (costs != null && costs.Count == 0)
                        throw new JsonException($"Unit '{unit.Name}' has an empty ModelCosts table.");

                    var experience = unit.GetExperience(variant);
                    if (experience.Any(e => e == null))
                        throw new JsonException($"Unit '{unit.Name}' has an invalid experience level.");

                    var regular = experience.FirstOrDefault(e => e.Level == "Regular") ?? experience.FirstOrDefault();
                    var minModels = unit.GetMinModels(variant);
                    var price = costs != null ? costs[minModels] : regular?.BaseCost ?? 0;
                    result.Add(new JsonUnitPreview(unit.GetDisplayName(variant), price, unit.GetLead(variant)));
                }
            }
            return result;
        }
    }
}
