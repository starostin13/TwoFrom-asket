# ArmyGeneratorMaui

Use **Upload the file** to select a faction JSON file in the same format as the console application. The faction and unit list are saved locally and restored on the next launch. The list shows each unit or variant at its minimum model count and base price; the full JSON is retained separately.

Each unit starts with an available count of three. Swipe left or press **+** to increase it, and swipe right or press **−** to decrease it to a minimum of zero. The buttons are hidden in fullscreen on touch-capable devices and visible otherwise; on Android, the normal activity mode counts as fullscreen and split-screen counts as windowed. Counts are saved with the faction and restored on launch. For supported non-JSON factions, each generated roster respects these counts without consuming the saved inventory.

Select a faction, set the points limit and choose **Generate** to produce three rosters using the same generator as the console application. The available counts limit the number of unit instances (including variants and attached units), not the number of models. MAUI uses these counts instead of `ModelLimits.json`; the saved counts are not consumed by generation. Selected detachments, unit sizes, experience, weapons and upgrades are shown with the generated rosters.

Imported Munitorum units may include `SubsequentModelCosts`, a model-count-to-points table for the second and later copies of a unit. The first copy uses the normal price; sizes without a subsequent price also use the normal price. Fixed-size units imported as one model use `1` as the table key. Variants inherit this table from their unit unless they provide their own.
