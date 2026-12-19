using Microsoft.Xna.Framework;
using StardewModdingAPI;
using StardewValley;
using StardewValley.Locations;
using StardewValley.Menus;
using StardewValley.Objects;

namespace ValleyCompanion;

public interface IAutomateView
{
    IDictionary<Vector2, int> GetMachineStates(GameLocation location, Rectangle tileArea);
}

internal sealed class SmartStorage
{
    internal const string RoleKey = "Owner.ValleyCompanion/StorageCategory";
    private const string NameKey = "Pathoschild.ChestsAnywhere/Name";
    private const string GroupKey = "Pathoschild.ChestsAnywhere/Category";
    private readonly ModEntry mod;
    private readonly Action<string> record;
    private IAutomateView? automate;
    private bool automateInstalled;
    internal List<string> LastReport { get; private set; } = new() { "Storage will be checked a few seconds after loading your farm." };

    internal SmartStorage(ModEntry mod, Action<string> record) { this.mod = mod; this.record = record; }
    internal void Initialize()
    {
        automateInstalled = mod.Helper.ModRegistry.IsLoaded("Pathoschild.Automate");
        automate = mod.Helper.ModRegistry.GetApi<IAutomateView>("Pathoschild.Automate");
    }

    internal static string Category(Item item) => item.Category switch
    {
        -4 or -21 or -22 => "Fishing",
        -5 or -6 or -17 or -18 or -26 => "Animal & Artisan",
        -7 => "Food",
        -74 or -19 => "Seeds & Garden",
        -75 or -79 or -80 or -81 => "Crops & Forage",
        -2 or -12 or -15 or -16 or -28 => "Materials",
        _ => "Gear & Misc"
    };

    internal static bool IsOrdinary(Chest chest)
    {
        if (!chest.playerChest.Value || chest.fridge.Value || chest.giftbox.Value
            || chest.SpecialChestType is not (Chest.SpecialChestTypes.None or Chest.SpecialChestTypes.BigChest)
            || chest.GetMutex().IsLocked()) return false;
        string name = chest.modData.TryGetValue(NameKey, out string? n) ? n.Trim() : "";
        return !name.StartsWith("Keep:", StringComparison.OrdinalIgnoreCase)
            && !name.StartsWith("Manual:", StringComparison.OrdinalIgnoreCase);
    }

    private void Assign(Chest chest, string category)
    {
        if (chest.modData.TryGetValue(RoleKey, out string? previous) && previous == category) return;
        chest.modData[RoleKey] = category;
        if (!chest.modData.TryGetValue(GroupKey, out var groupName) || groupName.StartsWith("Auto: ") || string.IsNullOrWhiteSpace(groupName))
            chest.modData[GroupKey] = "Auto: " + category;
        if (!chest.modData.TryGetValue(NameKey, out string? name) || string.IsNullOrWhiteSpace(name) || name.StartsWith("VC: "))
            chest.modData[NameKey] = "VC: " + category;
    }

    internal int Sort()
    {
        if (Context.IsMultiplayer || !Context.IsMainPlayer) return 0;
        if (automateInstalled && automate == null)
        {
            LastReport = new() { "Sorting paused: Automate's storage protection API is unavailable." };
            return 0;
        }
        var loose = new List<Chest>();
        int moved = 0, networks = 0;
        Utility.ForEachLocation(location =>
        {
            var ordinary = location.Objects.Pairs.Where(p => p.Value is Chest c && CanRoute(c))
                .OrderBy(p => p.Key.Y).ThenBy(p => p.Key.X).ToDictionary(p => p.Key, p => (Chest)p.Value);
            if (ordinary.Count == 0 || location.Map?.Layers.Count is not > 0) return true;
            var layer = location.Map.Layers[0];
            var machines = automate?.GetMachineStates(location, new Rectangle(0, 0, layer.LayerWidth, layer.LayerHeight)).Keys.ToHashSet() ?? new();
            foreach (var pair in location.Objects.Pairs)
                if (SupplyAutomation.IsProcessor(pair.Value) || SupplyAutomation.IsFurnace(pair.Value)) machines.Add(pair.Key);

            // Only move items within one touching production line. Unattached
            // chests share category shelves across locations. Reserved chests never bridge groups.
            foreach (var (group, connected) in ChestNetworks.Find(
                ordinary, machines, static (tile, dx, dy) => tile + new Vector2(dx, dy)))
            {
                if (connected)
                {
                    networks++;
                    moved += SortChests(group);
                }
                else loose.AddRange(group);
            }
            return true;
        });
        moved += SortChests(loose);
        LastReport = new() { $"{loose.Count} shared category chests and {networks} separate machine groups." };
        if (moved > 0) record($"Organized {moved} items into category chests.");
        return moved;
    }

    internal static bool CanRoute(Chest chest) => IsOrdinary(chest)
        && !chest.modData.ContainsKey("Pathoschild.Automate/StoreItems")
        && !chest.modData.ContainsKey("Pathoschild.Automate/TakeItems");

    internal int SortChests(List<Chest> candidates)
    {
        var chests = candidates.Where(CanRoute).Distinct().ToList();
        var assigned = chests.Where(c => c.modData.ContainsKey(RoleKey)).Select(c => c.modData[RoleKey]).ToHashSet();
        foreach (Chest chest in chests)
        {
            if (chest.modData.ContainsKey(RoleKey)) continue;
            string? dominant = chest.Items.Where(i => i != null).GroupBy(Category)
                .OrderBy(g => assigned.Contains(g.Key)).ThenByDescending(g => g.Count()).ThenBy(g => g.Key).FirstOrDefault()?.Key;
            if (dominant != null) { Assign(chest, dominant); assigned.Add(dominant); }
        }
        int moved = 0;
        foreach (Chest source in chests)
        {
            foreach (Item item in source.Items.Where(i => i != null).ToArray())
            {
                string role = Category(item);
                if (source.modData.TryGetValue(RoleKey, out string? sourceRole) && sourceRole == role) continue;
                var targets = chests.Where(c => c != source && c.modData.TryGetValue(RoleKey, out string? r) && r == role).ToList();
                // An empty chest may be repurposed when its former category has no stock.
                var spare = chests.FirstOrDefault(c => c != source && !targets.Contains(c) && !c.Items.Any(i => i != null));
                if (spare != null) targets.Add(spare);
                foreach (Chest target in targets)
                {
                    if (target == spare) Assign(target, role);
                    int before = item.Stack;
                    // addItem retains item identity/modData and returns any overflow.
                    Item? leftover = target.addItem(item);
                    if (leftover == null)
                    {
                        source.Items.Remove(item);
                        moved += before;
                        break;
                    }
                    moved += before - leftover.Stack;
                }
            }
            source.Items.RemoveEmptySlots();
        }
        foreach (Chest chest in chests) ItemGrabMenu.organizeItemsInList(chest.Items);
        return moved;
    }
}
