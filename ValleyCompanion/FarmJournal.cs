using System.Reflection;
using System.Text.Json;
using HarmonyLib;
using StardewModdingAPI;
using StardewValley;
using StardewValley.Inventories;
using StardewValley.Locations;
using StardewValley.Menus;
using StardewValley.Objects;
using SObject = StardewValley.Object;

namespace ValleyCompanion;

internal enum JournalView { Museum, Cavern, Today, Stock, Money, Bundles, Yesterday }

internal sealed class FarmJournal
{
    private const string ArchiveKey = "Owner.ValleyCompanion/LastDay";
    private readonly ModEntry mod;
    private static FarmJournal? active;
    private readonly Dictionary<ItemKey, Tally> day = new();
    private readonly Dictionary<ItemKey, int> trip = new();
    internal int Deepest { get; private set; }
    internal int Trips { get; private set; }
    internal long SupplySpending { get; private set; }
    internal long CavernValue => day.Sum(p => (long)p.Key.UnitPrice * p.Value.Cavern);
    internal FarmJournal(ModEntry mod) { this.mod = mod; active = this; }
    internal bool Enabled => mod.Config.Enabled && Context.IsWorldReady && Context.IsMainPlayer && !Context.IsMultiplayer;
    internal sealed record ItemKey(string Id, int Quality, string Name, int UnitPrice)
    {
        internal static ItemKey From(Item item) => new(item.QualifiedItemId, item.Quality, item.DisplayName,
            item.canBeShipped() ? Math.Max(0, item.sellToStorePrice(Game1.player.UniqueMultiplayerID)) : 0);
    }
    internal sealed class Tally { public int Found { get; set; } public int Cavern { get; set; } }
    internal sealed record Archived(ItemKey Item, Tally Count);
    internal sealed record DayRecord(string Date, List<Archived> Items, long SupplySpending);
    internal sealed record Slot(IInventory Inventory, Item Item, bool Bag)
    {
        internal void Take(int count)
        {
            int index = Inventory.IndexOf(Item);
            Inventory[index] = Item.ConsumeStack(count);
            if (!Bag && Inventory[index] == null) Inventory.RemoveEmptySlots();
        }
    }
    internal sealed record Row(string Title, string Detail, ItemKey? Sale = null, int Quantity = 0, string? Donation = null, Item? Icon = null);
    internal sealed record Page(string Summary, List<Row> Rows);

    internal void Reset() { day.Clear(); trip.Clear(); Deepest = Trips = 0; SupplySpending = 0; }
    internal void Visit(GameLocation from, GameLocation to)
    {
        if (!Enabled || !CavernAssist.InCavern(to)) return;
        if (!CavernAssist.InCavern(from)) { trip.Clear(); Deepest = 0; Trips++; }
        Deepest = Math.Max(Deepest, ((MineShaft)to).mineLevel - 120);
    }
    internal void Note(Item item, int count, bool cavern)
    {
        if (!Enabled || count <= 0 || item.IsRecipe) return;
        var key = ItemKey.From(item);
        if (!day.TryGetValue(key, out var tally)) day[key] = tally = new();
        tally.Found += count;
        if (cavern) { tally.Cavern += count; trip[key] = trip.GetValueOrDefault(key) + count; }
    }
    internal void Archive()
    {
        if (!Enabled) return;
        var record = new DayRecord(Game1.Date.ToString(), day.Select(p => new Archived(p.Key, p.Value)).ToList(), SupplySpending);
        Game1.player.modData[ArchiveKey] = JsonSerializer.Serialize(record);
    }
    internal Page Yesterday()
    {
        if (Game1.player.modData.TryGetValue(ArchiveKey, out var json))
        {
            try
            {
                if (JsonSerializer.Deserialize<DayRecord>(json) is { } record)
                    return new(record.Date + $"   |   Trip supplies bought for {record.SupplySpending:N0}g",
                        record.Items.OrderByDescending(p => (long)p.Item.UnitPrice * p.Count.Found)
                        .Select(p => new Row(Label(p.Item), $"{p.Count.Found} gained   /   {p.Count.Cavern} from Skull Cavern   /   {p.Count.Found * (long)p.Item.UnitPrice:N0}g shipping value")).ToList());
            }
            catch (JsonException) { }
        }
        return new("A recap appears here after your first night with this update.", new());
    }
    internal static List<Slot> Stock()
    {
        var list = new List<Slot>();
        void Read(IInventory items, bool bag) => list.AddRange(items.Where(i => i != null && i.Stack > 0).Select(i => new Slot(items, i, bag)));
        Read(Game1.player.Items, true);
        foreach (var chest in SharedStorage.SupplyChests())
            if (SupplyAutomation.AllowsMachineIO(chest, "TakeItems")) Read(chest.Items, false);
        return list;
    }
    internal static string Label(ItemKey key) => key.Name + (key.Quality switch { 1 => " (silver)", 2 => " (gold)", 4 => " (iridium)", _ => "" });
    internal static bool Plain(Item i) => i is SObject o && !o.bigCraftable.Value && !o.questItem.Value && !o.specialItem && !o.IsRecipe
        && !o.modData.Any() && string.IsNullOrEmpty(o.orderData.Value);
    internal static List<DailyAutomation.BundlePlan> Plans() =>
        !Game1.MasterPlayer.hasOrWillReceiveMail("JojaMember") && Game1.getLocationFromName("CommunityCenter") is CommunityCenter center
        ? DailyAutomation.ReadPlans(center).Where(p => center.bundles[p.Id].Count(x => x) < p.Required).ToList() : new();
    internal static bool Needed(Item i, IEnumerable<DailyAutomation.BundlePlan> plans) => plans.Any(p =>
        p.Matcher.ingredients.Any(g => !g.completed && g.category != -1 && p.Matcher.IsValidItemForThisIngredientDescription(i, g)));

    // Reserves apply to each quality/price group. Only these ordinary, repeatable goods can be recommended.
    private (int Keep, string Why) Advice(Item i, List<DailyAutomation.BundlePlan> plans)
    {
        if (!Plain(i) || !i.canBeShipped()) return (int.MaxValue, "Keep for use or collection");
        if (Needed(i, plans)) return (int.MaxValue, "Save for an unfinished Community Center bundle");
        if (LibraryMuseum.IsItemSuitableForDonation(i.QualifiedItemId)) return (int.MaxValue, "Donate the first copy to Gunther");
        if (Game1.player.questLog.OfType<StardewValley.Quests.ItemDeliveryQuest>().Any(q =>
            !q.completed.Value && ItemRegistry.HasItemId(i, q.ItemId.Value))) return (int.MaxValue, "Keep for an active delivery");
        return i.ItemId switch
        {
            "70" => (int.MaxValue, "Trade jade for staircases at the Desert Trader on Sundays"),
            "64" => (int.MaxValue, "Trade rubies for Spicy Eel at the Desert Trader"),
            "80" => (int.MaxValue, "Save five quartz per Bomb at the Desert Trader"),
            "749" => (int.MaxValue, "Crack for minerals or trade 5 Omni Geodes for an Artifact Trove"),
            "74" => (int.MaxValue, "Keep Prismatic Shards for the Galaxy Sword and enchanting"),
            "378" or "380" or "384" or "386" or "382" => (int.MaxValue, "Keep for smelting, bombs and upgrades"),
            "337" => (10, "Keep 10 bars for upgrades and crafting"),
            "60" or "62" or "66" or "68" or "72" => (3, "Keep 3 for gifts, crafting or a Crystalarium"),
            "166" => (mod.Config.SaleCopiesToKeep, "Keep a collectible copy for tailoring or display"),
            _ when CavernAssist.IsSnack(i.ItemId) => (int.MaxValue, "Keep as food for your next run"),
            _ when i is SObject { Type: "Minerals" or "Arch" } => (Math.Max(1, mod.Config.SaleCopiesToKeep), "Exhibit donated; keep spare copies for other uses"),
            _ when i.Category == SObject.artisanGoodsCategory => (5, "Keep 5 finished goods for gifts, cooking or supplies"),
            _ => (int.MaxValue, "Keep for now; no automatic sale recommendation")
        };
    }
    internal Page Haul(JournalView view)
    {
        var stock = Stock().GroupBy(s => ItemKey.From(s.Item)).ToDictionary(g => g.Key, g => g.ToList());
        var queued = Game1.getFarm().getShippingBin(Game1.player).Where(i => i != null).GroupBy(ItemKey.From)
            .ToDictionary(g => g.Key, g => g.Sum(i => i.Stack));
        var plans = Plans();
        IEnumerable<ItemKey> keys = view switch { JournalView.Stock => stock.Keys, JournalView.Cavern => trip.Keys, _ => day.Keys };
        var rows = new List<Row>();
        long value = 0, suggested = 0;
        foreach (var key in keys)
        {
            var slots = stock.GetValueOrDefault(key);
            int bag = slots?.Where(s => s.Bag).Sum(s => s.Item.Stack) ?? 0;
            int chest = slots?.Where(s => !s.Bag).Sum(s => s.Item.Stack) ?? 0;
            var sample = slots?.First().Item ?? ItemRegistry.Create(key.Id, quality: key.Quality);
            int found = view switch { JournalView.Stock => bag + chest, JournalView.Cavern => trip[key], _ => day[key].Found };
            var (keep, why) = Advice(sample, plans);
            int sellable = slots?.Where(s => Plain(s.Item)).Sum(s => s.Item.Stack) ?? 0;
            int count = Math.Min(Math.Max(0, sellable - keep), view == JournalView.Stock ? sellable : Math.Max(0, found - queued.GetValueOrDefault(key)));
            if (!mod.Config.EasyShippingEnabled || key.UnitPrice == 0) count = 0;
            value += (long)found * key.UnitPrice;
            suggested += (long)count * key.UnitPrice;
            string origin = view == JournalView.Today && day[key].Cavern > 0 ? $"{day[key].Cavern} from cavern. " : "";
            rows.Add(new($"{Label(key)}  x{found}   |   {key.UnitPrice:N0}g each", $"{origin}Bag {bag} / chests {chest} / bin {queued.GetValueOrDefault(key)}. {why}.",
                key, count, Icon: sample));
        }
        rows = rows.OrderByDescending(r => r.Quantity * (long)r.Sale!.UnitPrice).ThenBy(r => r.Title).ToList();
        string scope = view switch { JournalView.Stock => "Bag + shared chests", JournalView.Cavern => $"Latest trip {Trips} / floor {Deepest}", _ => "Today's gains" };
        return new($"{scope}   |   Gross shipping value {value:N0}g   |   Suggested sales {suggested:N0}g", rows);
    }
    internal int Ship(JournalView view, ItemKey key, int approved)
    {
        if (!Enabled || !mod.Config.EasyShippingEnabled || view is not (JournalView.Cavern or JournalView.Today or JournalView.Stock)) return 0;
        int left = Math.Min(approved, Haul(view).Rows.FirstOrDefault(r => r.Sale == key)?.Quantity ?? 0);
        int shipped = 0;
        var farm = Game1.getFarm();
        foreach (var slot in Stock().Where(s => Plain(s.Item) && ItemKey.From(s.Item) == key).OrderBy(s => s.Bag))
        {
            if (left <= 0) break;
            int amount = Math.Min(slot.Item.Stack, left);
            var copy = slot.Item.getOne(); copy.Stack = amount;
            farm.getShippingBin(Game1.player).Add(copy);
            slot.Take(amount);
            farm.lastItemShipped = copy;
            shipped += amount; left -= amount;
        }
        if (shipped > 0) mod.Automation.Record($"Queued {shipped} {key.Name} for {shipped * (long)key.UnitPrice:N0}g from the journal.");
        return shipped;
    }
    internal void Open(JournalView view, string? sleep = null)
    {
        if (Enabled) Game1.activeClickableMenu = new JournalMenu(mod, view, sleep);
        else Game1.addHUDMessage(new HUDMessage("The journal needs single-player and enabled conveniences.", HUDMessage.newQuest_type));
    }

    [HarmonyPatch(typeof(Farmer), nameof(Farmer.OnItemReceived))]
    private static class Pickup
    {
        private static void Prefix(Farmer __instance, Item item, int countAdded)
        {
            if (active?.Enabled != true || __instance != Game1.player || item == null || item.HasBeenInInventory || item.IsRecipe || countAdded <= 0) return;
            var menu = Game1.activeClickableMenu;
            if (menu != null && !(menu is ItemGrabMenu grab && (grab.context is Chest { playerChest.Value: false } || grab.context == null && grab.source != ItemGrabMenu.source_chest))) return;
            active.Note(item, countAdded, !active.mod.RunningAutomation && CavernAssist.InCavern(__instance.currentLocation));
        }
    }

    [HarmonyPatch]
    private static class BedChoices
    {
        private static IEnumerable<MethodBase> TargetMethods() => typeof(GameLocation).GetMethods().Where(m =>
            m.Name == nameof(GameLocation.createQuestionDialogue) && m.GetParameters()[2].ParameterType == typeof(string));
        private static void Prefix(string dialogKey, ref string question, ref Response[] answerChoices)
        {
            if (active?.Enabled != true || !active.mod.Config.BedtimeReview || dialogKey is not ("Sleep" or "SleepTent")) return;
            var today = active.Haul(JournalView.Today);
            long extras = today.Rows.Sum(r => (long)r.Quantity * r.Sale!.UnitPrice);
            question += $"   Today: {active.day.Sum(p => (long)p.Value.Found)} items gained. {extras:N0}g in suggested sales.";
            var choices = answerChoices.ToList();
            int no = choices.FindIndex(r => r.responseKey == "No");
            choices.Insert(no < 0 ? choices.Count : no, new Response("VCReview", "Review today's haul and choose what to sell"));
            answerChoices = choices.ToArray();
        }
    }
    [HarmonyPatch(typeof(ShopMenu), "tryToPurchaseItem")]
    private static class SupplyPurchase
    {
        private static void Prefix(ShopMenu __instance, ISalable item, out int __state)
        {
            __state = -1;
            if (active?.Enabled != true || __instance.currency != 0 || item is not SObject obj || obj.IsRecipe) return;
            if (CavernAssist.IsSnack(obj.ItemId) || obj.ItemId is "286" or "287" or "288" or "226" or "253" or "395" or "261" or "349" or "688" or "773")
                __state = Game1.player.Money;
        }
        private static void Postfix(int __state)
        {
            if (__state >= 0 && active != null) active.SupplySpending += Math.Max(0, __state - Game1.player.Money);
        }
    }
    [HarmonyPatch(typeof(GameLocation), nameof(GameLocation.answerDialogueAction))]
    private static class ReviewBeforeSleep
    {
        private static bool Prefix(string questionAndAnswer, ref bool __result)
        {
            if (active?.Enabled != true || questionAndAnswer is not ("Sleep_VCReview" or "SleepTent_VCReview")) return true;
            Game1.dialogueUp = false;
            active.Open(JournalView.Today, questionAndAnswer.StartsWith("SleepTent") ? "SleepTent_Yes" : "Sleep_Yes");
            __result = true;
            return false;
        }
    }
    [HarmonyPatch(typeof(LibraryMuseum), "OpenGuntherDialogueMenu")]
    private static class GuntherDesk
    {
        private static bool Prefix()
        {
            if (active?.Enabled != true || active.mod.Helper.Input.IsDown(SButton.LeftControl) || active.mod.Helper.Input.IsDown(SButton.RightControl)) return true;
            active.Open(JournalView.Museum);
            return false;
        }
    }
}
