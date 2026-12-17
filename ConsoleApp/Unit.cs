using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Serialization;

namespace UnitRosterGenerator
{
    public class UnitVariant
    {
        public required string Name { get; set; }
        public int? MinModels { get; set; }
        public int? MaxModels { get; set; }
        public Dictionary<int, int>? ModelCosts { get; set; }
        public Dictionary<int, int>? SubsequentModelCosts { get; set; }
        public List<ExperienceLevelData>? Experience { get; set; }
        public List<Weapon>? Weapons { get; set; }
        public List<Upgrade>? Upgrade { get; set; }
        public bool? DetachUpgrade { get; set; }
        public List<string>? Lead { get; set; }
        public List<string>? MutualExclude { get; set; }

        [JsonPropertyName("MinCount")]
        public int? LegacyMinCount
        {
            set => MinModels = value ?? MinModels;
        }

        [JsonPropertyName("MaxCount")]
        public int? LegacyMaxCount
        {
            set => MaxModels = value ?? MaxModels;
        }

        [JsonPropertyName("Cost")]
        public int? LegacyCost
        {
            set
            {
                if (value.HasValue && (Experience == null || Experience.Count == 0))
                {
                    Experience = new List<ExperienceLevelData>
                    {
                        new() { Level = "Regular", BaseCost = value.Value, AdditionalModelCost = 0 }
                    };
                }
            }
        }
    }

    public class Unit
    {
        public required string Name { get; set; }
        public string? ModelType { get; set; } // Optional: groups units that use same physical models
        public int MinModels { get; set; }
        public int MaxModels { get; set; }
        public Dictionary<int, int>? ModelCosts { get; set; }
        public Dictionary<int, int>? SubsequentModelCosts { get; set; }
        public List<ExperienceLevelData> Experience { get; set; } = new();
        public List<Weapon>? Weapons { get; set; }
        public List<Upgrade>? Upgrade { get; set; }
        public bool DetachUpgrade { get; set; }
        public List<string>? Lead {  get; set; }
        public List<string>? MutualExclude { get; set; }
        public List<UnitVariant>? Variants { get; set; }
        public List<string>? Tags { get; set; }

        [JsonPropertyName("MinCount")]
        public int? LegacyMinCount
        {
            set => MinModels = value ?? MinModels;
        }

        [JsonPropertyName("MaxCount")]
        public int? LegacyMaxCount
        {
            set => MaxModels = value ?? MaxModels;
        }

        [JsonPropertyName("Cost")]
        public int? LegacyCost
        {
            set
            {
                if (value.HasValue && Experience.Count == 0)
                {
                    Experience = new List<ExperienceLevelData>
                    {
                        new() { Level = "Regular", BaseCost = value.Value, AdditionalModelCost = 0 }
                    };
                }
            }
        }

        public bool HasVariants => Variants != null && Variants.Count > 0;

        public UnitVariant ResolveVariant(string? variantName)
        {
            if (HasVariants)
            {
                if (!string.IsNullOrWhiteSpace(variantName))
                {
                    var byName = Variants!.FirstOrDefault(v =>
                        v.Name.Equals(variantName, StringComparison.InvariantCultureIgnoreCase));
                    if (byName != null)
                    {
                        return byName;
                    }
                }

                return Variants!.First();
            }

            return new UnitVariant
            {
                Name = Name,
                MinModels = MinModels,
                MaxModels = MaxModels,
                ModelCosts = ModelCosts,
                SubsequentModelCosts = SubsequentModelCosts,
                Experience = Experience,
                Weapons = Weapons,
                Upgrade = Upgrade,
                DetachUpgrade = DetachUpgrade,
                Lead = Lead,
                MutualExclude = MutualExclude
            };
        }

        public int GetMinModels(UnitVariant variant)
            => GetModelCosts(variant)?.Keys.Min() ?? variant.MinModels ?? MinModels;

        public int GetMaxModels(UnitVariant variant)
            => GetModelCosts(variant)?.Keys.Max() ?? variant.MaxModels ?? MaxModels;

        public Dictionary<int, int>? GetModelCosts(UnitVariant variant)
            => variant.ModelCosts ?? ModelCosts;

        public Dictionary<int, int>? GetSubsequentModelCosts(UnitVariant variant)
            => variant.SubsequentModelCosts ?? SubsequentModelCosts;

        public List<ExperienceLevelData> GetExperience(UnitVariant variant)
            => variant.Experience ?? Experience;

        public List<Weapon>? GetWeapons(UnitVariant variant)
            => variant.Weapons ?? Weapons;

        public List<Upgrade>? GetUpgrades(UnitVariant variant)
            => variant.Upgrade ?? Upgrade;

        public bool GetDetachUpgrade(UnitVariant variant)
            => variant.DetachUpgrade ?? DetachUpgrade;

        public List<string>? GetLead(UnitVariant variant)
            => variant.Lead ?? Lead;

        public List<string>? GetMutualExclude(UnitVariant variant)
            => variant.MutualExclude ?? MutualExclude;

        public string GetDisplayName(UnitVariant variant)
        {
            if (!HasVariants)
            {
                return Name;
            }

            return $"{Name} ({variant.Name})";
        }

        public int GetGlobalMinModels()
        {
            if (!HasVariants)
            {
                return ModelCosts?.Keys.Min() ?? MinModels;
            }

            return Variants!
                .Select(v => (v.ModelCosts ?? ModelCosts)?.Keys.Min() ?? v.MinModels ?? MinModels)
                .DefaultIfEmpty(ModelCosts?.Keys.Min() ?? MinModels)
                .Min();
        }

        public int GetGlobalMaxModels()
        {
            if (!HasVariants)
            {
                return ModelCosts?.Keys.Max() ?? MaxModels;
            }

            return Variants!
                .Select(v => (v.ModelCosts ?? ModelCosts)?.Keys.Max() ?? v.MaxModels ?? MaxModels)
                .DefaultIfEmpty(ModelCosts?.Keys.Max() ?? MaxModels)
                .Max();
        }

        // Метод для расчета общей стоимости юнита с учетом количества моделей, уровня опыта, выбранного оружия и улучшений
        public int CalculateCost(
            int modelCount,
            Dictionary<string, int> selectedWeapons,
            ExperienceLevelData experienceLevel,
            Dictionary<string, int> selectedUpgrades,
            bool weaponUpgradeSelected)
        {
            var variant = ResolveVariant(null);
            var modelCosts = GetModelCosts(variant);
            int totalCost = modelCosts?.GetValueOrDefault(modelCount) ?? experienceLevel.BaseCost;
            var minModels = GetMinModels(variant);
            var weapons = GetWeapons(variant);
            var upgrades = GetUpgrades(variant);

            // Добавляем стоимость за дополнительные модели
            if (modelCosts == null && modelCount > minModels)
            {
                totalCost += (modelCount - minModels) * experienceLevel.AdditionalModelCost;
            }

            // Добавляем стоимость выбранного оружия
            if (weapons != null)
            {
                foreach (var weapon in weapons)
                {
                    if (selectedWeapons.ContainsKey(weapon.Name))
                    {
                        int weaponCount = selectedWeapons[weapon.Name];
                        totalCost += weaponCount * weapon.Cost;

                        // Если выбрано улучшение оружия, добавляем его стоимость
                        if (weaponUpgradeSelected && weapon.Upgrades != null)
                        {
                            foreach (var upgrade in weapon.Upgrades)
                            {
                                totalCost += weaponCount * upgrade.Cost;
                            }
                        }
                    }
                }
            }

            // Добавляем стоимость для каждого выбранного апгрейда из SelectedUpgrades
            if (selectedUpgrades != null)
            {
                foreach (var upgradeEntry in selectedUpgrades)
                {
                    string upgradeName = upgradeEntry.Key;
                    int upgradeCount = upgradeEntry.Value;

                    // Ищем апгрейд по имени среди улучшений юнита
                    var unitUpgrade = upgrades?.FirstOrDefault(u => u.Name == upgradeName);
                    if (unitUpgrade != null)
                    {
                        totalCost += upgradeCount * unitUpgrade.Cost;
                    }
                }
            }

            return totalCost;
        }

        public override string ToString()
        {
            var expList = Experience.Select(e => $"{e.Level} (Base: {e.BaseCost}, Extra: {e.AdditionalModelCost})");
            return $"{Name}, Модели: {MinModels}-{MaxModels}, Опыт: {string.Join(", ", expList)}";
        }
    }
}
