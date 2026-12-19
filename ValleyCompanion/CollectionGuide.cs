using StardewValley;
using StardewValley.Locations;
using static ValleyCompanion.FarmJournal;

namespace ValleyCompanion;

internal static class CollectionGuide
{
    internal static LibraryMuseum Museum => (LibraryMuseum)Game1.getLocationFromName("ArchaeologyHouse");
    private static readonly Dictionary<string, string> Routes = new()
    {
        ["96"] = "Take a hoe to soft soil on Mines floor 15 or 95. Green slimes and cave bugs can also drop it.",
        ["97"] = "Hoe dirt on Mines floor 15 (floors 1-39), or hunt Dust Sprites and Frost Bats on floors 40-79.",
        ["98"] = "Take the elevator to floor 45 of the Mines and hunt blue slimes on the icy floors.",
        ["99"] = "Take the elevator to floor 95 of the Mines and hoe the dirt near the entrance.",
        ["107"] = "Hunt Pepper Rex on prehistoric Skull Cavern floors. Fishing treasure can also contain an egg.",
        ["114"] = "Hunt bugs and grubs in the early Mines. Donate the artifact to unlock the plantable seed recipe.",
        ["119"] = "Dig wiggling artifact spots in the Mountains or search fishing treasure chests.",
        ["122"] = "Hoe dirt on Mines floors 40-79, or ask Clint to open Magma Geodes, Omni Geodes or Artifact Troves.",
        ["579"] = "Hoe artifact spots in Cindersap Forest or town. Skeletons in the Mines can drop a scapula.",
        ["581"] = "Hoe artifact spots in the Mountains. Haunted Skulls can also drop a prehistoric skull.",
        ["582"] = "Hoe artifact spots in the Backwoods or on the beach. Haunted Skulls can also drop a skeletal hand.",
        ["580"] = "Hunt Pepper Rex on prehistoric Skull Cavern floors, or dig artifact spots by the Railroad.",
        ["583"] = "Hunt Pepper Rex on prehistoric Skull Cavern floors, or dig artifact spots in town.",
        ["584"] = "Hunt Pepper Rex on prehistoric Skull Cavern floors or break bone nodes at the island dig site.",
        ["585"] = "Hoe soft dirt in the Mines or look in fishing treasure chests.",
        ["108"] = "Try an Artifact Trove at Clint's, or hunt Shadow Brutes and Shadow Shamans in the deep Mines.",
        ["127"] = "Hoe soft dirt in the Mines. Check fishing treasure and artifact spots.",
        ["74"] = "Mine iridium nodes and mystic stones, or open Omni Geodes. Save a second shard for the desert.",
        ["60"] = "Mine emerald and gem nodes on deeper mine floors.",
        ["62"] = "Mine aquamarine nodes from Mines floor 40 downward.",
        ["64"] = "Mine ruby nodes on the deeper floors of the Mines.",
        ["66"] = "Mine amethyst nodes in the Mines.",
        ["68"] = "Mine topaz nodes in the Mines.",
        ["70"] = "Mine jade nodes from Mines floor 40 downward.",
        ["72"] = "Mine diamond nodes from Mines floor 50 downward.",
        ["80"] = "Pick up loose quartz on the ground in the Mines.",
        ["82"] = "Pick up Fire Quartz on the ground on Mines floors 80-119.",
        ["84"] = "Pick up Frozen Tears on the ground on Mines floors 40-79.",
        ["86"] = "Pick up Earth Crystals on the ground on Mines floors 1-39."
    };
    private static Dictionary<string, List<string>> FindGeodes()
    {
        var result = new Dictionary<string, List<string>>();
        foreach (var (id, data) in Game1.objectData)
        {
            if (id is not ("535" or "536" or "537" or "749" or "275") || data.GeodeDrops == null) continue;
            foreach (var drop in data.GeodeDrops)
            {
                var ids = (drop.RandomItemId ?? new()).Append(drop.ItemId).Where(i => !string.IsNullOrWhiteSpace(i));
                foreach (var entry in ids)
                {
                    string target = entry.StartsWith("(O)") ? entry[3..] : entry;
                    if (!Game1.objectData.ContainsKey(target)) continue;
                    if (!result.TryGetValue(target, out var geodes)) result[target] = geodes = new();
                    string name = ItemRegistry.GetDataOrErrorItem("(O)" + id).DisplayName;
                    if (!geodes.Contains(name)) geodes.Add(name);
                }
            }
        }
        return result;
    }
    private static string Route(string id, Dictionary<string, List<string>> geodes)
    {
        if (Routes.TryGetValue(id, out var hint)) return hint;
        var hints = new List<string>();
        if (Game1.objectData[id].ArtifactSpotChances is { Count: > 0 } spots)
        {
            var maps = spots.Where(p => p.Value > 0 && p.Key != "UndergroundMine").OrderByDescending(p => p.Value)
                .Select(p => Game1.getLocationFromName(p.Key)?.DisplayName ?? p.Key).Take(3).ToArray();
            if (maps.Length > 0) hints.Add("Hoe artifact spots in " + string.Join(", ", maps));
        }
        if (geodes.TryGetValue(id, out var sources)) hints.Add("Open " + string.Join(" / ", sources) + " at Clint's");
        return hints.Count > 0 ? string.Join(". ", hints) + "." : "Search this name with Shift+F1 for its detailed sources.";
    }
    internal static Page Exhibits()
    {
        var stock = Stock().Where(s => Plain(s.Item)).ToLookup(s => s.Item.QualifiedItemId);
        var geodes = FindGeodes();
        var plans = Plans();
        var entries = new List<(int Priority, Row Row)>();
        foreach (var id in ItemRegistry.RequireTypeDefinition("(O)").GetAllIds())
        {
            string qualified = "(O)" + id;
            bool scroll = id is "96" or "97" or "98" or "99";
            bool donated = LibraryMuseum.HasDonatedArtifact(qualified);
            if ((!scroll && donated) || !LibraryMuseum.IsItemSuitableForDonation(qualified, false)) continue;
            var slots = stock[qualified].ToList();
            int bag = slots.Where(s => s.Bag).Sum(s => s.Item.Stack), chests = slots.Where(s => !s.Bag).Sum(s => s.Item.Stack);
            bool usable = slots.Any(s => CanDonateOne(s.Item, slots, plans));
            var item = ItemRegistry.Create(qualified);
            string note = donated ? "On display" : bag + chests > 0 ? $"Bag {bag} / chests {chests}" : "Missing";
            string detail = donated ? "Gunther has this scroll." : !usable && bag + chests > 0 ? "Held for an unfinished Community Center bundle." : Route(id, geodes);
            entries.Add((scroll && !donated ? 0 : usable && !donated ? 1 : scroll ? 2 : 3,
                new($"{item.DisplayName}   |   {note}", detail, Donation: usable && !donated ? qualified : null, Icon: item)));
        }
        int scrolls = new[] { "96","97","98","99" }.Count(LibraryMuseum.HasDonatedArtifact);
        Utility.ForEachLocation(location =>
        {
            if (!location.IsOutdoors || !Game1.player.locationsVisited.Contains(location.Name)) return true;
            if (location.Name == "DesertFestival" && (Game1.season != Season.Spring || Game1.dayOfMonth is < 15 or > 17)) return true;
            var spots = location.Objects.Pairs.Where(p => p.Value.QualifiedItemId == "(O)590").Select(p => p.Key).OrderBy(p => p.Y).ThenBy(p => p.X).ToArray();
            if (spots.Length > 0)
                entries.Add((2, new($"Dig today: {location.DisplayName}   |   {spots.Length} spot(s)",
                    "Bring your hoe to " + string.Join(", ", spots.Take(5).Select(t => $"({t.X:0}, {t.Y:0})")) + ". Contents vary.")));
            return true;
        });
        string status = Game1.player.canUnderstandDwarves ? "Dwarvish unlocked" : scrolls == 4 ? "Collect the Translation Guide in Rewards" : $"Dwarf Scrolls {scrolls}/4";
        return new($"{Museum.museumPieces.Count()}/{LibraryMuseum.totalArtifacts} exhibits   |   {status}", entries.OrderBy(e => e.Priority).ThenBy(e => e.Row.Title).Select(e => e.Row).ToList());
    }
    internal static bool Donate(ModEntry mod, string id)
    {
        if (!mod.Journal.Enabled || !LibraryMuseum.IsItemSuitableForDonation(id)) return false;
        var plans = Plans();
        var matching = Stock().Where(s => s.Item.QualifiedItemId == id && Plain(s.Item)).ToList();
        var slot = matching.Where(s => CanDonateOne(s.Item, matching, plans))
            .OrderBy(s => s.Item.Quality).ThenBy(s => s.Bag).FirstOrDefault();
        return slot != null && Place(mod, Museum, slot.Item, () => slot.Take(1),
            $"Donated {slot.Item.DisplayName} from {(slot.Bag ? "your backpack" : "shared storage")} to the museum.");
    }
    private static bool CanDonateOne(Item item, List<Slot> matching, List<DailyAutomation.BundlePlan> plans)
    {
        int reserve = plans.Sum(p => p.Matcher.ingredients.Where(g => !g.completed && g.category != -1 &&
            p.Matcher.IsValidItemForThisIngredientDescription(item, g)).Sum(g => g.stack));
        return reserve == 0 || matching.Where(s => ReferenceEquals(s.Item, item) || item.canStackWith(s.Item)).Sum(s => (long)s.Item.Stack) > reserve;
    }
    internal static bool Place(ModEntry mod, LibraryMuseum museum, Item item, Action consume, string receipt)
    {
        if (!museum.isItemSuitableForDonation(item)) return false;
        var tile = museum.getFreeDonationSpot();
        if (!museum.isTileSuitableForMuseumPiece((int)tile.X, (int)tile.Y) || !museum.museumPieces.TryAdd(tile, item.ItemId)) return false;
        consume();
        Game1.player.completeQuest("24");
        Game1.stats.checkForArchaeologyAchievements();
        museum.getRewardsForPlayer(Game1.player);
        mod.Automation.Record(receipt);
        return true;
    }
    internal static Page BundleWatch()
    {
        var plans = Plans();
        var stock = Stock().Where(s => Plain(s.Item)).ToArray();
        var center = (CommunityCenter)Game1.getLocationFromName("CommunityCenter");
        var rows = new List<(int Priority, Row Row)>();
        foreach (var plan in plans)
        {
            int remaining = plan.Required - center.bundles[plan.Id].Count(x => x);
            foreach (var g in plan.Matcher.ingredients.Where(g => !g.completed))
            {
                if (g.category == -1)
                {
                    rows.Add((4, new($"{plan.Name}   |   {g.stack:N0}g", "Set aside the gold and pay at the Vault.")));
                    continue;
                }
                int owned = stock.Where(s => plan.Matcher.IsValidItemForThisIngredientDescription(s.Item, g)).Sum(s => s.Item.Stack);
                string id = g.id ?? "";
                var item = g.category.HasValue ? null : ItemRegistry.Create(id, allowNull: true);
                string name = item?.DisplayName ?? $"Category {g.category}";
                if (g.preservesId != null) name += " (" + ItemRegistry.GetDataOrErrorItem(g.preservesId).DisplayName + ")";
                bool ready = owned >= g.stack;
                string hint = ready ? (center.shouldNoteAppearInArea(plan.Area) ? "Ready for donation." : "Keep until this room opens.") : "Find " + (g.stack - owned) + " more.";
                int priority = ready ? 0 : 3;
                var crop = Game1.cropData.Values.Where(c => c.Seasons.Contains(Game1.season) && item != null && ItemRegistry.HasItemId(item, c.HarvestItemId))
                    .OrderBy(c => c.DaysInPhase.Sum()).FirstOrDefault();
                if (!ready && crop != null)
                {
                    int days = crop.DaysInPhase.Sum();
                    bool continues = crop.Seasons.Contains((Season)(((int)Game1.season + 1) % 4));
                    int last = 28 - days;
                    hint += continues ? $" In season. First harvest in {days} days." : Game1.dayOfMonth <= last ?
                        $" Sow by day {last} at normal speed." : " Late for new seeds outdoors. Check planted crops, greenhouse or cart.";
                    priority = 1;
                }
                if (!ready && item != null)
                {
                    string? fish = item.ItemId switch
                    {
                        "140" => "Walleye: rainy fall days, noon to 2am in the forest pond, rivers or mountain lake.",
                        "148" => "Eel: fish the ocean in spring or fall rain, 4pm to 2am.",
                        "128" => "Pufferfish: fish the beach on a sunny summer day, noon to 4pm.",
                        "698" => "Sturgeon: fish the mountain lake in summer or winter, 6am to 7pm.",
                        "143" => "Catfish: fish the town or forest river in spring or fall rain, 6am to midnight.",
                        "706" => "Shad: fish a river on a rainy spring, summer or fall day after 9am.",
                        _ => null
                    };
                    if (fish != null) hint += " " + fish;
                }
                string quality = g.quality switch { 1 => " (silver+)", 2 => " (gold+)", 4 => " (iridium)", _ => "" };
                rows.Add((priority, new($"{name}{quality}   {owned}/{g.stack}   |   {plan.Name}", $"{hint} {remaining} slot(s) left in this bundle.", Icon: item)));
            }
        }
        return new(plans.Count == 0 ? "No unfinished Community Center bundles on this route." :
            $"{plans.Count} unfinished bundles   |   Ready items and seasonal crops first   |   Quality included",
            rows.OrderBy(p => p.Priority).ThenBy(p => p.Row.Title).Select(p => p.Row).ToList());
    }
    internal static Page Money(FarmJournal journal)
    {
        var stock = Stock();
        int Count(params string[] ids) => stock.Where(s => Plain(s.Item) && ids.Contains(s.Item.ItemId)).Sum(s => s.Item.Stack);
        int Price(string id) => ItemRegistry.Create("(O)" + id).sellToStorePrice(Game1.player.UniqueMultiplayerID);
        long bin = EasyShipping.Estimate(Game1.player);
        int bars = Count("337"), ore = Count("386"), coal = Count("382"), batches = Math.Min(ore / 5, coal);
        int raw = Price("386") * 5 + Price("382"), bar = Price("337");
        int jade = Count("70"), ruby = Count("64"), omni = Count("749"), quartz = Count("80");
        int food = stock.Where(s => Plain(s.Item) && CavernAssist.IsSnack(s.Item.ItemId)).Sum(s => s.Item.Stack);
        var rows = new List<Row>
        {
            new("Tonight's payout", $"Your bin holds about {bin:N0}g. After shipping: {Game1.player.Money + bin:N0}g before other income or spending."),
            new("Did today's cavern haul cover your shopping?", $"Cavern loot at shipping prices: {journal.CavernValue:N0}g. Gold spent today on tracked trip supplies: {journal.SupplySpending:N0}g. Difference: {journal.CavernValue - journal.SupplySpending:N0}g."),
            new("Iridium: compare a bar with its inputs", $"5 ore + 1 coal ship for {raw:N0}g. One bar ships for {bar:N0}g. Smelting difference: {bar - raw:+#,0;-#,0;0}g per regular batch."),
            new("Your furnace stock", $"{ore} iridium ore, {coal} coal, {bars} bars. Enough for {batches} regular batches. The journal keeps 10 finished bars before suggesting a sale."),
            new("Healing for the next run", food >= 5 ? $"You have {food} plain snacks in bag and chests. Equip a stack from B before buying more." : $"Only {food} common snacks on hand. If you have no cooked food, O opens Gus's Saloon for salad."),
            new("Bombs", $"You have {Count("286","287","288")} bombs and {quartz} quartz. Five quartz trade for one Bomb at the Desert Trader. " +
                (Game1.player.canUnderstandDwarves ? "The Dwarf also sells bombs." : "Finish the four Scrolls to buy bombs from the Dwarf.")),
            new("Staircases", $"{jade} jade in stock. " + (Game1.dayOfMonth % 7 == 0 ? "Today is Sunday: trade 1 jade for 1 staircase at the Desert Trader." : "Save jade for Sunday, when the Desert Trader offers one staircase per jade.")),
            new("Food buffs and artifact hunting", $"{ruby} rubies can trade for Spicy Eel. Your {omni} Omni Geodes cover {omni / 5} Artifact Trove trades at five each."),
            new("When to sell", "Queue suggested extras before bed for tomorrow's cash. Keep ore for processing and the first missing exhibit. V lets you retrieve shipments before sleep.")
        };
        return new($"Wallet {Game1.player.Money:N0}g   |   Tonight's bin {bin:N0}g", rows);
    }
}
