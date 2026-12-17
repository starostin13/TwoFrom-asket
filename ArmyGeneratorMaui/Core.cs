using ArmyGeneratorMaui.Helpers;

namespace ArmyGeneratorMaui
{
    public static class Core
    {
        private static Faction mainFaction;
        private static Roster roster;
        private static Stack<string> wantToRoster = new ();
        private static List<string> blockForRoster = new ();

        public static Stack<string> WantToRoster { get => wantToRoster; private set => wantToRoster = value; }
        public static List<string> BlockForRoster { get => blockForRoster; private set => blockForRoster = value; }
        internal static Faction MainFaction { get => mainFaction; set => mainFaction = value; }
        internal static Roster Roster { get => roster; set => roster = value; }
        private static List<Roster> generatedRosters = new();
        internal static List<Roster> GeneratedRosters { get => generatedRosters; private set => generatedRosters = value; }

        internal static void AddToWantToRoster(string text)
        {
            WantToRoster.Push(text);
            if(blockForRoster.Contains(text))
            {
                blockForRoster.Remove(text);
            }
        }
        internal static void AddToBlockForRoster(string text)
        {
            BlockForRoster.Add(text);
        }

        internal static List<Roster> GenerateRosters(int count = 3)
        {
            GeneratedRosters.Clear();
            for (int i = 0; i < count; i++)
            {
                var newRoster = GenerateSingleRoster();
                GeneratedRosters.Add(newRoster);
                WantToRoster.Clear();
                BlockForRoster.Clear();
            }
            if (GeneratedRosters.Count > 0)
            {
                roster = GeneratedRosters[0];
            }
            return GeneratedRosters;
        }

        internal static void GenerateRoster()
        {
            roster = GenerateSingleRoster();
        }

        private static Roster GenerateSingleRoster()
        {
            var newRoster = new Roster();
            var r = new Random();
            var availability = new UnitAvailability(mainFaction.units);
            while (true)
            {
                var availableUnits = mainFaction.units
                    .Where(unit => availability.CanUse(unit) && !BlockForRoster.Contains(unit.Name))
                    .ToList();
                if (availableUnits.Count == 0)
                    break;

                var randomUnit = availableUnits[r.Next(availableUnits.Count)];
                var attachedUnits = randomUnit.LeadedUnits == null
                    ? new List<Unit>()
                    : availableUnits.Where(unit => availability.CanUseTogether(randomUnit, unit) &&
                        randomUnit.LeadedUnits.Any(name => unit.Name.Contains(name, StringComparison.InvariantCultureIgnoreCase)))
                        .ToList();
                var attached = attachedUnits.Count > 0 ? attachedUnits[r.Next(attachedUnits.Count)] : null;
                ExemplarUnit exemplar;
                if (attached != null)
                {
                    exemplar = new ExemplarUnit((Unit)randomUnit.Clone(), attached);
                    var enchCopy = new Stack<(string, int)>(mainFaction.enchasments);
                    if (enchCopy.Count > 0)
                    {
                        var randomEnch = RandomHelper.PopRandom(enchCopy);
                        exemplar.AddEnchasment(randomEnch.Item1, randomEnch.Item2);
                    }
                }
                else
                {
                    exemplar = new ExemplarUnit(randomUnit);
                }

                if (!newRoster.AddExemplarIfAcceptable(exemplar))
                    break;

                availability.Use(randomUnit);
                if (attached != null)
                    availability.Use(attached);
            }
            return newRoster;
        }

        internal static void SetGeneratedRosters(List<Roster> rosters)
        {
            GeneratedRosters = rosters;
            roster = rosters.FirstOrDefault();
        }

        internal static void SetCurrentFaction(Faction faction)
        {
            MainFaction = faction;
        }

        internal static void SaveAllFactions()
        {
            File.WriteAllTextAsync(Path.Combine(FileSystem.Current.AppDataDirectory, "AllFactions.txt"), Serialize(Core.mainFaction));
        }

        private static string Serialize(Faction mainFaction)
        {
            throw new NotImplementedException();
        }
    }
}
