using UnitRosterGenerator;

namespace ArmyGeneratorMaui
{
    internal static class JsonFactionReader
    {
        internal static Faction Read(string fileName, string json)
        {
            var data = GameDataJson.Deserialize(json);
            var faction = new Faction
            {
                FactionName = Path.GetFileNameWithoutExtension(fileName),
                SourceJson = json
            };

            foreach (var preview in JsonFactionPreview.Create(data))
            {
                faction.units.Add(new global::Unit
                {
                    Name = preview.Name,
                    Price = preview.Price,
                    LeadedUnits = preview.Lead
                });
            }

            return faction;
        }
    }
}
