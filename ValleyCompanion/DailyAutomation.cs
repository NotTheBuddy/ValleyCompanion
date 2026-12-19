using System.Text.Json;
using Microsoft.Xna.Framework;
using StardewModdingAPI;
using StardewValley;
using StardewValley.Locations;
using StardewValley.Inventories;
using StardewValley.Objects;
using StardewValley.Menus;
using SObject = StardewValley.Object;

namespace ValleyCompanion;

internal sealed class DailyAutomation
{
    internal const string HistoryKey = "Owner.ValleyCompanion/Activity";
    private readonly ModEntry mod;
    internal readonly SmartStorage Storage;
    internal readonly MorningCare Care;
    private readonly Queue<string> notices = new();
    private bool failed;

    internal DailyAutomation(ModEntry mod)
    {
        this.mod = mod;
        Storage = new SmartStorage(mod, Record);
        Care = new MorningCare(mod, Record);
    }

    internal void Initialize() => Storage.Initialize();
    internal void Reset() { failed = false; notices.Clear(); Care.Reset(); }

    internal void Tick(int seconds)
    {
        if (!failed)
        {
            try
            {
                // Inventory/chest mutations deliberately run only in single-player.
                if (!Context.IsMultiplayer && Context.IsMainPlayer && seconds % 3 == 0)
                {
                    if (seconds % 15 == 0)
                    {
                        if (mod.Config.AutoSortChests) Storage.Sort();
                        var chests = SharedStorage.SupplyChests();
                        if (mod.Config.AutoDonateBundles && mod.Config.DonateFromChests) DonateFrom(chests);
                        else if (mod.Config.AutoDonateBundles) Donate();
                        new SupplyAutomation(mod, chests).Run();
                    }
                    else if (mod.Config.AutoDonateBundles) Donate();
                    Care.Run();
                    if (mod.Config.AutoCollectBundleRewards && seconds % 15 == 0) CollectRewards(true);
                }
                if (mod.Config.AutoGreetVillagers) GreetNearby();
            }
            catch (Exception ex)
            {
                failed = true;
                mod.Monitor.Log($"Automation paused for this session after an error: {ex}", LogLevel.Error);
                Game1.addHUDMessage(new HUDMessage("Valley Companion: automation paused. See the SMAPI log.", HUDMessage.error_type));
            }
        }
        if (seconds % 3 == 0 && notices.TryDequeue(out string? message) && mod.Config.ActivityNotifications)
            Game1.addHUDMessage(new HUDMessage(message, HUDMessage.newQuest_type));
    }

    internal void Record(string message)
    {
        var history = ReadHistory();
        string time = $"Y{Game1.year} {Game1.currentSeason} {Game1.dayOfMonth}, {Game1.timeOfDay / 100}:{Game1.timeOfDay % 100:00}";
        history.Insert(0, $"{time} - {message}");
        if (history.Count > 100) history.RemoveRange(100, history.Count - 100);
        Game1.player.modData[HistoryKey] = JsonSerializer.Serialize(history);
        if (mod.Config.ActivityNotifications && notices.Count < 20) notices.Enqueue(message);
        mod.Monitor.Log(message, LogLevel.Info);
    }

    internal static List<string> ReadHistory()
    {
        if (Game1.player.modData.TryGetValue(HistoryKey, out string? data))
        {
            try { return JsonSerializer.Deserialize<List<string>>(data) ?? new(); }
            catch (JsonException) { }
        }
        return new();
    }

    internal sealed record BundlePlan(int Id, int Area, string Name, int Required, Bundle Matcher);

    internal static List<BundlePlan> ReadPlans(CommunityCenter center)
    {
        var plans = new List<BundlePlan>();
        foreach (var pair in Game1.netWorldState.Value.BundleData.OrderBy(p => p.Key))
        {
            string[] key = pair.Key.Split('/'), fields = pair.Value.Split('/');
            if (key.Length != 2 || fields.Length < 3 || !int.TryParse(key[1], out int id)
                || !center.bundles.TryGetValue(id, out var done)) continue;
            int area = CommunityCenter.getAreaNumberFromName(key[0]);
            // This service covers the six Community Center rooms. The later cinema
            // bundle has a different restoration workflow and stays manual.
            if (area < 0 || area >= 6) continue;
            string[] raw = fields[2].Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (raw.Length % 3 != 0 || done.Length < raw.Length / 3) continue;
            var ingredients = new List<BundleIngredientDescription>();
            for (int i = 0; i < raw.Length; i += 3)
                ingredients.Add(new BundleIngredientDescription(raw[i], int.Parse(raw[i + 1]), int.Parse(raw[i + 2]), done[i / 3]));
            int required = fields.Length > 4 && int.TryParse(fields[4], out int slots) && slots > 0 ? slots : ingredients.Count;
            string name = fields.Length > 6 && !string.IsNullOrWhiteSpace(fields[6]) ? fields[6] : fields[0];
            plans.Add(new(id, area, name, required, new Bundle(fields[0], name, ingredients, done, fields[1])));
        }
        return plans;
    }

    internal int Donate() => DonateFrom(Array.Empty<Chest>());

    internal int DonateFrom(IEnumerable<Chest> chests)
    {
        Farmer player = Game1.player;
        if (Context.IsMultiplayer || !Context.IsMainPlayer
            || !player.mailReceived.Contains("canReadJunimoText")
            || Game1.MasterPlayer.hasOrWillReceiveMail("JojaMember")) return 0;
        var center = Game1.getLocationFromName("CommunityCenter") as CommunityCenter;
        if (center == null || center.bundleMutexes.Any(m => m.IsLocked())) return 0;
        var plans = ReadPlans(center);
        var inventories = new List<IInventory> { player.Items };
        inventories.AddRange(chests.Where(SmartStorage.IsOrdinary).Select(chest => chest.Items));
        int contributions = 0;
        // Prioritize quality requirements, and consume the lowest acceptable quality.
        var candidates = plans.SelectMany(p => p.Matcher.ingredients.Select((ingredient, index) => (p, ingredient, index)))
            .OrderByDescending(c => c.ingredient.quality).ThenBy(c => c.p.Id).ThenBy(c => c.index).ToArray();
        foreach (var (plan, ingredient, index) in candidates)
        {
            var flags = center.bundles[plan.Id];
            if (flags[index] || flags.Count(v => v) >= plan.Required || ingredient.stack <= 0
                || ingredient.category == -1 || !center.shouldNoteAppearInArea(plan.Area)) continue;
            var available = inventories.SelectMany(inventory => inventory.Select(item => (item, inventory)))
                .Where(x => x.item is SObject obj && !obj.bigCraftable.Value && !obj.questItem.Value
                    && plan.Matcher.IsValidItemForThisIngredientDescription(x.item, ingredient))
                .OrderBy(x => x.item.Quality).ToArray();
            if (available.Sum(x => (long)x.item.Stack) < ingredient.stack) continue;
            // Revalidate before changing either inventory or the net bundle fields.
            if (center.bundles[plan.Id][index]) continue;
            int remaining = ingredient.stack;
            string itemName = available[0].item.DisplayName;
            foreach (var (item, inventory) in available)
            {
                int take = Math.Min(remaining, item.Stack);
                int slot = inventory.IndexOf(item);
                inventory[slot] = item.ConsumeStack(take);
                if (inventory != player.Items && inventory[slot] == null) inventory.RemoveEmptySlots();
                remaining -= take;
                if (remaining == 0) break;
            }
            center.bundles.FieldDict[plan.Id][index] = true;
            contributions++;
            Record($"Donated {ingredient.stack} {itemName} to {plan.Name}.");
            if (center.bundles[plan.Id].Count(v => v) >= plan.Required)
            {
                // Vanilla marks every alternative true once a choice bundle is full.
                for (int i = 0; i < flags.Length; i++) center.bundles.FieldDict[plan.Id][i] = true;
                center.bundleRewards[plan.Id] = true;
                Record($"Completed {plan.Name}! {mod.Config.RewardsKey}: collect your reward.");
                center.checkForNewJunimoNotes();
                bool roomDone = plans.Where(p => p.Area == plan.Area).All(p => center.isBundleComplete(p.Id));
                if (roomDone && !center.areasComplete[plan.Area])
                {
                    // markAreaAsComplete only works while physically in the Center.
                    // Set its persisted flag remotely and use the native reward event.
                    center.areasComplete[plan.Area] = true;
                    center.numberOfStarsOnPlaque.Value = center.areasComplete.Count(v => v);
                    center.areaCompleteReward(plan.Area);
                    center.loadArea(plan.Area, false);
                    Record($"Community Center room restored: {CommunityCenter.getAreaNameFromNumber(plan.Area)}. Its upgrade arrives overnight.");
                }
            }
        }
        if (contributions > 0)
        {
            center.refreshBundlesIngredientsInfo();
            Game1.playSound("newArtifact");
        }
        return contributions;
    }

    internal void OpenRewards()
    {
        if (mod.Config.Enabled) CollectRewards(false);
        else mod.Monitor.Log("Enable conveniences to collect rewards remotely.", LogLevel.Info);
    }

    internal void CollectRewards(bool silent)
    {
        if (!Context.IsWorldReady || !Context.IsPlayerFree) return;
        if (Context.IsMultiplayer)
        {
            Game1.addHUDMessage(new HUDMessage("Remote reward collection is single-player only.", HUDMessage.newQuest_type));
            return;
        }
        var center = Game1.getLocationFromName("CommunityCenter") as CommunityCenter;
        if (center == null) return;
        var rewards = new List<Item>();
        for (int area = 0; area < 6; area++) JunimoNoteMenu.GetBundleRewards(area, rewards);
        if (rewards.Count == 0)
        {
            if (!silent) Game1.addHUDMessage(new HUDMessage("No unclaimed bundle rewards yet.", HUDMessage.newQuest_type));
            return;
        }
        int waiting = 0;
        foreach (Item item in rewards)
        {
            if (!Game1.player.couldInventoryAcceptThisItem(item)) { waiting++; continue; }
            // Native insertion should accept the whole reward after this preflight.
            // Retain a rollback snapshot in case another mod changes that behavior.
            var before = Game1.player.Items.Select(i => (Item: i, Stack: i?.Stack ?? 0)).ToArray();
            int quantity = item.Stack;
            if (Game1.player.addItemToInventory(item) != null)
            {
                Game1.player.Items.Clear();
                foreach (var original in before)
                {
                    if (original.Item != null) original.Item.Stack = original.Stack;
                    Game1.player.Items.Add(original.Item);
                }
                waiting++;
                continue;
            }
            center.bundleRewards[item.SpecialVariable] = false;
            Record($"Collected bundle reward: {quantity} {item.DisplayName}.");
        }
        // Rebuild the physical missed-rewards chest to avoid stale copies.
        mod.Helper.Reflection.GetMethod(center, "checkForMissedRewards").Invoke();
        if (waiting > 0 && !silent)
            Game1.addHUDMessage(new HUDMessage($"{waiting} bundle reward(s) waiting. Make room, then press {mod.Config.RewardsKey}.", HUDMessage.newQuest_type));
    }

    internal int GreetNearby()
    {
        var player = Game1.player;
        int count = 0;
        foreach (NPC npc in player.currentLocation.characters.ToArray())
        {
            if (!npc.IsVillager || !npc.CanSocialize || npc.IsInvisible || npc.isSleeping.Value
                || !player.friendshipData.TryGetValue(npc.Name, out var friendship) || friendship.TalkedToToday
                || npc.isDivorcedFrom(player) || Vector2.Distance(npc.Position, player.Position) > mod.Config.GreetingRadiusTiles * 64) continue;
            int before = friendship.Points;
            npc.grantConversationFriendship(player);
            if (!friendship.TalkedToToday) continue;
            int change = friendship.Points - before;
            Record($"Greeted {npc.displayName}{(change > 0 ? $" (+{change} friendship)" : "")}.");
            npc.showTextAboveHead("Hello!");
            count++;
        }
        return count;
    }

    internal static string GiftHint(NPC npc)
    {
        var gifts = Game1.player.Items.OfType<SObject>()
            .Where(i => !i.bigCraftable.Value && !i.questItem.Value && i.canBeGivenAsGift())
            .Select(i => (i.DisplayName, Taste: npc.getGiftTasteForThisItem(i)))
            .Where(x => x.Taste is 0 or 2).OrderBy(x => x.Taste).ThenBy(x => x.DisplayName)
            .Distinct().Take(3).Select(x => $"{x.DisplayName} ({(x.Taste == 0 ? "loves" : "likes")})").ToArray();
        return gifts.Length == 0 ? "No liked/loved gifts in your backpack." : "Backpack gifts: " + string.Join(", ", gifts);
    }
}
