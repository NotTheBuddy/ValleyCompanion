using System.Runtime.CompilerServices;
using HarmonyLib;
using Microsoft.Xna.Framework;
using StardewModdingAPI;
using StardewValley;
using StardewValley.Locations;
using StardewValley.Monsters;
using SObject = StardewValley.Object;

namespace ValleyCompanion;

internal sealed class CavernAssist
{
    private readonly ModEntry mod;
    internal static bool IsSnack(string id) => id is "194" or "195" or "196" or "216" or "424" or "426" or "403" or "78" or "404" or "410" or "296";
    private static CavernAssist? current;
    private sealed class FloorProgress { public int Broken; }
    private ConditionalWeakTable<MineShaft, FloorProgress> floors = new();
    private double nextMeal;
    private bool foodError;
    internal CavernAssist(ModEntry mod) => this.mod = mod;
    internal void Install()
    {
        current = this;
        new Harmony(mod.ModManifest.UniqueID).PatchAll(typeof(CavernAssist).Assembly);
    }
    internal void Reset() { floors = new(); nextMeal = 0; foodError = false; }
    private bool Active => mod.Config.Enabled && Context.IsWorldReady && !Context.IsMultiplayer && !Game1.eventUp;

    internal static bool InCavern(GameLocation location) =>
        location is MineShaft mine && mine.mineLevel > 120 && !mine.isSideBranch() && mine.getMineArea() == 121;

    [HarmonyPatch(typeof(Farmer), nameof(Farmer.takeDamage))]
    private static class Guard
    {
        private static void Prefix(Farmer __instance, ref int damage, Monster damager, out int __state)
        {
            __state = -1;
            if (current?.Active != true || __instance != Game1.player || damager == null || damage <= 0) return;
            __state = __instance.health;
            damage = Math.Max(1, (int)Math.Ceiling(damage * (100 - current.mod.Config.MonsterDamageReduction) / 100d));
        }
        private static void Postfix(Farmer __instance, int __state)
        {
            if (__state > __instance.health && __instance.health > 0 && __instance.temporarilyInvincible && current != null)
                __instance.currentTemporaryInvincibilityDuration += current.mod.Config.HitRecoveryMs;
        }
    }

    [HarmonyPatch(typeof(MineShaft), nameof(MineShaft.enterMineShaft))]
    private static class Landing
    {
        private static void Prefix(MineShaft __instance, out int __state) =>
            __state = current?.Active == true && __instance == Game1.player.currentLocation && InCavern(__instance) ? Game1.player.health : -1;
        private static void Postfix(int __state)
        {
            if (__state <= 0 || current == null) return;
            int loss = Math.Max(0, __state - Game1.player.health);
            Game1.player.health += (int)((long)loss * current.mod.Config.ShaftCushionPercent / 100);
        }
    }

    [HarmonyPatch(typeof(GameLocation), nameof(GameLocation.OnStoneDestroyed))]
    private static class RockExit
    {
        private static void Postfix(GameLocation __instance, int x, int y, Farmer who)
        {
            if (current?.Active != true || who != Game1.player || __instance != who.currentLocation || __instance is not MineShaft mine) return;
            current.AfterRock(mine, x, y);
        }
    }

    internal void AfterRock(MineShaft mine, int x, int y)
    {
        if (mod.Config.CavernRockLimit <= 0 || !InCavern(mine) || mine.mustKillAllMonstersToAdvance()
            || !mine.shouldCreateLadderOnThisLevel() || mine.ladderHasSpawned) return;
        var floor = floors.GetOrCreateValue(mine);
        if (++floor.Broken < mod.Config.CavernRockLimit) return;
        if (FindExit(mine, new Vector2(x, y), false) != null) return;
        mine.createLadderDown(x, y);
        mod.Fields.InvalidateScan();
    }

    internal static Point? FindExit(MineShaft mine, Vector2 from, bool preferLadder)
    {
        var layer = mine.Map?.GetLayer("Buildings");
        if (layer == null) return null;
        int preferredIndex = preferLadder ? 173 : 174;
        Point? best = null;
        bool bestPreferred = false;
        float bestDistance = float.MaxValue;
        for (int y = 0; y < layer.LayerHeight; y++)
            for (int x = 0; x < layer.LayerWidth; x++)
            {
                var tile = layer.Tiles[x, y];
                if (tile?.TileSheet.Id != "mine" || tile.TileIndex is not (173 or 174)) continue;
                bool preferred = tile.TileIndex == preferredIndex;
                float distance = Vector2.DistanceSquared(from, new(x, y));
                if (best == null || (preferred && !bestPreferred) || (preferred == bestPreferred && distance < bestDistance))
                { best = new Point(x, y); bestDistance = distance; bestPreferred = preferred; }
            }
        return best;
    }

    internal void Descend()
    {
        if (!Active || !mod.Config.QuickDescent || !Context.IsPlayerFree || Game1.fadeToBlack || Game1.player.health <= 0
            || Game1.player.currentLocation is not MineShaft mine || !InCavern(mine)) return;
        bool preferLadder = mod.Helper.Input.IsDown(SButton.LeftShift) || mod.Helper.Input.IsDown(SButton.RightShift);
        var tile = FindExit(mine, Game1.player.Tile, preferLadder);
        if (tile is Point p)
            mine.checkAction(new xTile.Dimensions.Location(p.X, p.Y), Game1.viewport, Game1.player);
        else Game1.addHUDMessage(new HUDMessage(mine.mustKillAllMonstersToAdvance()
            ? "Defeat the monsters to open this floor's exit." : "Break a rock to uncover an exit.", HUDMessage.newQuest_type));
    }

    internal IEnumerable<string> Hints(MineShaft mine)
    {
        if (Context.IsMultiplayer) yield break;
        if (mod.Config.QuickDescent) yield return $"{mod.Config.DescendKey}: take open exit | Shift: prefer ladder";
        if (mod.Config.CavernRockLimit > 0 && !mine.ladderHasSpawned && !mine.mustKillAllMonstersToAdvance()
            && FindExit(mine, Game1.player.Tile, false) == null)
        {
            int left = Math.Max(1, mod.Config.CavernRockLimit - floors.GetOrCreateValue(mine).Broken);
            yield return $"Exit within {left} more rock{(left == 1 ? "" : "s")}";
        }
    }

    internal void CheckFood()
    {
        if (foodError || !Active || !Context.IsPlayerFree || Game1.isFestival() || !Game1.shouldTimePass() ||
            Game1.fadeToBlack || Game1.dialogueUp || Game1.player.UsingTool) return;
        try
        {
            double now = Game1.currentGameTime.TotalGameTime.TotalSeconds;
            if (now < nextMeal) return;
            nextMeal = now + (TrySnack(Game1.player) ? 4 : 0.75);
        }
        catch (Exception ex)
        {
            foodError = true;
            mod.Monitor.Log($"Emergency food paused: {ex}", LogLevel.Error);
        }
    }

    private static bool HasUnreservedSnack(Farmer player, SObject item)
    {
        if (!EasyShipping.BundleNeeded(item)) return true;
        if (Game1.getLocationFromName("CommunityCenter") is not CommunityCenter center) return false;
        long reserve = DailyAutomation.ReadPlans(center)
            .Where(plan => center.bundles[plan.Id].Count(done => done) < plan.Required)
            .Sum(plan => plan.Matcher.ingredients.Where(i => !i.completed && i.category != -1
                && plan.Matcher.IsValidItemForThisIngredientDescription(item, i)).Sum(i => (long)i.stack));
        return player.Items.Where(i => i != null && item.canStackWith(i)).Sum(i => (long)i.Stack) > reserve;
    }

    internal bool TrySnack(Farmer player)
    {
        if (mod.Config.EmergencyFoodPercent <= 0 || player.health <= 0 || player.health * 100 > player.maxHealth * mod.Config.EmergencyFoodPercent
            || player.isEating || player.UsingTool || player.isRidingHorse() || player.isInBed.Value || player.hasBuff("6") || player.hasBuff("25")) return false;
        if (InCavern(player.currentLocation) && player.team.SpecialOrderRuleActive("SC_NO_FOOD")) return false;
        if (!FieldAssist.IsMine(player.currentLocation) && !player.currentLocation.characters.OfType<Monster>()
            .Any(m => m.Health > 0 && Vector2.DistanceSquared(player.Tile, m.Tile) <= 64)) return false;
        int missing = player.maxHealth - player.health;
        // Plain everyday provisions, with the closest useful healing amount first.
        var snack = player.Items.OfType<SObject>()
            .Where(i => !i.bigCraftable.Value && !i.questItem.Value && !i.modData.Any() && string.IsNullOrEmpty(i.orderData.Value)
                && IsSnack(i.ItemId))
            .Select(i => (Item: i, HP: i.healthRecoveredOnConsumption()))
            .Where(s => s.HP > 0)
            .OrderByDescending(s => Math.Min(missing, s.HP)).ThenBy(s => s.HP).ThenBy(s => s.Item.Price)
            .FirstOrDefault(s => HasUnreservedSnack(player, s.Item));
        if (snack.Item == null) return false;
        int slot = player.Items.IndexOf(snack.Item);
        player.eatObject((SObject)snack.Item.getOne());
        if (!player.isEating) return false;
        player.Items[slot] = snack.Item.ConsumeStack(1);
        Game1.addHUDMessage(new HUDMessage($"Emergency snack: {snack.Item.DisplayName}", HUDMessage.newQuest_type));
        return true;
    }
}
