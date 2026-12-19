using StardewValley;
using StardewValley.Locations;
using SObject = StardewValley.Object;

namespace ValleyCompanion;

internal static class EasyShipping
{
    internal static bool BundleNeeded(Item item)
    {
        if (Game1.MasterPlayer.hasOrWillReceiveMail("JojaMember") || item is not SObject
            || Game1.getLocationFromName("CommunityCenter") is not CommunityCenter center) return false;
        return DailyAutomation.ReadPlans(center).Any(plan =>
            center.bundles[plan.Id].Count(v => v) < plan.Required && plan.Matcher.ingredients.Any(ingredient =>
                !ingredient.completed && ingredient.category != -1 && plan.Matcher.IsValidItemForThisIngredientDescription(item, ingredient)));
    }
    internal static string? BlockReason(Item item, bool protectBundles)
    {
        if (item is not SObject obj || obj.questItem.Value || !item.canBeShipped()) return "That item cannot be shipped.";
        if (protectBundles && BundleNeeded(item)) return "Kept: needed for a Community Center bundle. Change protection in F7.";
        return null;
    }
    internal static int Ship(Farmer player, int slot, bool one, bool protectBundles)
    {
        if (slot < 0 || slot >= player.Items.Count || player.Items[slot] is not Item source || BlockReason(source, protectBundles) != null) return 0;
        int count = one ? 1 : source.Stack;
        Item shipment = source.getOne(); shipment.Stack = count;
        Farm farm = Game1.getFarm();
        farm.getShippingBin(player).Add(shipment);
        if (count >= source.Stack) player.Items[slot] = null; else source.Stack -= count;
        farm.lastItemShipped = shipment;
        return count;
    }
    internal static int Retrieve(Farmer player, Item source, bool one)
    {
        Farm farm = Game1.getFarm();
        var bin = farm.getShippingBin(player);
        if (!bin.Contains(source)) return 0;
        int count = one ? 1 : Math.Min(source.Stack, Math.Max(1, source.maximumStackSize()));
        Item copy = source.getOne(); copy.Stack = count;
        Item? remaining = player.addItemToInventory(copy);
        int moved = count - (remaining?.Stack ?? 0);
        if (moved >= source.Stack) bin.Remove(source); else source.Stack -= moved;
        if (ReferenceEquals(farm.lastItemShipped, source) && !bin.Contains(source)) farm.lastItemShipped = bin.LastOrDefault();
        return moved;
    }
    internal static long Estimate(Farmer player) => Game1.getFarm().getShippingBin(player)
        .Where(i => i != null).Sum(i => (long)Math.Max(0, i.sellToStorePrice(player.UniqueMultiplayerID)) * i.Stack);
}
