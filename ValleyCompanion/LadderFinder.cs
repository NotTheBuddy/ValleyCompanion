using StardewValley;
using StardewValley.Locations;

namespace ValleyCompanion;

internal static class LadderFinder
{
    // Mirrors the read-only ladder roll in Stardew 1.6.15's checkStoneForItems.
    // Use a separate seeded RNG; never advance Game1.random or the mine's RNG.
    internal static bool WillRevealExit(MineShaft mine, int x, int y, Farmer player)
    {
        if (!MineShaft.IsGeneratedLevel(mine) || mine.ladderHasSpawned
            || mine.mustKillAllMonstersToAdvance() || !mine.shouldCreateLadderOnThisLevel()
            || !mine.Objects.TryGetValue(new(x, y), out var stone) || !stone.IsBreakableStone()) return false;

        int remaining = mine.stonesLeftOnThisLevel - 1;
        if (remaining == 0) return true;
        double chance = .02 + 1.0 / Math.Max(1, remaining) + player.LuckLevel / 100.0 + Game1.player.DailyLuck / 5.0;
        if (mine.EnemyCount == 0) chance += .04;
        if (player.hasBuff("dwarfStatue_1")) chance *= 1.25;
        Random random = Utility.CreateDaySaveRandom(x * 1000, y, mine.mineLevel);
        random.NextDouble();
        return random.NextDouble() < chance;
    }
}
