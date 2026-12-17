using ArmyGeneratorMaui.ViewModels;

namespace ArmyGeneratorMaui
{
    public partial class MainPage : ContentPage
    {
        private const int RosterCandidatesCount = 100;
        private const int TopRostersCount = 5;

        public MainPage()
        {
            InitializeComponent();

            BindingContext = new UnitsViewModel();
            RosterView.BindingContext = new RosterViewModel();
        }

        protected override void OnAppearing()
        {
            base.OnAppearing();
            if (RosterView.BindingContext is RosterViewModel rosterViewModel)
                rosterViewModel.Refresh();
        }

        private void OnFactionHeaderTapped(object sender, TappedEventArgs e)
        {
            if (((BindableObject)sender).BindingContext is Faction faction)
                faction.IsExpanded = !faction.IsExpanded;
        }

        // Combines JSON factions into one; units and detachments with an already seen name are skipped
        private static Faction MergeFactions(List<Faction> factions)
        {
            var sources = factions.Where(f => f.SourceJson != null).ToList();
            if (sources.Count == 0)
                return null;

            var units = new System.Text.Json.Nodes.JsonArray();
            var detachments = new System.Text.Json.Nodes.JsonArray();
            var unitNames = new HashSet<string>(StringComparer.Ordinal);
            var detachmentNames = new HashSet<string>(StringComparer.Ordinal);
            var mergedUnits = new List<Unit>();

            foreach (var source in sources)
            {
                var root = System.Text.Json.Nodes.JsonNode.Parse(source.SourceJson)?.AsObject();
                if (root == null)
                    continue;
                foreach (var node in (root["Units"] as System.Text.Json.Nodes.JsonArray)?.ToList() ?? new())
                {
                    if (node != null && unitNames.Add((string)node["Name"]))
                        units.Add(node.DeepClone());
                }
                foreach (var node in (root["Detachments"] as System.Text.Json.Nodes.JsonArray)?.ToList() ?? new())
                {
                    if (node != null && detachmentNames.Add((string)node["Name"]))
                        detachments.Add(node.DeepClone());
                }
                foreach (var unit in source.units)
                {
                    if (mergedUnits.All(u => u.Name != unit.Name))
                        mergedUnits.Add(unit);
                }
            }

            var merged = new System.Text.Json.Nodes.JsonObject { ["Units"] = units, ["Detachments"] = detachments };
            return new Faction
            {
                FactionName = string.Join(" + ", sources.Select(f => f.FactionName)),
                SourceJson = merged.ToJsonString(),
                units = mergedUnits
            };
        }

        private async void OnGenerateClick(object sender, EventArgs e)
        {
            var viewModel = (UnitsViewModel)BindingContext;
            var checkedFactions = viewModel.Factions.Where(f => f.IsSelected).ToList();
            if (checkedFactions.Count == 0 && viewModel.Factions.Count == 1)
                checkedFactions.Add(viewModel.Factions[0]);
            if (checkedFactions.Count == 0)
            {
                await DisplayAlert("Select faction", "Check at least one faction before generating a roster.", "OK");
                return;
            }
            if (checkedFactions.Count > 1 && checkedFactions.Any(f => f.SourceJson == null))
            {
                await DisplayAlert("Cannot combine factions", "Combining factions requires JSON data for every selected faction. Select only JSON factions, or select a single non-JSON faction.", "OK");
                return;
            }
            var faction = checkedFactions.Count == 1 ? checkedFactions[0] : MergeFactions(checkedFactions);
            if (faction == null)
            {
                await DisplayAlert("Select faction", "None of the checked factions has JSON data to combine.", "OK");
                return;
            }
            if (!faction.units.Any(unit => unit.AvailableCount > 0))
            {
                await DisplayAlert("No units available", "Increase the available count for at least one unit.", "OK");
                return;
            }
            if (viewModel.MaxSizeOfRoster <= 0)
            {
                await DisplayAlert("Invalid points limit", "Enter a positive points limit.", "OK");
                return;
            }
            Core.SetCurrentFaction(faction);
            BusyIndicator.IsRunning = true;
            GenerateBtn.IsEnabled = false;
            try
            {
                if (faction.SourceJson != null)
                {
                    var snapshot = new Faction
                    {
                        SourceJson = faction.SourceJson,
                        units = faction.units.Select(unit => (Unit)unit.Clone()).ToList()
                    };
                    var points = viewModel.MaxSizeOfRoster;
                    var rosters = await Task.Run(() => JsonRosterGenerator.Generate(snapshot, points, RosterCandidatesCount));
                    if (rosters.All(r => r.ArmyList.Count == 0))
                    {
                        await DisplayAlert("No roster generated", "No available unit fits the points limit.", "OK");
                        return;
                    }
                    Core.SetGeneratedRosters(rosters
                        .OrderByDescending(roster => roster.Price)
                        .Take(TopRostersCount)
                        .ToList());
                }
                else
                {
                    var rosters = await Task.Run(() => Core.GenerateRosters(RosterCandidatesCount));
                    Core.SetGeneratedRosters(rosters
                        .OrderByDescending(roster => roster.Price)
                        .Take(TopRostersCount)
                        .ToList());
                }
                await Shell.Current.GoToAsync(AppShell.RosterSelectionRoute);
            }
            catch (Exception ex) when (ex is InvalidDataException || ex is System.Text.Json.JsonException || ex is ArgumentException || ex is InvalidOperationException)
            {
                await DisplayAlert("Generation failed", ex.Message, "OK");
            }
            finally
            {
                GenerateBtn.IsEnabled = true;
                BusyIndicator.IsRunning = false;
            }
        }
    }
}