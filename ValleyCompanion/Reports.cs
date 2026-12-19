using StardewValley;
using StardewValley.Locations;
using StardewValley.TerrainFeatures;

namespace ValleyCompanion;

internal static class Reports
{
    private sealed class Chores
    {
        public int Dry, Ready, Unpetted, Animals, Machines;
    }

    private static Chores CountChores()
    {
        var result = new Chores();
        var seenAnimals = new HashSet<long>();
        Utility.ForEachLocation(location =>
        {
            if (location is Farm || location.Name == "Greenhouse")
                foreach (var dirt in location.terrainFeatures.Values.OfType<HoeDirt>())
                {
                    var crop = dirt.crop;
                    if (crop == null || crop.dead.Value) continue;
                    if (dirt.needsWatering() && dirt.state.Value != HoeDirt.watered) result.Dry++;
                    if (crop.currentPhase.Value >= crop.phaseDays.Count - 1
                        && (!crop.fullyGrown.Value || crop.dayOfCurrentPhase.Value <= 0)) result.Ready++;
                }
            foreach (var animal in location.Animals.Values)
                if (seenAnimals.Add(animal.myID.Value))
                {
                    result.Animals++;
                    if (!animal.wasPet.Value && !animal.wasAutoPet.Value) result.Unpetted++;
                }
            result.Machines += location.Objects.Values.Count(o => o.bigCraftable.Value
                && o.readyForHarvest.Value && o.heldObject.Value != null);
            return true;
        });
        return result;
    }

    public static string[] Hud(string dashboardKey)
    {
        Chores c = CountChores();
        return new[]
        {
            $"{Game1.player.currentLocation.DisplayName}  |  {dashboardKey}: daily planner",
            $"Crops: {c.Dry} dry / {c.Ready} ready",
            $"Animals: {c.Unpetted} need care / {c.Animals} total",
            $"Machines ready: {c.Machines}  |  Luck: {Game1.player.DailyLuck:+0.000;-0.000;0.000}",
            "F1: inspect   B: storage   V: shipping"
        };
    }

    internal static IEnumerable<string> DueQuests() => Game1.player.questLog
        .Where(q => q.IsTimedQuest() && !q.completed.Value && q.daysLeft.Value == 1)
        .Select(q => "Due today - " + q.questTitle);

    public static List<string> Today()
    {
        Chores c = CountChores();
        var lines = new List<string>
        {
            $"YEAR {Game1.year} - {Game1.currentSeason.ToUpperInvariant()} {Game1.dayOfMonth}",
            $"You are at {Game1.player.currentLocation.DisplayName}, tile {Game1.player.TilePoint.X}, {Game1.player.TilePoint.Y}.",
            $"Energy: {Game1.player.Stamina:0}/{Game1.player.MaxStamina}    Health: {Game1.player.health}/{Game1.player.maxHealth}",
            $"Daily luck: {Game1.player.DailyLuck:+0.000;-0.000;0.000}    Weather here: {(Game1.player.currentLocation.IsRainingHere() ? "Rain" : "Dry")}",
            "",
            "FARM CHECKLIST",
            "I opens Gunther's desk and your missing scroll guide. Shift+V reviews today's haul and suggested sales.",
            $"{c.Dry} living farm/greenhouse crops still need water.",
            $"{c.Ready} farm/greenhouse crops are ready to harvest.",
            $"{c.Unpetted} of {c.Animals} farm animals still need care.",
            $"{c.Machines} machines have finished products waiting.",
            "Morning feeding uses stored hay. Keep your silo stocked.",
            "Your furnaces and processors can draw from shared chests. Storage lists their status.",
            "Bundle items in your backpack are donated automatically when eligible.",
            "Earned bundle rewards arrive automatically when they fit. F4 also collects them.",
            "B opens all ordinary chests together, with categories, search and Quick stack.",
            "Daily pet care, bowls and Queen of Sauce recipes are handled for you.",
            "",
            "TODAY'S BIRTHDAYS"
        };
        lines.AddRange(DueQuests());
        var birthdays = Utility.getAllCharacters().Where(n => n.IsVillager && n.isBirthday()).ToArray();
        if (birthdays.Length == 0) lines.Add("No villager birthdays today.");
        foreach (var npc in birthdays)
            lines.Add($"{npc.displayName} - {npc.currentLocation?.DisplayName ?? "Location unavailable"}; {DailyAutomation.GiftHint(npc)}");
        if (Game1.dayOfMonth % 7 is 5 or 0) lines.Add("Traveling Cart day: visit the forest and check bundle hints.");
        if (Game1.dayOfMonth >= 26) lines.Add("Season ending soon: check crop harvest dates before planting.");
        lines.Add("");
        lines.Add("Check the icons below the clock for festivals, tool upgrades, TV recipes and quests.");
        lines.Add("Counts refresh when you open this planner; the HUD refreshes every five seconds.");
        return lines;
    }

    public static List<string> People()
    {
        var lines = new List<string> { "VILLAGERS - LIVE LOCATIONS AND GIFT IDEAS", "Hearts / talked today / gifts this week. M opens the NPC map.", "Walk near villagers you have met for a once-daily greeting; give gifts yourself.", "" };
        var storedGifts = SharedStorage.SupplyChests().SelectMany(c => c.Items.OfType<StardewValley.Object>())
            .Where(i => !i.bigCraftable.Value && !i.questItem.Value && i.canBeGivenAsGift())
            .DistinctBy(i => i.QualifiedItemId).ToArray();
        foreach (var npc in Utility.getAllCharacters().Where(n => n.IsVillager)
                     .GroupBy(n => n.Name).Select(g => g.First()).OrderByDescending(n => n.isBirthday()).ThenBy(n => n.displayName))
        {
            Game1.player.friendshipData.TryGetValue(npc.Name, out var friendship);
            string stats = friendship == null ? "Not met yet" :
                $"{friendship.Points / 250f:0.#} hearts | {(friendship.TalkedToToday ? "Talked" : "Not talked")} | {friendship.GiftsThisWeek}/2 gifts";
            lines.Add($"{npc.displayName}{(npc.isBirthday() ? " [BIRTHDAY]" : "")} - {npc.currentLocation?.DisplayName ?? "Unknown"}");
            lines.Add($"    {stats}");
            if (npc.CanSocialize)
            {
                string giftStatus = friendship == null ? "Meet them first." : friendship.GiftsToday > 0 ? "Gift already given today." : "";
                lines.Add("    " + giftStatus + " " + DailyAutomation.GiftHint(npc));
                var choices = storedGifts.Select(i => (i.DisplayName, Taste: npc.getGiftTasteForThisItem(i)))
                    .Where(g => g.Taste is 0 or 2).OrderBy(g => g.Taste).ThenBy(g => g.DisplayName).Take(3)
                    .Select(g => $"{g.DisplayName} ({(g.Taste == 0 ? "loves" : "likes")})");
                if (choices.Any()) lines.Add("    In your chests - " + string.Join(", ", choices));
            }
        }
        lines.Add("");
        lines.Add("Spouse gift limits differ. F1 on a person shows detailed friendship and gift tastes.");
        return lines;
    }

    public static List<string> Bundles()
    {
        var lines = new List<string> { "COMMUNITY CENTER SHOPPING LIST", "Have counts backpack and shared supplies at the required quality.", "Auto donations use full required quantities for unlocked Center bundles.", "F4: collect rewards. Activity: donation history. Gold and cinema donations stay manual.", "For choice bundles, collect only the number still required.", "" };
        if (Game1.player.hasOrWillReceiveMail("JojaMember"))
            return new List<string> { "You chose Joja. Use the Joja development form for remaining projects." };
        var center = Game1.getLocationFromName("CommunityCenter") as CommunityCenter;
        if (center == null) { lines.Add("The Community Center is not available."); return lines; }
        var supplies = Game1.player.Items.OfType<StardewValley.Object>().Concat(SharedStorage.SupplyChests()
            .SelectMany(c => c.Items.OfType<StardewValley.Object>())).Where(i => !i.questItem.Value && !i.bigCraftable.Value).ToArray();
        int pending = 0;
        foreach (var pair in Game1.netWorldState.Value.BundleData.OrderBy(p => p.Key))
        {
            var key = pair.Key.Split('/');
            var data = pair.Value.Split('/');
            if (key.Length < 2 || !int.TryParse(key[1], out int id) || data.Length < 3) continue;
            var ingredients = data[2].Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (ingredients.Length % 3 != 0) continue;
            if (!center.bundles.TryGetValue(id, out var donated)) continue;
            int required = data.Length > 4 && int.TryParse(data[4], out int count) && count > 0
                ? count : ingredients.Length / 3;
            int done = donated.Count(v => v);
            if (done >= required) continue;
            pending++;
            lines.Add($"{key[0]} / {data[0]} - {required - done} more donation(s)");
            for (int i = 0; i < ingredients.Length; i += 3)
            {
                int index = i / 3;
                if (index < donated.Length && donated[index]) continue;
                if (!int.TryParse(ingredients[i + 1], out int stack)
                    || !int.TryParse(ingredients[i + 2], out int quality)) continue;
                string itemId = ingredients[i];
                if (itemId == "-1") { lines.Add($"    {stack:N0}g contribution"); continue; }
                bool category = int.TryParse(itemId, out int categoryId) && categoryId < 0;
                string name = category ? $"Any item in category {itemId}" : ItemRegistry.GetDataOrErrorItem("(O)" + itemId).DisplayName;
                int owned = supplies
                    .Where(item => (category ? item.Category == categoryId : item.ItemId == itemId) && item.Quality >= quality)
                    .Sum(item => item.Stack);
                string star = quality switch { 1 => " silver+", 2 => " gold+", 4 => " iridium", _ => "" };
                lines.Add($"    {name}{star}: need {stack}, have {owned}{(owned >= stack ? " [READY]" : "")}");
            }
            lines.Add("");
        }
        if (pending == 0) lines.Add("No unfinished bundles found in the current bundle data.");
        lines.Add("F1 / Shift+F1 shows item sources and seasons; UI Info Suite highlights needed items.");
        lines.Add("This list reads your farm's actual bundles, including randomized bundles.");
        return lines;
    }

    public static List<string> Fishing() => FieldAssist.BubbleReport().Concat(new List<string>
    {
        "",
        $"FISHING AT {Game1.player.currentLocation.DisplayName.ToUpperInvariant()}",
        $"Fishing level: {Game1.player.FishingLevel}    Weather: {(Game1.player.currentLocation.IsRainingHere() ? "Rain" : "Dry")}",
        "",
        "Hold your fishing rod near water to see Fishing Info Overlays' fish panel.",
        "The catch preview reveals the fish during the minigame.",
        "Bubbles are marked cyan while holding a rod; the HUD shows direction and distance.",
        "Real bites hook automatically; you still play the catch minigame.",
        "Bite waits are 35% shorter by default. F7 changes this or restores normal timing.",
        "Low bait refills from matching backpack stacks. Spent tackle uses carried spares.",
        "Tackle replacements match the last type used in each slot; normal wear remains.",
        "Rod HUD shows bait count and tackle uses. Supplies are never created for free.",
        "V ships selected catches from anywhere, with bundle protection and undo before bed.",
        "Your fishing bar is slightly larger; adjust the assistance under F7.",
        "Shift+F1 searches any fish: inspect its seasons, times, weather and locations.",
        "The Bundles tab lists the fish your Community Center still needs.",
        "",
        "Fish availability depends on season, time, weather, area and your rod.",
        "Some fish need special conditions or bait. Lookup Anything provides the details.",
        "Use bait to shorten the wait, and tackle when your rod supports it.",
        "Keep a required fish before selling or placing it beside automated machines."
    }).ToList();

    public static List<string> Activity()
    {
        var lines = new List<string> { "AUTOMATION RECEIPTS", "Last 100 donations, completions, rewards, daily care, recipes and greetings.", "Saved with your farm at bedtime, just like your progress.", "" };
        var history = DailyAutomation.ReadHistory();
        if (history.Count == 0) lines.Add("No activity recorded yet. Pick up a needed item or walk near a villager.");
        else lines.AddRange(history);
        return lines;
    }

    public static List<string> Help() => new()
    {
        "YOUR ALL-IN-ONE QUALITY OF LIFE PACK",
        "I opens the museum desk. Donate directly from shared chests or collect earned rewards.",
        "Shift+V opens the farm journal. Review your cavern haul, stocks and suggested sales before bed.",
        "",
        "F1                 Inspect the item, crop, machine, animal or person under your cursor.",
        "Shift + F1     Search Lookup Anything's encyclopedia.",
        "F2                 Farm data layers; Ctrl keys cycle coverage and other overlays.",
        "F4                 Collect earned Community Center bundle rewards remotely.",
        "F5                 Show/hide this pack's on-screen checklist.",
        "F6                 Open/close this daily planner.",
        "F7                 Change Valley Companion settings.",
        "F8                 UI Info Suite settings (information overlays).",
        "F9                 Monster eradication goals.",
        "F10               Machine product icons.",
        "O                   Open six remote supply shops with normal stock and prices.",
        "Low hotbar stacks refill from chests. People lists gifts in storage. Today lists expiring quests.",
        "K                   Cook from anywhere using your learned recipes and shared supplies.",
        "Shift-click a stored stack in B to swap it with your selected hotbar item.",
        "F7 controls auto-shipping, museum spares, furnace stock and your selected meal.",
        "B                   One shared chest: categories, search and Quick stack.",
        "Ctrl + B        Original Chests Anywhere browser and chest settings.",
        "V                   Shipping from anywhere; retrieve queued items before bedtime.",
        "M                  Map with NPC locations.",
        "H                   Summon your owned horse (a horse flute is not required).",
        "Shift+B / Shift+H    Calendar / daily quest board.",
        "Shift+F7        Toggle tree visibility for an unobstructed view.",
        "",
        "Open the crafting tab for Better Crafting's search, favorites and categories.",
        "Open Options and scroll to Mod Options for every supported mod's settings.",
        "In B, Organize chests assigns category shelves. The Sort button switches the view.",
        "Machines use shared ingredients and return products to chests. F7 adjusts reserves.",
        "Click any ordinary chest to open shared storage, or hold Ctrl for its original view.",
        "Categories sort automatically. Left click moves a stack; right click moves one.",
        "Quick stack stores matching backpack items, keeping your hotbar and equipment.",
        "Items stay in real chests, including machine chests. Add chests for more space.",
        "Hold a rod for fish information; hover items for bundle, price and donation hints.",
        "Hold a rod for bubble bearings; F6 Fishing lists active bubbles across locations.",
        "Auto-hook catches the bite, not the fish. Spare bait/tackle comes from your bag.",
        "Orange outlines: ore/gems. Green mine outlines: already revealed ladders/shafts.",
        "Skull Cavern: G uses a revealed shaft or ladder. F7 controls combat and descent assistance.",
        "Carry plain healing snacks like cheese, salad or fried eggs for emergency use.",
        "Ready Crystalarium gems and other finished goods are collected into shared chests.",
        "Purple BREAK FOR EXIT rocks reveal a ladder/shaft if broken next. Predictions update.",
        "If none are marked, break another rock or defeat enemies. Infested floors require combat.",
        "Green forage outlines: ground forage. Gold outlines: dig spots for your hoe.",
        "Nearby natural forage is picked up with normal quality and XP when it fits.",
        "",
        "Auto watering and feeding happen at the start of the day, on the host.",
        "Morning care fills pet bowls and pets cats/dogs. Animals get auto-petter care.",
        "Manual animal petting still adds its normal extra benefit.",
        "Own a TV to learn the Queen of Sauce recipe airing that Sunday or Wednesday.",
        "Stamina slowly returns while standing still with some energy remaining.",
        "Stand beside water to refill watering cans. Food/drink buffs last longer.",
        "Movement and pickup bonuses are removable buffs, not permanent stat edits.",
        "Bundle donations take required backpack quantities; see Activity for receipts.",
        "Walk near known villagers for daily greetings. People shows backpack gift ideas.",
        "Gold bundles, the cinema bundle and giving gifts remain manual.",
        "",
        "The game saves normal play changes at bedtime. A pre-install backup is provided.",
        "Automatic donations, remote rewards, morning pet care and shared storage are single-player."
    };
}
