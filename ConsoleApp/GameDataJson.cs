using System.Text.Json;

namespace UnitRosterGenerator
{
    public static class GameDataJson
    {
        public static GameData? Deserialize(string json)
        {
            return JsonSerializer.Deserialize<GameData>(json);
        }
    }
}
