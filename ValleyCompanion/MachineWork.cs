using StardewValley;
using StardewValley.GameData.Machines;
using StardewValley.Inventories;
using StardewValley.Objects;
using StardewValley.TerrainFeatures;
using SObject = StardewValley.Object;

namespace ValleyCompanion;

internal sealed partial class SupplyAutomation
{
    internal static bool IsFurnace(SObject machine) => machine.QualifiedItemId is "(BC)13" or "(BC)HeavyFurnace";
    internal static bool IsProcessor(SObject machine) => machine.QualifiedItemId is
        "(BC)16" or "(BC)24" or "(BC)17" or "(BC)19" or "(BC)12" or "(BC)15" or "(BC)Dehydrator" or "(BC)20" or "(BC)114";

    private void RunMachines()
    {
        var furnaces = new List<SObject>();
        var processors = new List<SObject>();
        var collectors = new List<SObject>();
        Utility.ForEachLocation(location =>
        {
            foreach (var machine in location.Objects.Values)
            {
                if (mod.Config.AutoSmelt && IsFurnace(machine)) furnaces.Add(machine);
                else if (mod.Config.AutoProcessMachines && IsProcessor(machine)) processors.Add(machine);
                else if (mod.Config.CollectMachineGoods && CanCollect(machine)) collectors.Add(machine);
            }
            return true;
        });
        WorkFurnaces(furnaces);
        WorkProcessors(processors);
        int collected = collectors.Sum(CollectReady);
        if (collected > 0) mod.Automation.Record($"Collected {collected} ready machine goods into shared storage.");
    }

    internal bool WorkFurnaces(List<SObject> furnaces)
    {
        int started = 0, stored = 0;
        foreach (var furnace in furnaces)
        {
            if (!IsFurnace(furnace) || furnace.isTemporarilyInvisible) continue;
            stored += StoreOutput(furnace);
            if (furnace.heldObject.Value != null || furnace.MinutesUntilReady > 0) continue;
            var stock = Stock().Where(s => AllowsMachineIO(s.Chest, "TakeItems") && s.Item.Quality == 0).ToArray();
            var fuel = stock.Where(s => s.Item.ItemId == "382" && !BundleNeeds(s.Item)).ToArray();
            if (fuel.Length == 0) continue;
            foreach (var metal in Metals)
            {
                if (!mod.Config.ContinuousSmelting)
                {
                    long pending = furnaces.Where(f => f.heldObject.Value?.ItemId == metal.Bar).Sum(f => (long)f.heldObject.Value.Stack);
                    if (Total(metal.Bar) + pending >= mod.Config.BarStockTarget) continue;
                }
                var ore = stock.Where(s => s.Item.ItemId == metal.Ore && !BundleNeeds(s.Item)).ToArray();
                if (!Load(furnace, ore, 0, fuel)) continue;
                started++;
                break;
            }
        }
        if (stored + started > 0) mod.Automation.Record($"Furnaces started {started} batches and stored {stored} finished bars.");
        return stored + started > 0;
    }

    internal bool WorkProcessors(List<SObject> machines)
    {
        int started = 0, stored = 0;
        foreach (var machine in machines)
        {
            if (!IsProcessor(machine) || machine.isTemporarilyInvisible) continue;
            stored += StoreOutput(machine);
            if (machine.heldObject.Value != null || machine.MinutesUntilReady > 0) continue;
            if (machine.ItemId == "114" && Total("382") >= 20) continue;

            var candidates = Stock().Where(s => AllowsMachineIO(s.Chest, "TakeItems") && Accepts(machine.ItemId, s.Item))
                .OrderBy(s => s.Item.Quality).ThenBy(s => s.Item.Price)
                .Where(s => !BundleNeeds(s.Item)).ToArray();
            // Native rules decide which inputs work and how many are required.
            foreach (var group in candidates.GroupBy(s => (s.Item.QualifiedItemId, s.Item.Quality)))
            {
                var first = group.First().Item;
                var matching = group.Where(s => ReferenceEquals(s.Item, first) || first.canStackWith(s.Item)).ToArray();
                int reserve = machine.ItemId switch
                {
                    "114" => 50,
                    "12" or "15" or "Dehydrator" => mod.Config.ProduceReserve,
                    "19" when first.ItemId != "430" => mod.Config.ProduceReserve,
                    _ => 0
                };
                if (!Load(machine, matching, reserve, Array.Empty<Stack>())) continue;
                started++;
                break;
            }
        }
        if (stored + started > 0) mod.Automation.Record($"Processors started {started} batches and stored {stored} finished items.");
        return stored + started > 0;
    }

    internal static bool AllowsMachineIO(Chest chest, string preference) =>
        !chest.modData.TryGetValue("Pathoschild.Automate/" + preference, out var value)
        || !string.Equals(value, "Disable", StringComparison.OrdinalIgnoreCase);

    private static bool Accepts(string machineId, SObject item) => machineId switch
    {
        "16" => item.Category == -6,
        "24" => item.ItemId is "174" or "176" or "180" or "182" or "442",
        "17" => item.ItemId == "440",
        "19" => item.ItemId is "430" or "270" or "421",
        "12" or "15" => item.Category is -75 or -79 || item.ItemId is "433" or "815" or "812",
        "Dehydrator" => item.Category == -79 || item.HasContextTag("edible_mushroom"),
        "20" => item.ItemId is "168" or "169" or "170" or "171" or "172",
        "114" => item.ItemId == "388",
        _ => false
    };

    private static bool Load(SObject machine, Stack[] inputs, int reserve, Stack[] fuel)
    {
        if (inputs.Length == 0 || SObject.autoLoadFrom != null || machine.GetMachineData() is not { } data) return false;
        var stage = new Inventory();
        int offered = Stage(stage, inputs, reserve);
        if (offered == 0) return false;
        var input = stage[0];
        int coal = fuel.Length == 0 ? 0 : Stage(stage, fuel, 0);
        SObject.autoLoadFrom = stage;
        try { return machine.PlaceInMachine(data, input, false, Game1.player, false, false); }
        finally
        {
            SObject.autoLoadFrom = null;
            Charge(inputs, offered - stage.CountId(input.QualifiedItemId));
            if (coal > 0) Charge(fuel, coal - stage.CountId("(O)382"));
        }
    }

    private static int Stage(Inventory stage, Stack[] sources, int reserve)
    {
        long available = sources.Sum(s => (long)s.Item.Stack) - reserve;
        if (available <= 0) return 0;
        var copy = sources[0].Item.getOne();
        copy.Stack = (int)Math.Min(copy.maximumStackSize(), available);
        stage.Add(copy);
        return copy.Stack;
    }

    private static void Charge(Stack[] parts, int count)
    {
        foreach (var part in parts)
        {
            if (count <= 0) break;
            int take = Math.Min(part.Item.Stack, count);
            part.Take(take);
            count -= take;
        }
    }

    private static bool CanCollect(SObject machine)
    {
        if (machine.isTemporarilyInvisible || machine is Chest) return false;
        if (machine.QualifiedItemId == "(BC)165" && machine.heldObject.Value is Chest bin) return !bin.isEmpty();
        if (!machine.readyForHarvest.Value || machine.heldObject.Value == null) return false;
        if (machine is CrabPot) return true;
        if (machine is Cask) return machine.heldObject.Value.Quality >= 4;
        return machine.GetType() == typeof(SObject) && (machine.IsTapper() || machine.GetMachineData() is { IsIncubator: false });
    }

    internal int CollectReady(SObject machine)
    {
        if (!CanCollect(machine)) return 0;
        if (machine.QualifiedItemId == "(BC)165" && machine.heldObject.Value is Chest bin)
        {
            if (bin.GetMutex().IsLocked()) return 0;
            int total = 0;
            foreach (var item in bin.Items.Where(i => i != null).ToArray())
                total += Store(item, count =>
                {
                    int slot = bin.Items.IndexOf(item);
                    bin.Items[slot] = item.ConsumeStack(count);
                });
            bin.Items.RemoveEmptySlots();
            machine.showNextIndex.Value = !bin.isEmpty();
            return total;
        }
        if (machine is CrabPot pot) return CollectCatch(pot);
        return StoreOutput(machine);
    }

    private Chest[] Destinations(Item product) => chests
        .Where(c => SmartStorage.IsOrdinary(c) && AllowsMachineIO(c, "StoreItems"))
        .OrderByDescending(c => c.Items.Any(i => i != null && i.canStackWith(product)))
        .ThenByDescending(c => c.modData.TryGetValue(SmartStorage.RoleKey, out var role) && role == SmartStorage.Category(product)).ToArray();

    private bool Fits(Item item, int count)
    {
        long space = 0;
        foreach (var chest in Destinations(item))
        {
            space += (long)Math.Max(0, chest.GetActualCapacity() - chest.Items.Count(i => i != null)) * item.maximumStackSize();
            space += chest.Items.Where(i => i != null && i.canStackWith(item)).Sum(i => (long)i.maximumStackSize() - i.Stack);
            if (space >= count) return true;
        }
        return false;
    }

    private int Store(Item item, Action<int> accept)
    {
        int left = item.Stack, stored = 0;
        foreach (var chest in Destinations(item))
        {
            Item copy = item.getOne();
            copy.Stack = left;
            int accepted = left - (chest.addItem(copy)?.Stack ?? 0);
            if (accepted <= 0) continue;
            left -= accepted;
            stored += accepted;
            accept(accepted);
            mod.Journal?.Note(item, accepted, false);
            if (left == 0) break;
        }
        return stored;
    }

    private int StoreOutput(SObject machine)
    {
        if (!machine.readyForHarvest.Value || machine.heldObject.Value is not { } original) return 0;
        var data = machine.GetMachineData();
        var rule = data?.OutputRules?.FirstOrDefault(r => r.Id == machine.lastOutputRuleId.Value);
        var product = original;
        if (rule?.RecalculateOnCollect == true && data != null)
        {
            // Harvest-time variants (e.g. flower honey) must be transferred in one piece.
            machine.heldObject.Value = null;
            try { machine.OutputMachine(data, rule, machine.lastInputItem.Value, Game1.player, machine.Location, false, true);
                product = machine.heldObject.Value ?? original; }
            finally { machine.heldObject.Value = original; }
            if (!Fits(product, product.Stack)) return 0;
        }
        return Store(product, accepted =>
        {
            bool done = accepted == product.Stack;
            MachineDataUtility.UpdateStats(data?.StatsToIncrementWhenHarvested, product, accepted);
            if (!done) { product.Stack -= accepted; machine.heldObject.Value = product; return; }
            machine.heldObject.Value = null;
            machine.readyForHarvest.Value = false;
            machine.showNextIndex.Value = false;
            machine.ResetParentSheetIndex();
            if (data != null && MachineDataUtility.TryGetMachineOutputRule(machine, data, MachineOutputTrigger.OutputCollected,
                    product.getOne(), Game1.player, machine.Location, out var next, out _, out _, out _))
                machine.OutputMachine(data, next, machine.lastInputItem.Value, Game1.player, machine.Location, false);
            if (machine.IsTapper() && machine.Location.terrainFeatures.TryGetValue(machine.TileLocation, out var feature) && feature is Tree tree)
                tree.UpdateTapperProduct(machine, product);
            if (data?.ExperienceGainOnHarvest is string exp)
            {
                var values = exp.Split(' ', StringSplitOptions.RemoveEmptyEntries);
                for (int i = 0; i + 1 < values.Length; i += 2)
                {
                    int skill = Farmer.getSkillNumberFromName(values[i]);
                    if (skill >= 0 && int.TryParse(values[i + 1], out int amount)) Game1.player.gainExperience(skill, amount);
                }
            }
        });
    }

    private int CollectCatch(CrabPot pot)
    {
        if (pot.tileIndexToShow != 714 || pot.heldObject.Value is not { } catchItem) return 0;
        var player = Game1.player;
        var fish = (SObject)catchItem.getOne();
        fish.Stack = catchItem.Stack;
        const string prepared = "Owner.ValleyCompanion/PreparedCrabCatch";
        if (!pot.modData.ContainsKey(prepared) && player.stats.Get("Book_Crabbing") != 0 &&
            Utility.CreateDaySaveRandom(Game1.uniqueIDForThisGame, Game1.stats.DaysPlayed * 77, pot.TileLocation.X * 777f + pot.TileLocation.Y).NextDouble() < .25)
            fish.Stack *= 2;
        if (!Fits(fish, fish.Stack)) return 0;
        int left = fish.Stack;
        int stored = Store(fish, accepted =>
        {
            left -= accepted;
            if (left > 0)
            {
                catchItem.Stack = left;
                pot.modData[prepared] = "true";
                return;
            }
            pot.heldObject.Value = null;
            pot.readyForHarvest.Value = false;
            pot.tileIndexToShow = 710;
            pot.bait.Value = null;
            pot.lidFlapping = true;
            pot.lidFlapTimer = 60;
            pot.modData.Remove(prepared);
        });
        if (stored == 0) return 0;
        if (DataLoader.Fish(Game1.content).TryGetValue(fish.ItemId, out var row))
        {
            var fields = row.Split('/');
            int min = ArgUtility.GetInt(fields, 5, 1), max = ArgUtility.GetInt(fields, 6, 10);
            player.caughtFish(fish.QualifiedItemId, Game1.random.Next(min, Math.Max(min, max) + 1), false, stored);
        }
        if (left == 0) player.gainExperience(Farmer.fishingSkill, 5);
        return stored;
    }
}
