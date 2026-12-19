using StardewValley;
using StardewValley.Inventories;
using StardewValley.Locations;
using StardewValley.Objects;
using SObject = StardewValley.Object;

namespace ValleyCompanion;

internal sealed partial class SupplyAutomation
{
    private readonly ModEntry mod;
    private readonly List<Chest> chests;
    private readonly Dictionary<(string Id, int Quality), bool> reserved = new();
    private static readonly (string Ore, string Bar)[] Metals =
        { ("378", "334"), ("380", "335"), ("384", "336"), ("386", "337"), ("909", "910") };

    internal SupplyAutomation(ModEntry mod, List<Chest> chests)
    {
        this.mod = mod;
        this.chests = chests.Where(SmartStorage.IsOrdinary).Distinct().ToList();
    }

    internal void Run()
    {
        if (mod.Config.DonateSpareMuseumItems) DonateMuseum();
        if (mod.Config.AutoCook) Cook();
        if (mod.Config.RefillHotbar) RefillHotbar();
        if (mod.Config.AutoSmelt || mod.Config.AutoProcessMachines || mod.Config.CollectMachineGoods) RunMachines();
        if (mod.Config.AutoShipExtras) Ship();
    }

    private sealed record Stack(Chest Chest, SObject Item)
    {
        public void Take(int amount)
        {
            int index = Chest.Items.IndexOf(Item);
            if (index < 0 || amount <= 0 || amount > Item.Stack)
                throw new InvalidOperationException("Stored stack changed during transfer.");
            Chest.Items[index] = Item.ConsumeStack(amount);
            if (Chest.Items[index] == null) Chest.Items.RemoveEmptySlots();
        }
    }

    private IEnumerable<Stack> Stock()
    {
        foreach (var chest in chests.Where(SmartStorage.IsOrdinary))
            foreach (var item in chest.Items.OfType<SObject>())
                if (item.Stack > 0 && !item.bigCraftable.Value && !item.questItem.Value
                    && !item.modData.Any() && string.IsNullOrEmpty(item.orderData.Value))
                    yield return new Stack(chest, item);
    }

    private bool BundleNeeds(SObject item)
    {
        var key = (item.QualifiedItemId, item.Quality);
        if (!reserved.TryGetValue(key, out bool needed))
            reserved[key] = needed = EasyShipping.BundleNeeded(item);
        return needed;
    }

    private long Total(string id) => Stock().Where(s => s.Item.ItemId == id).Sum(s => (long)s.Item.Stack)
        + Game1.player.Items.OfType<SObject>().Where(i => i.ItemId == id && !i.bigCraftable.Value).Sum(i => (long)i.Stack);

    internal int RefillHotbar()
    {
        foreach (var item in Game1.player.Items.Take(12).OfType<SObject>())
        {
            if (item.bigCraftable.Value || item.questItem.Value || item.Stack is < 1 or > 3
                || (item.Category is not (-74 or -21) && item.Edibility < 0) || item.maximumStackSize() < 10) continue;
            int moved = 0;
            foreach (var part in Stock().Where(s => item.canStackWith(s.Item)).ToArray())
            {
                int take = Math.Min(10 - item.Stack, part.Item.Stack);
                part.Take(take);
                item.Stack += take;
                moved += take;
                if (item.Stack == 10) break;
            }
            if (moved > 0) return moved;
        }
        return 0;
    }

    internal int DonateMuseum()
    {
        if (Game1.getLocationFromName("ArchaeologyHouse") is not LibraryMuseum museum) return 0;
        foreach (var group in Stock().GroupBy(s => s.Item.QualifiedItemId))
        {
            var part = group.OrderBy(s => s.Item.Quality).First();
            if (group.Sum(s => (long)s.Item.Stack) < 2 || !museum.isItemSuitableForDonation(part.Item) || BundleNeeds(part.Item)) continue;
            return CollectionGuide.Place(mod, museum, part.Item, () => part.Take(1),
                $"Donated a spare {part.Item.DisplayName} to the museum.") ? 1 : 0;
        }
        return 0;
    }

    internal int Ship()
    {
        int total = 0;
        foreach (var group in Stock().Where(s => s.Item.ItemId is "166" or "111" or "112" or "104")
            .GroupBy(s => s.Item.QualifiedItemId).ToArray())
        {
            var sample = group.First().Item;
            if (sample.ItemId != "166" && !LibraryMuseum.HasDonatedArtifact(sample.QualifiedItemId)) continue;
            int spare = (int)Math.Min(int.MaxValue, group.Sum(s => (long)s.Item.Stack) - mod.Config.SaleCopiesToKeep);
            if (spare <= 0) continue;
            int shipped = 0;
            foreach (var part in group)
            {
                if (spare <= 0) break;
                if (EasyShipping.BlockReason(part.Item, true) != null || part.Item.Quality != 0) continue;
                int amount = Math.Min(part.Item.Stack, spare);
                var shipment = part.Item.getOne();
                shipment.Stack = amount;
                var farm = Game1.getFarm();
                farm.getShippingBin(Game1.player).Add(shipment);
                part.Take(amount);
                farm.lastItemShipped = shipment;
                shipped += amount;
                spare -= amount;
            }
            if (shipped > 0) mod.Automation.Record($"Queued {shipped} spare {sample.DisplayName} for sale. V retrieves it before bed.");
            total += shipped;
        }
        return total;
    }

    internal bool Cook()
    {
        string name = mod.Config.StockMeal;
        if (!Game1.player.cookingRecipes.ContainsKey(name) || !CraftingRecipe.cookingRecipes.ContainsKey(name)) return false;
        var recipe = new CraftingRecipe(name, true);
        var outputData = recipe.GetItemData(true);
        if (outputData.IsErrorItem || Total(outputData.ItemId) >= mod.Config.MealStockTarget) return false;
        var available = Stock().Where(s => s.Item.Quality == 0).OrderBy(s => s.Item.Price).ToArray();
        var planned = new Dictionary<Stack, int>();
        // Reserve exact ingredients first so category ingredients cannot claim them twice.
        foreach (var ingredient in recipe.recipeList.OrderBy(r => r.Key.StartsWith('-')))
        {
            int needed = ingredient.Value;
            foreach (var part in available)
            {
                if (!CraftingRecipe.ItemMatchesForCrafting(part.Item, ingredient.Key) || BundleNeeds(part.Item)) continue;
                // Preserve specialty eggs, valuable fish and ingredients eligible for the museum.
                if (ingredient.Key == "-5" && part.Item.ItemId is not ("176" or "180")) continue;
                if (ingredient.Key == "-4" && (part.Item.Price > 100 || part.Item.HasContextTag("fish_legendary"))) continue;
                if (LibraryMuseum.IsItemSuitableForDonation(part.Item.QualifiedItemId)) continue;
                int used = planned.GetValueOrDefault(part);
                int take = Math.Min(needed, part.Item.Stack - used);
                if (take <= 0) continue;
                planned[part] = used + take;
                needed -= take;
                if (needed == 0) break;
            }
            if (needed > 0) return false;
        }
        var meal = recipe.createItem();
        if (!Game1.player.couldInventoryAcceptThisItem(meal)) return false;
        if (!Game1.player.addItemToInventoryBool(meal, true)) return false;
        foreach (var entry in planned) entry.Key.Take(entry.Value);
        Game1.player.NotifyQuests(quest => quest.OnRecipeCrafted(recipe, meal));
        Game1.player.cookedRecipe(meal.ItemId);
        Game1.stats.checkForCookingAchievements();
        mod.Automation.Record($"Cooked {meal.DisplayName} from stored ingredients.");
        return true;
    }

}
