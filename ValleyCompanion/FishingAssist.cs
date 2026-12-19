using System.Runtime.CompilerServices;
using StardewModdingAPI;
using StardewValley;
using StardewValley.Tools;
using SObject = StardewValley.Object;

namespace ValleyCompanion;

internal sealed class FishingAssist
{
    private readonly ModEntry mod;
    private ConditionalWeakTable<FishingRod, RodState> states = new();
    private sealed class RodState
    {
        public bool AdjustedWait, HookAttempted;
        public SObject? BaitTemplate, ObservedBait;
    }
    internal FishingAssist(ModEntry mod) { this.mod = mod; }
    internal void Reset() => states = new();

    internal void Tick()
    {
        if (!Context.IsWorldReady || Context.IsMultiplayer || !mod.Config.Enabled
            || Game1.eventUp || Game1.isFestival() || Game1.activeClickableMenu != null || !Game1.shouldTimePass()
            || Game1.player.CurrentTool is not FishingRod rod) return;
        Observe(rod);
        AdjustWait(rod, mod.Config.FishingWaitPercent);
        if (mod.Config.AutoHookFish) Hook(rod, Game1.player);
    }

    private RodState Observe(FishingRod rod)
    {
        RodState state = states.GetOrCreateValue(rod);
        SObject? bait = rod.GetBait();
        if (bait != null && !ReferenceEquals(bait, state.ObservedBait))
        {
            state.BaitTemplate = (SObject)bait.getOne();
            state.ObservedBait = bait;
        }
        // Remember each tackle slot separately, including advanced rods with two slots.
        for (int i = 1; i < rod.AttachmentSlotsCount; i++)
            if (rod.attachments[i] is SObject tackle)
                rod.modData[$"Owner.ValleyCompanion/Tackle{i}"] = tackle.QualifiedItemId;
        return state;
    }

    internal void AdjustWait(FishingRod rod, int percent)
    {
        RodState state = states.GetOrCreateValue(rod);
        if (!rod.isFishing || rod.timeUntilFishingBite <= 0) { state.AdjustedWait = false; return; }
        if (state.AdjustedWait) return;
        state.AdjustedWait = true;
        float original = rod.timeUntilFishingBite;
        rod.timeUntilFishingBite = Math.Min(original, Math.Max(350, original * Math.Clamp(percent, 25, 100) / 100f));
    }

    internal bool Hook(FishingRod rod, Farmer player)
    {
        RodState state = states.GetOrCreateValue(rod);
        if (!rod.isFishing || !rod.isNibbling) { state.HookAttempted = false; return false; }
        if (state.HookAttempted || rod.hit || rod.isReeling || rod.pullingOutOfWater || rod.fishCaught || !player.UsingTool) return false;
        state.HookAttempted = true;
        // Use the same native hook action as the game's Auto-Hook enchantment.
        rod.DoFunction(player.currentLocation, (int)rod.bobber.X, (int)rod.bobber.Y, 1, player);
        return true;
    }

    internal int Restock(FishingRod rod, Farmer player)
    {
        RodState state = Observe(rod);
        if (player.UsingTool || rod.isFishing || rod.isCasting || rod.isTimingCast || rod.pullingOutOfWater || rod.showingTreasure) return 0;
        int moved = 0;
        if (mod.Config.AutoRefillBait && rod.AttachmentSlotsCount > 0)
        {
            SObject? current = rod.GetBait();
            SObject template = current ?? state.BaitTemplate ?? ItemRegistry.Create<SObject>("(O)685");
            // Never switch a targeted/deluxe bait to another type or consume quest bait.
            if (current == null || current.Stack <= 10)
                for (int i = 0; i < player.Items.Count; i++)
                    if (player.Items[i] is SObject source && source.Category == -21 && !source.questItem.Value && template.canStackWith(source))
                    {
                        int amount = Math.Min(source.Stack, template.maximumStackSize() - (current?.Stack ?? 0));
                        if (amount <= 0) break;
                        if (current == null) { current = (SObject)source.getOne(); current.Stack = 0; rod.attachments[0] = current; }
                        current.Stack += amount;
                        if (amount >= source.Stack) player.Items[i] = null; else source.Stack -= amount;
                        moved += amount;
                        if (current.Stack >= current.maximumStackSize()) break;
                    }
        }
        if (mod.Config.AutoReplaceTackle)
            for (int slot = 1; slot < rod.AttachmentSlotsCount; slot++)
            {
                if (rod.attachments[slot] != null || !rod.modData.TryGetValue($"Owner.ValleyCompanion/Tackle{slot}", out string? wanted)) continue;
                for (int i = 0; i < player.Items.Count; i++)
                    if (player.Items[i] is SObject source && source.Category == -22 && !source.questItem.Value
                        && source.QualifiedItemId == wanted && source.uses.Value < FishingRod.maxTackleUses)
                    {
                        // Move the exact tackle object so its remaining durability is preserved.
                        rod.attachments[slot] = source;
                        player.Items[i] = null;
                        moved++; break;
                    }
            }
        Observe(rod);
        return moved;
    }

    internal string Supplies(FishingRod rod)
    {
        SObject? bait = rod.GetBait();
        string baitText = rod.AttachmentSlotsCount == 0 ? "no bait slot" : bait == null ? "bait EMPTY" : $"{bait.DisplayName}: {bait.Stack}";
        var tackle = rod.GetTackle().Where(t => t != null).Select(t => $"{Math.Max(0, FishingRod.maxTackleUses - t.uses.Value)} uses");
        return "Rod: " + baitText + (rod.AttachmentSlotsCount > 1 ? " | Tackle: " + (tackle.Any() ? string.Join(" / ", tackle) : "EMPTY") : "");
    }
}
