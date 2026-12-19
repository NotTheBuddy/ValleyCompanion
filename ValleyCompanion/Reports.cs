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

    public static string[] Hud(ModConfig config)
    {
        Chores c = CountChores();
        return new[]
        {
            $"{Game1.player.currentLocation.DisplayName}  |  {config.DashboardKey}: daily planner",
            $"Crops: {c.Dry} dry / {c.Ready} ready",
            $"Animals: {c.Unpetted} need care / {c.Animals} total",
            $"Machines ready: {c.Machines}  |  Luck: {Game1.player.DailyLuck:+0.000;-0.000;0.000}",
            config.SharedStorageEnabled
                ? $"{config.StorageKey}: {(config.Enabled ? "storage" : "browse storage")}   {config.HudKey}: hide HUD"
                : $"{config.SettingsKey}: settings   {config.HudKey}: hide HUD"
        };
    }

    internal static IEnumerable<string> DueQuests() => Game1.player.questLog
        .Where(q => q.IsTimedQuest() && !q.completed.Value && q.daysLeft.Value == 1)
        .Select(q => "Due today - " + q.questTitle);

    public static List<string> Today(ModConfig config)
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
            config.Enabled
                ? $"Conveniences on. Check {config.SettingsKey} for individual automation settings."
                : "Conveniences off. Automatic chores and inventory changes are paused.",
            $"{c.Dry} living farm/greenhouse crops still need water.",
            $"{c.Ready} farm/greenhouse crops are ready to harvest.",
            $"{c.Unpetted} of {c.Animals} farm animals still need care.",
            $"{c.Machines} machines have finished products waiting.",
            "The People tab lists birthdays, locations and gift ideas. Bundles compares your supplies with missing donations.",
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
        lines.Add("Counts refresh when you open this planner; the HUD refreshes every two seconds.");
        return lines;
    }

    public static List<string> People()
    {
        var lines = new List<string> { "VILLAGERS - LIVE LOCATIONS AND GIFT IDEAS", "Hearts / talked today / gifts this week. Gift ideas include items in eligible chests.", "" };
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
        lines.Add("Spouse gift limits differ.");
        return lines;
    }

    public static List<string> Bundles()
    {
        var lines = new List<string> { "COMMUNITY CENTER SHOPPING LIST", "Counts include your backpack and eligible chests at the required quality.", "Gold and cinema donations stay manual.", "For choice bundles, collect only the number still required.", "" };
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
        lines.Add("Lookup Anything and UI Info Suite are optional mods for extra item and bundle details.");
        lines.Add("This list reads your farm's actual bundles, including randomized bundles.");
        return lines;
    }

    public static List<string> Fishing() => FieldAssist.BubbleReport().Concat(new List<string>
    {
        "",
        $"FISHING AT {Game1.player.currentLocation.DisplayName.ToUpperInvariant()}",
        $"Fishing level: {Game1.player.FishingLevel}    Weather: {(Game1.player.currentLocation.IsRainingHere() ? "Rain" : "Dry")}",
        "",
        "The Bundles tab lists fish your Community Center still needs.",
        "Fish availability depends on season, time, weather, area and your rod.",
        "Use bait to shorten the wait, and tackle when your rod supports it.",
        "Keep a required fish before selling or placing it beside automated machines."
    }).ToList();

    public static List<string> Activity()
    {
        var lines = new List<string> { "AUTOMATION RECEIPTS", "Last 100 donations, completions, rewards, daily care, recipes and greetings.", "Saved with your farm at bedtime, just like your progress.", "" };
        var history = DailyAutomation.ReadHistory();
        if (history.Count == 0) lines.Add("No activity recorded yet. Automation starts turned off for new installs.");
        else lines.AddRange(history);
        return lines;
    }

    public static List<string> Help(ModConfig config)
    {
        var lines = new List<string>
        {
            "VALLEY COMPANION",
            $"{config.DashboardKey} opens or closes the planner. {config.HudKey} toggles the checklist.",
            "Use Left and Right to switch tabs. Scroll or press Up and Down to read.",
            $"Open {config.SettingsKey} with Generic Mod Config Menu installed, or quit and edit ValleyCompanion/config.json.",
            "Back up your farm before enabling conveniences. Use a single-player save.",
            "",
            "STORAGE",
            config.SharedStorageEnabled
                ? $"{config.StorageKey} opens shared storage. Type to search and hover a stack to find its chest."
                : "Turn on shared storage in settings to search chests.",
            "The Sort button only changes the display order.",
            "",
            "CONVENIENCES"
        };
        if (!config.Enabled)
        {
            lines.Add("Conveniences are off. The checklist, planner and storage search can work without them.");
            lines.Add("To move items, turn on Enable conveniences in settings or set Enabled to true in config.json.");
            lines.Add("Check saved settings first. Turning conveniences on resumes any automation you selected.");
            return lines;
        }
        lines.Add("Conveniences are on. Check each automation setting before playing.");
        if (config.SharedStorageEnabled)
        {
            lines.Add("Left click moves a stack. Right click moves one. Shift-click a stored stack to swap with your selected slot.");
            lines.Add("Organize chests moves items between shelves. Quick stack deposits matching stacks outside the hotbar.");
            if (config.ReplaceChestMenus) lines.Add("Hold Ctrl to open a chest with its original menu.");
        }
        lines.Add($"{config.MuseumKey} opens the museum desk. Shift+{config.ShippingKey} opens the journal.");
        if (config.EasyShippingEnabled) lines.Add($"{config.ShippingKey} opens remote shipping. Retrieve items before bedtime.");
        lines.Add($"{config.RewardsKey} collects earned bundle rewards. {config.ShopKey} opens remote shops.");
        lines.Add($"{config.KitchenKey} opens the kitchen with Better Crafting installed.");
        return lines;
    }
}
