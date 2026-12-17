namespace UnitRosterGenerator
{
    public class RandomRosterBuilder
    {
    private static readonly Random random = new();
    private static List<UnitConfiguration> currentRoster = new();
    private static UnitsLimits unitsLimits = new(Array.Empty<UnitLimit>());
    private static readonly Lazy<UnitsLimits> defaultUnitsLimits = new(() => new UnitsLimits());
    private static readonly object generationLock = new();
    private static readonly List<string> bannedUnits = new();

        public static Roster BuildRandomRoster(
            List<Unit> availableUnits,
            List<Detach> availableDetachments,
            int maxPoints,
            bool allowMultiDetach = false,
            int maxDetachmentPoints = 0,
            double multiDetachChance = 0.4,
            UnitsLimits? limits = null,
            IReadOnlyDictionary<string, System.Numerics.BigInteger>? unitCounts = null)
        {
            lock (generationLock)
            {
                unitsLimits = limits ?? defaultUnitsLimits.Value;
                return BuildRosterCore(availableUnits, availableDetachments, maxPoints, allowMultiDetach, maxDetachmentPoints, multiDetachChance, unitCounts);
            }
        }

        private static Roster BuildRosterCore(List<Unit> availableUnits, List<Detach> availableDetachments,
            int maxPoints, bool allowMultiDetach, int maxDetachmentPoints, double multiDetachChance,
            IReadOnlyDictionary<string, System.Numerics.BigInteger>? unitCounts)
        {
            if (maxPoints <= 0) throw new ArgumentOutOfRangeException(nameof(maxPoints));
            int currentPoints = 0;
            currentRoster = new List<UnitConfiguration>();
            bannedUnits.Clear();

            var selectedDetaches = SelectDetachmentsForRoster(
                availableDetachments,
                allowMultiDetach,
                maxDetachmentPoints,
                multiDetachChance);
            Detach? selectedDetach = selectedDetaches.FirstOrDefault();

            while (true)
            {
                if (currentPoints >= maxPoints) break;
                var candidates = availableUnits.Where(u => !bannedUnits.Contains(u.Name) && GetAdaptedModelCount(u).HasValue && AvailableVariants(u, unitCounts).Count > 0).Distinct().ToList();
                var remainingVariants = candidates.ToDictionary(u => u, u => AvailableVariants(u, unitCounts));
                UnitConfiguration? unitConfig = null;
                while (candidates.Count > 0)
                {
                    var unit = GetRandomUnit(candidates)!;
                    var variants = remainingVariants[unit];
                    var variant = variants[random.Next(variants.Count)];
                    variants.Remove(variant);
                    if (variants.Count == 0) candidates.Remove(unit);

                    var config = FindAffordableConfig(selectedDetaches, unit, variant,
                        GetAdaptedModelCount(unit)!.Value, maxPoints - currentPoints);
                    if (config != null)
                    {
                        unitConfig = config;
                        break;
                    }
                }
                if (unitConfig == null) break;

                UnitConfiguration? attachedUnitconfig = null;
                var attachmentOptions = availableUnits
                    .Where(u => !bannedUnits.Contains(u.Name))
                    .SelectMany(u => AvailableVariants(u, unitCounts, unitConfig)
                        .Where(v => CanLead(unitConfig, u, v))
                        .Select(v => (Unit: u, Variant: v)))
                    .ToList();
                while (attachmentOptions.Count > 0)
                {
                    int index = random.Next(attachmentOptions.Count);
                    var option = attachmentOptions[index];
                    attachmentOptions.RemoveAt(index);
                    var cap = RemainingAfterPending(option.Unit, GetAdaptedModelCount(option.Unit)!.Value, unitConfig);
                    var config = FindAffordableConfig(selectedDetaches, option.Unit, option.Variant, cap,
                        maxPoints - currentPoints - unitConfig.TotalCost, unitConfig);
                    if (config != null)
                    {
                        attachedUnitconfig = config;
                        break;
                    }
                }

                currentRoster.Add(unitConfig);
                if (unitConfig.EffectiveMutualExclude.Count > 0)
                {
                    foreach (var unitName in unitConfig.EffectiveMutualExclude)
                    {
                        bannedUnits.Add(unitName);
                    }
                }
                currentPoints += unitConfig.TotalCost;
                if (attachedUnitconfig != null)
                {
                    currentRoster.Add(attachedUnitconfig);
                    currentPoints += attachedUnitconfig.TotalCost;
                }
            }

            return new Roster(currentRoster, selectedDetach, selectedDetaches);
        }

        private static List<UnitVariant> AvailableVariants(Unit unit, IReadOnlyDictionary<string, System.Numerics.BigInteger>? limits, UnitConfiguration? pending = null)
        {
            var variants = unit.HasVariants ? unit.Variants! : new List<UnitVariant> { unit.ResolveVariant(null) };
            var cap = GetAdaptedModelCount(unit);
            return variants.Where(variant =>
            {
                if (!cap.HasValue || unit.GetMinModels(variant) > RemainingAfterPending(unit, cap.Value, pending))
                    return false;
                if (limits == null) return true;
                var name = unit.GetDisplayName(variant);
                if (!limits.TryGetValue(name, out var maximum)) return false;
                var used = currentRoster.Count(config => config.DisplayName == name);
                if (pending != null && pending.DisplayName == name) used++;
                return used < maximum;
            }).ToList();
        }

        private static int RemainingAfterPending(Unit unit, int cap, UnitConfiguration? pending)
        {
            if (pending == null || cap == int.MaxValue) return cap;
            var sharesTypeLimit = !string.IsNullOrEmpty(unit.ModelType) &&
                unit.ModelType == pending.Unit.ModelType && unitsLimits.GetMaxLimitByModelType(unit.ModelType).HasValue;
            var sharesUnitLimit = unit.Name == pending.Unit.Name && unitsLimits.GetMaxLimit(unit.Name).HasValue;
            return sharesTypeLimit || sharesUnitLimit ? cap - pending.ModelCount : cap;
        }

        static bool IsUnitLimitExceed(string name, int additionalModels = 0)
        {
            int? limit = unitsLimits.GetMaxLimit(name);
            if (limit == null) return false;

            int currentModels = currentRoster
                .Where(unitConfig => unitConfig.Unit.Name == name)
                .Sum(unitConfig => unitConfig.ModelCount);

            return currentModels + additionalModels > limit;
        }

        private static UnitConfiguration? FindAffordableConfig(List<Detach> selectedDetaches, Unit unit,
            UnitVariant variant, int modelCountCap, int budget, UnitConfiguration? pending = null)
        {
            if (budget <= 0) return null;
            int minModels = unit.GetMinModels(variant);
            int effectiveMax = Math.Min(unit.GetMaxModels(variant), modelCountCap);
            var modelCosts = unit.GetModelCosts(variant);
            var modelCounts = modelCosts != null
                ? modelCosts.Keys.Where(count => count <= effectiveMax).ToList()
                : Enumerable.Range(minModels, Math.Max(0, effectiveMax - minModels + 1)).ToList();
            var levels = unit.GetExperience(variant);
            if (levels.Count == 0)
                levels = new List<ExperienceLevelData> { new() { Level = "Regular", BaseCost = 0, AdditionalModelCost = 0 } };
            int existingUnitCount = currentRoster.Count(config => config.Unit.Name == unit.Name);
            if (pending?.Unit.Name == unit.Name) existingUnitCount++;

            var choices = modelCounts.SelectMany(count => levels.Select(level => (Count: count, Level: level))).ToList();
            choices.Shuffle();
            foreach (var choice in choices)
            {
                var baseConfig = new UnitConfiguration(unit, variant, choice.Count, choice.Level,
                    new(), new(), false, null, existingUnitCount);
                if (baseConfig.TotalCost <= 0) continue;

                var config = GetUnitconfig(selectedDetaches, unit, variant, choice.Count, choice.Level, existingUnitCount);
                if (config.TotalCost > 0 && config.TotalCost <= budget) return config;

                config = GetUnitconfig(selectedDetaches, unit, variant, choice.Count, choice.Level, existingUnitCount, minimal: true);
                if (config.TotalCost > 0 && config.TotalCost <= budget) return config;
            }
            return null;
        }

        private static UnitConfiguration GetUnitconfig(List<Detach> selectedDetaches, Unit unit,
            UnitVariant selectedVariant, int modelCount, ExperienceLevelData experienceLevel, int existingUnitCount,
            bool minimal = false)
        {
            var selectedDetach = ChooseDetachForUnit(selectedDetaches);
            var selectedWeapons = minimal ? new Dictionary<string, int>() : GetRandomWeapons(unit.GetWeapons(selectedVariant), modelCount);
            var selectedUnitUpgrades = minimal
                ? (unit.GetUpgrades(selectedVariant) ?? new List<Upgrade>())
                    .Where(upgrade => upgrade.MinCount > 0)
                    .GroupBy(upgrade => upgrade.Name)
                    .ToDictionary(group => group.Key, group => group.Last().MinCount)
                : GetRandomUnitUpgrades(unit.GetUpgrades(selectedVariant));

            if (!minimal && selectedDetach != null && unit.GetDetachUpgrade(selectedVariant))
            {
                var selectedDetachUpgrades = GetRandomDetachUpgrades(selectedDetach);

                int detachUpgradesAdded = 0;
                foreach (var upgrade in selectedDetachUpgrades)
                {
                    if (detachUpgradesAdded >= selectedDetach.MaxDetachUpgrades) break;

                    if (selectedUnitUpgrades.ContainsKey(upgrade.Key))
                    {
                        selectedUnitUpgrades[upgrade.Key] += upgrade.Value;
                    }
                    else
                    {
                        selectedUnitUpgrades[upgrade.Key] = upgrade.Value;
                    }
                    detachUpgradesAdded++;
                }
            }

            var unitConfig = new UnitConfiguration(
                unit, selectedVariant, modelCount, experienceLevel, selectedWeapons, selectedUnitUpgrades, false, selectedDetach, existingUnitCount);
            return unitConfig;
        }

        /// <summary>
        /// Gets adapted model count for a unit based on current limits.
        /// Returns null if limit is exhausted and unit should be skipped.
        /// </summary>
        private static int? GetAdaptedModelCount(Unit unit)
        {
            int currentModelsOfThisType = 0;
            int? maxLimit = null;

            // Check ModelType limit first (shared models)
            if (!string.IsNullOrEmpty(unit.ModelType))
            {
                maxLimit = unitsLimits.GetMaxLimitByModelType(unit.ModelType);
                if (maxLimit.HasValue)
                {
                    currentModelsOfThisType = currentRoster
                        .Where(unitConfig => unitConfig.Unit.ModelType == unit.ModelType)
                        .Sum(unitConfig => unitConfig.ModelCount);
                }
            }
            
            // If no ModelType limit, check unit-specific limit
            if (!maxLimit.HasValue)
            {
                maxLimit = unitsLimits.GetMaxLimit(unit.Name);
                currentModelsOfThisType = currentRoster
                    .Where(unitConfig => unitConfig.Unit.Name == unit.Name)
                    .Sum(unitConfig => unitConfig.ModelCount);
            }

            if (maxLimit.HasValue)
            {
                int remainingSlots = maxLimit.Value - currentModelsOfThisType;
                if (remainingSlots <= 0) return null; // Limit exhausted, skip unit

                // Return remaining slots as a cap; actual random pick happens in GetUnitconfig after bonus is applied
                int unitMin = unit.GetGlobalMinModels();
                if (remainingSlots < unitMin) return null; // Can't fit even a min-size unit
                return remainingSlots;
            }
            else
            {
                // No limit — return int.MaxValue so GetUnitconfig does uncapped random pick
                return int.MaxValue;
            }
        }

        private static bool CanLead(UnitConfiguration leader, Unit unit, UnitVariant variant)
        {
            return leader.EffectiveLead.Any(target =>
                unit.Name.Equals(target, StringComparison.InvariantCultureIgnoreCase) ||
                variant.Name.Equals(target, StringComparison.InvariantCultureIgnoreCase) ||
                unit.GetDisplayName(variant).Equals(target, StringComparison.InvariantCultureIgnoreCase));
        }

    private static Unit? GetRandomUnit(List<Unit> availableUnits)
        {
            if (availableUnits.Count == 0) return null;

            var mandatoryUnits = unitsLimits.Limits
                .Where(limit => limit.MinQuantity > 0 && availableUnits.Any(unit => UnitMatchesLimitName(unit, limit.ModelName)))
                .Select(limit => new
                {
                    Unit = availableUnits.First(unit => UnitMatchesLimitName(unit, limit.ModelName)),
                    Limit = limit
                })
                .Where(x => currentRoster
                    .Where(cfg =>
                        cfg.Unit.Name == x.Unit.Name ||
                        cfg.SelectedVariant.Name.Equals(x.Limit.ModelName, StringComparison.InvariantCultureIgnoreCase) ||
                        cfg.DisplayName.Equals(x.Limit.ModelName, StringComparison.InvariantCultureIgnoreCase))
                    .Sum(cfg => cfg.ModelCount) < x.Limit.MinQuantity)
                .Select(x => x.Unit)
                .ToList();

            if (mandatoryUnits.Count > 0)
            {
                return mandatoryUnits[random.Next(mandatoryUnits.Count)];
            }

            return availableUnits[random.Next(availableUnits.Count)];
        }

        private static bool UnitMatchesLimitName(Unit unit, string? modelName)
        {
            if (string.IsNullOrWhiteSpace(modelName))
            {
                return false;
            }

            if (unit.Name.Equals(modelName, StringComparison.InvariantCultureIgnoreCase))
            {
                return true;
            }

            if (unit.Variants == null)
            {
                return false;
            }

            return unit.Variants.Any(v =>
                v.Name.Equals(modelName, StringComparison.InvariantCultureIgnoreCase) ||
                $"{unit.Name} ({v.Name})".Equals(modelName, StringComparison.InvariantCultureIgnoreCase));
        }

        private static Dictionary<string, int> GetRandomWeapons(List<Weapon>? weapons, int modelCount)
        {
            var selectedWeapons = new Dictionary<string, int>();

            if (weapons != null && weapons.Count > 0)
            {
                foreach (var weapon in weapons)
                {
                    if (random.Next(0, 2) == 1)
                    {
                        int resolvedMax = weapon.ResolveMaxCount(modelCount);
                        int weaponCount = random.Next(weapon.MinCount, resolvedMax + 1);
                        if (weaponCount > 0)
                        {
                            selectedWeapons[weapon.Name] = weaponCount;

                            if (weapon.Upgrades != null)
                            {
                                foreach (var upgrade in weapon.Upgrades)
                                {
                                    if (random.Next(0, 2) == 1)
                                    {
                                        selectedWeapons[upgrade.Name] = 1;
                                    }
                                }
                            }
                        }
                    }
                }
            }

            return selectedWeapons;
        }

    private static Dictionary<string, int> GetRandomUnitUpgrades(List<Upgrade>? upgrades)
        {
            var selectedUpgrades = new Dictionary<string, int>();

            if (upgrades != null)
            {
                foreach (var upgrade in upgrades)
                {
                    int upgradeCount = random.Next(upgrade.MinCount, upgrade.MaxCount + 1);
                    if (upgradeCount > 0)
                    {
                        selectedUpgrades[upgrade.Name] = upgradeCount;
                    }
                }
            }

            return selectedUpgrades;
        }

    private static Dictionary<string, int> GetRandomDetachUpgrades(Detach detach)
        {
            var selectedUpgrades = new Dictionary<string, int>();
            int upgradesAdded = 0;

            // можно добавлять только те апгреды которые ещё не добавлены в ростер
            var allSelectedUpgradeKeys = currentRoster.SelectMany(unitConfig => unitConfig.SelectedUpgrades.Keys).ToList();

            var filteredUpgrades = detach.Upgrades.Where(upgrade => !allSelectedUpgradeKeys.Contains(upgrade.Name)).ToList();
            filteredUpgrades.Shuffle();


            foreach (var upgrade in filteredUpgrades)
            {
                if (upgradesAdded >= detach.MaxDetachUpgrades) break;

                if (random.Next(0, 2) == 1)
                {
                    int upgradeCount = random.Next(1, upgrade.MaxCount + 1);
                    if (upgradeCount > 0)
                    {
                        selectedUpgrades[upgrade.Name] = upgradeCount;
                        upgradesAdded++;
                    }
                }
            }

            return selectedUpgrades;
        }

    private static Detach? ChooseRandomDetach(List<Detach> detachments)
        {
            if (detachments == null || detachments.Count == 0) return null;
            return detachments[random.Next(detachments.Count)];
        }

        private static Detach? ChooseDetachForUnit(List<Detach> selectedDetaches)
        {
            if (selectedDetaches == null || selectedDetaches.Count == 0)
            {
                return null;
            }

            return selectedDetaches[random.Next(selectedDetaches.Count)];
        }

        private static List<Detach> SelectDetachmentsForRoster(
            List<Detach> availableDetachments,
            bool allowMultiDetach,
            int maxDetachmentPoints,
            double multiDetachChance)
        {
            if (availableDetachments == null || availableDetachments.Count == 0)
            {
                return new List<Detach>();
            }

            if (!allowMultiDetach || maxDetachmentPoints <= 0)
            {
                var singleDetach = ChooseRandomDetach(availableDetachments);
                return singleDetach != null ? new List<Detach> { singleDetach } : new List<Detach>();
            }

            var pricedDetachments = availableDetachments
                .Where(d => d.GetDetachmentCost().HasValue)
                .Where(d => d.GetDetachmentCost()!.Value > 0)
                .Where(d => d.GetDetachmentCost()!.Value <= maxDetachmentPoints)
                .ToList();

            if (pricedDetachments.Count == 0)
            {
                var singleDetach = ChooseRandomDetach(availableDetachments);
                return singleDetach != null ? new List<Detach> { singleDetach } : new List<Detach>();
            }

            pricedDetachments.Shuffle();
            var selected = new List<Detach> { pricedDetachments[0] };
            int totalDetachmentPoints = pricedDetachments[0].GetDetachmentCost()!.Value;

            bool wantsMultipleDetachments =
                pricedDetachments.Count > 1 && random.NextDouble() < Math.Clamp(multiDetachChance, 0.0, 1.0);
            if (!wantsMultipleDetachments)
            {
                return selected;
            }

            for (int i = 1; i < pricedDetachments.Count; i++)
            {
                var candidate = pricedDetachments[i];
                int candidateCost = candidate.GetDetachmentCost()!.Value;

                if (totalDetachmentPoints + candidateCost > maxDetachmentPoints)
                {
                    continue;
                }

                if (random.Next(0, 2) == 0)
                {
                    continue;
                }

                selected.Add(candidate);
                totalDetachmentPoints += candidateCost;

                if (totalDetachmentPoints == maxDetachmentPoints)
                {
                    break;
                }
            }

            return selected;
        }
    }

    static class Extensions
    {
        private static Random rng = new Random();

        public static void Shuffle<T>(this List<T> list)
        {
            int n = list.Count;
            while (n > 1)
            {
                int k = rng.Next(n--);
                T temp = list[n];
                list[n] = list[k];
                list[k] = temp;
            }
        }
    }
}
