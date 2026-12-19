using Microsoft.Xna.Framework;
using StardewModdingAPI;
using StardewValley;
using StardewValley.Objects;

namespace ValleyCompanion;

internal sealed class SharedStorage
{
    internal sealed record Container(Chest Chest, GameLocation Location, Vector2 Tile, bool Production);
    internal sealed record StoredPart(Container Container, Item Item);
    internal sealed class Group
    {
        internal Item Sample { get; }
        internal List<StoredPart> Parts { get; } = new();
        internal int Count => Parts.Sum(p => p.Item.Stack);
        internal string Category => SmartStorage.Category(Sample);
        internal Group(Item sample) { Sample = sample; }
    }
    internal Func<int>? Organizer { get; set; }
    private IAutomateView? automate;
    internal void Initialize(IModHelper helper) => automate = helper.ModRegistry.GetApi<IAutomateView>("Pathoschild.Automate");

    internal static bool IsEligible(Chest chest) => chest.playerChest.Value && !chest.fridge.Value && !chest.giftbox.Value
        && chest.SpecialChestType is Chest.SpecialChestTypes.None or Chest.SpecialChestTypes.BigChest
        && (!chest.GetMutex().IsLocked() || chest.GetMutex().IsLockHeld());

    internal static List<Chest> SupplyChests()
    {
        var result = new HashSet<Chest>();
        Utility.ForEachLocation(location =>
        {
            foreach (var chest in location.Objects.Values.OfType<Chest>())
                if (SmartStorage.IsOrdinary(chest)) result.Add(chest);
            return true;
        });
        return result.ToList();
    }

    internal static bool Equip(Group group, Farmer player)
    {
        var part = group.Parts.FirstOrDefault(p => IsEligible(p.Container.Chest) && p.Container.Chest.Items.Contains(p.Item));
        if (part == null || player.CurrentToolIndex < 0 || player.CurrentToolIndex >= player.Items.Count) return false;
        var inventory = part.Container.Chest.Items;
        int index = inventory.IndexOf(part.Item);
        Item previous = player.Items[player.CurrentToolIndex];
        player.Items[player.CurrentToolIndex] = part.Item;
        inventory[index] = previous;
        inventory.RemoveEmptySlots();
        return true;
    }

    internal List<Container> FindChests()
    {
        var result = new List<Container>();
        var seen = new HashSet<Chest>();
        Utility.ForEachLocation(location =>
        {
            var objects = location.Objects.Pairs.ToDictionary(p => p.Key, p => p.Value);
            var production = objects.Where(p => p.Value is not Chest && p.Value.bigCraftable.Value).Select(p => p.Key).ToHashSet();
            if (automate != null && location.Map?.Layers.Count > 0)
                production.UnionWith(automate.GetMachineStates(location,
                    new Rectangle(0, 0, location.Map.Layers[0].LayerWidth, location.Map.Layers[0].LayerHeight)).Keys);
            var queue = new Queue<Vector2>(production);
            while (queue.TryDequeue(out Vector2 tile))
                foreach (Vector2 delta in new[] { new Vector2(1, 0), new Vector2(-1, 0), new Vector2(0, 1), new Vector2(0, -1) })
                {
                    Vector2 next = tile + delta;
                    if (objects.ContainsKey(next) && production.Add(next)) queue.Enqueue(next);
                }
            foreach (var pair in objects.OrderBy(p => p.Key.Y).ThenBy(p => p.Key.X))
                if (pair.Value is Chest chest && IsEligible(chest) && seen.Add(chest))
                    result.Add(new(chest, location, pair.Key, production.Contains(pair.Key)));
            return true;
        });
        return result.OrderBy(c => c.Location.NameOrUniqueName).ThenBy(c => c.Tile.Y).ThenBy(c => c.Tile.X).ToList();
    }

    internal static List<Group> GroupItems(IEnumerable<Container> containers, string category = "All", string search = "")
    {
        var groups = new List<Group>();
        foreach (var container in containers)
            foreach (Item item in container.Chest.Items.Where(i => i != null && i.Stack > 0))
            {
                if (category != "All" && SmartStorage.Category(item) != category) continue;
                if (!string.IsNullOrWhiteSpace(search) && !item.DisplayName.Contains(search, StringComparison.OrdinalIgnoreCase)
                    && !SmartStorage.Category(item).Contains(search, StringComparison.OrdinalIgnoreCase)
                    && !ChestLabel(container).Contains(search, StringComparison.OrdinalIgnoreCase)) continue;
                Group? group = item.maximumStackSize() > 1
                    ? groups.FirstOrDefault(g => g.Sample.canStackWith(item)) : null;
                if (group == null) { group = new Group(item); groups.Add(group); }
                group.Parts.Add(new(container, item));
            }
        return groups.OrderBy(g => g.Category).ThenBy(g => g.Sample.DisplayName).ThenByDescending(g => g.Sample.Quality).ToList();
    }

    internal static int Withdraw(Group group, Farmer player, bool one)
    {
        int wanted = one ? 1 : Math.Min(group.Count, Math.Max(1, group.Sample.maximumStackSize()));
        int moved = 0;
        foreach (var part in group.Parts.ToArray())
        {
            if (!IsEligible(part.Container.Chest) || !part.Container.Chest.Items.Contains(part.Item)) continue;
            int amount = Math.Min(wanted - moved, part.Item.Stack);
            if (amount <= 0) break;
            Item copy = part.Item.getOne(); copy.Stack = amount;
            Item? remainder = player.addItemToInventory(copy);
            int accepted = amount - (remainder?.Stack ?? 0);
            if (accepted <= 0) break;
            // Some equipment has a fixed Stack property which ignores assignments.
            if (accepted >= part.Item.Stack) part.Container.Chest.Items.Remove(part.Item);
            else part.Item.Stack -= accepted;
            moved += accepted;
            if (accepted < amount || moved >= wanted) break;
        }
        return moved;
    }

    internal static int Deposit(List<Container> containers, Farmer player, int slot, bool one)
    {
        if (slot < 0 || slot >= player.Items.Count || player.Items[slot] is not Item source) return 0;
        int desired = one ? 1 : source.Stack;
        Item moving = source.getOne(); moving.Stack = desired;
        var targets = containers.Where(c => SmartStorage.CanRoute(c.Chest))
            .OrderByDescending(c => c.Chest.Items.Any(i => i != null && i.canStackWith(moving)))
            .ThenByDescending(c => c.Chest.modData.TryGetValue(SmartStorage.RoleKey, out var role) && role == SmartStorage.Category(source))
            .ThenBy(c => c.Production).ToArray();
        int left = desired;
        foreach (var target in targets)
        {
            Item? remainder = target.Chest.addItem(moving);
            left = remainder?.Stack ?? 0;
            if (left == 0) break;
            moving = remainder!;
        }
        int moved = desired - left;
        if (moved >= source.Stack) player.Items[slot] = null;
        else source.Stack -= moved;
        return moved;
    }

    internal static int QuickStack(List<Container> containers, Farmer player)
    {
        int moved = 0;
        // Keep the hotbar and all tools, equipment and quest items with the player.
        for (int slot = 12; slot < player.Items.Count; slot++)
            if (player.Items[slot] is StardewValley.Object item && !item.bigCraftable.Value && !item.questItem.Value
                && containers.Any(c => SmartStorage.CanRoute(c.Chest) && c.Chest.Items.Any(stored => stored != null && stored.canStackWith(item))))
                moved += Deposit(containers, player, slot, false);
        return moved;
    }

    internal static string ChestLabel(Container c)
    {
        string name = c.Chest.modData.TryGetValue("Pathoschild.ChestsAnywhere/Name", out var label) ? label : "Chest";
        return $"{name} @ {c.Location.DisplayName} ({c.Tile.X:0},{c.Tile.Y:0})";
    }

    internal List<string> Report(ModConfig config)
    {
        var chests = FindChests();
        var lines = new List<string>
        {
            "SHARED STORAGE",
            config.SharedStorageEnabled
                ? $"{config.StorageKey} opens searchable storage in single-player. Hover a stack to see its locations."
                : "Shared storage is disabled. You can still review the chest list here.",
            config.Enabled && config.SharedStorageEnabled
                ? "Left click moves a stack. Right click moves one. Quick stack skips your hotbar."
                : "Browsing this report leaves all items in place.",
            $"{chests.Count} linked chests / {chests.Sum(c => c.Chest.GetActualCapacity())} total slots.",
            ""
        };
        lines.AddRange(chests.Select(c => $"{ChestLabel(c)}: {c.Chest.Items.Count(i => i != null)}/{c.Chest.GetActualCapacity()} slots{(c.Production ? " - production connected" : "")}"));
        var machines = new List<StardewValley.Object>();
        Utility.ForEachLocation(location =>
        {
            machines.AddRange(location.Objects.Values.Where(o => SupplyAutomation.IsFurnace(o) || SupplyAutomation.IsProcessor(o)));
            return true;
        });
        lines.Add("");
        lines.Add("PROCESSING MACHINES");
        foreach (var group in machines.GroupBy(o => o.DisplayName).OrderBy(g => g.Key))
        {
            int ready = group.Count(o => o.readyForHarvest.Value);
            int working = group.Count(o => !o.readyForHarvest.Value && o.heldObject.Value != null);
            lines.Add($"{group.Key} - {working} working, {ready} ready, {group.Count() - ready - working} idle");
        }
        return lines;
    }
}
