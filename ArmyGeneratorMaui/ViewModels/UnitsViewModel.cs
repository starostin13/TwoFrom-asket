using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Newtonsoft.Json;
using System.Collections.ObjectModel;

namespace ArmyGeneratorMaui.ViewModels
{
    partial class UnitsViewModel : ObservableObject
    {
        private readonly string PathToFile;

        [ObservableProperty]
        private ObservableCollection<Enchasment> enchasments;
        [ObservableProperty]
        private ObservableCollection<Faction> factions;
        [ObservableProperty]
        private int maxSizeOfRoster;
        [ObservableProperty]
        private Faction selectedFaction;
        [ObservableProperty]
        private ObservableCollection<Unit> units;

        public UnitsViewModel()
        {
            maxSizeOfRoster = 2000;
            Units = new ObservableCollection<Unit>();
            Enchasments = new ObservableCollection<Enchasment>();
            Factions = new ObservableCollection<Faction>();
            PathToFile = Path.Combine(FileSystem.Current.AppDataDirectory, "AllFactions.txt");
            uploadIndexFileCommand = new AsyncRelayCommand(UploadIndexFile);

            foreach (var faction in ReadAlreadyParsedFiles())
            {
                faction.PropertyChanged += Faction_PropertyChanged;
                Factions.Add(faction);
                foreach (var unit in faction.units)
                    AddUnit(unit);
            }
            factions.CollectionChanged += Factions_CollectionChanged;
        }

        private void SelectedFactions_CollectionChanged(object sender, System.Collections.Specialized.NotifyCollectionChangedEventArgs e)
        {
            units.Clear();
            //foreach(var unit in Factions.Select())
        }

        private void AddUnit(Unit unit)
        {
            unit.PropertyChanged += Unit_PropertyChanged;
            Units.Add(unit);
        }

        private void Unit_PropertyChanged(object sender, System.ComponentModel.PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(Unit.AvailableCount))
                SaveFactions();
        }

        private void Faction_PropertyChanged(object sender, System.ComponentModel.PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(Faction.IsSelected))
                SaveFactions();
        }

        private void Factions_CollectionChanged(object sender, System.Collections.Specialized.NotifyCollectionChangedEventArgs e)
        {
            if (e.OldItems != null)
                foreach (Faction old in e.OldItems)
                    old.PropertyChanged -= Faction_PropertyChanged;
            if (e.NewItems != null)
                foreach (Faction added in e.NewItems)
                    added.PropertyChanged += Faction_PropertyChanged;
            SaveFactions();
        }

        private void SaveFactions()
        {
            try
            {
                var temporaryPath = PathToFile + ".tmp";
                File.WriteAllText(temporaryPath, JsonConvert.SerializeObject(Factions));
                File.Move(temporaryPath, PathToFile, overwrite: true);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Save failed: {ex}");
            }
        }

        [RelayCommand]
        private async void GenerateRoster()
        {

        }

        private List<Faction> ReadAlreadyParsedFiles()
        {
            if (!File.Exists(PathToFile))
                return new List<Faction>();
            
            using StreamReader r = new(PathToFile);
            string json = r.ReadToEnd();
            List<Faction> items = JsonConvert.DeserializeObject<List<Faction>>(json);
            
            return items;
        }

        [RelayCommand]
        private void SwitchSelection(object sender)
        {
            // todo: looks like currently binding with selected items doesn't work in MAUI
            // so currently I will ignore filter and just show all units from all fractions
            // must be reworked https://github.com/starostin13/TwoFrom-asket/issues/11
        }

        [ObservableProperty]
        private string importStatus;

        [RelayCommand]
        private async Task ImportFromMunitorum()
        {
            try
            {
                var progress = new Progress<string>(message => ImportStatus = message);
                var (imported, failed) = await Task.Run(() => MunitorumImporter.ImportAllAsync(
                    faction => MainThread.InvokeOnMainThreadAsync(() => ReplaceOrAddFaction(faction)),
                    progress));

                ImportStatus = $"Imported factions: {imported}";
                if (failed.Count > 0)
                    await Application.Current.MainPage.DisplayAlert("Import incomplete", "Failed: " + string.Join(", ", failed), "OK");
            }
            catch (Exception ex)
            {
                ImportStatus = $"Import failed: {ex.Message}";
            }
        }

        private static string NormalizeName(string name)
            => new string((name ?? string.Empty).Where(char.IsLetterOrDigit).ToArray()).ToLowerInvariant();

        private void ReplaceOrAddFaction(Faction faction)
        {
            var key = NormalizeName(faction.FactionName);
            var index = Factions.ToList().FindIndex(f => NormalizeName(f.FactionName) == key);
            if (index < 0)
            {
                Factions.Add(faction);
            }
            else
            {
                var old = Factions[index];
                faction.IsSelected = old.IsSelected;
                faction.IsExpanded = old.IsExpanded;
                if (ReferenceEquals(SelectedFaction, old))
                    SelectedFaction = null;
                foreach (var unit in old.units)
                {
                    unit.PropertyChanged -= Unit_PropertyChanged;
                    Units.Remove(unit);
                }
                var oldUnitsByName = old.units.ToLookup(unit => unit.Name, StringComparer.Ordinal);
                foreach (var unit in faction.units)
                {
                    var previous = oldUnitsByName[unit.Name].FirstOrDefault();
                    if (previous != null)
                        unit.AvailableCount = previous.AvailableCount;
                }
                Factions[index] = faction;
            }
            foreach (var unit in faction.units)
                AddUnit(unit);
        }

        [RelayCommand]
        private async Task<Faction> UploadIndexFile()
        {
            try
            {
                var result = await FileManagerHelper.GetFactionFromPdfAsync();
                if (result == null)
                    return null;

                if (Factions.Any(f => string.Equals(f.FactionName, result.FactionName, StringComparison.OrdinalIgnoreCase)))
                {
                    await Application.Current.MainPage.DisplayAlert("Already loaded", $"{result.FactionName} is already loaded.", "OK");
                    return result;
                }

                Factions.Add(result);
                foreach (var unit in result.units)
                    AddUnit(unit);

                return result;
            }
            catch (Exception ex) when (ex is IOException || ex is InvalidDataException || ex is UnauthorizedAccessException || ex is System.Text.Json.JsonException)
            {
                await Application.Current.MainPage.DisplayAlert("File loading failed", ex.Message, "OK");
                return null;
            }
        }
    }
}
