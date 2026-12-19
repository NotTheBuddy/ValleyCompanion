using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewValley;
using StardewValley.Locations;
using StardewValley.Tools;
using SObject = StardewValley.Object;

namespace ValleyCompanion;

internal sealed class FieldAssist
{
    internal sealed record Marker(Vector2 Tile, string Label, Color Color);
    private readonly ModEntry mod;
    private List<Marker> markers = new();
    private GameLocation? scannedLocation;
    private bool healthWarned;
    private static readonly HashSet<string> ValuableStones = new() { "2", "4", "6", "8", "10", "12", "14", "44", "46", "95", "290", "751", "764", "765", "816", "817", "818", "819", "843", "844", "849", "850" };
    internal FieldAssist(ModEntry mod) { this.mod = mod; }
    internal void Reset() { markers.Clear(); scannedLocation = null; healthWarned = false; }
    internal void InvalidateScan() => scannedLocation = null;

    internal static bool IsForage(SObject obj) => obj.IsSpawnedObject && obj.CanBeGrabbed && !obj.bigCraftable.Value
        && !obj.questItem.Value && !obj.isTemporarilyInvisible && obj.isForage() && obj.Stack == 1 && obj.Type is not ("Crafting" or "interactive");
    internal static bool IsNode(SObject obj) => obj.IsBreakableStone() && (ValuableStones.Contains(obj.ItemId) || obj.ItemId.StartsWith("CalicoEggStone_"));
    internal static bool IsMine(GameLocation location) => location is MineShaft or VolcanoDungeon;
    internal static string Bearing(Vector2 from, Vector2 to)
    {
        Vector2 delta = to - from;
        string direction = (delta.Y < -2 ? "N" : delta.Y > 2 ? "S" : "") + (delta.X < -2 ? "W" : delta.X > 2 ? "E" : "");
        return $"{(direction.Length == 0 ? "nearby" : direction)}, {Vector2.Distance(from, to):0} tiles";
    }

    internal List<Marker> Scan(GameLocation location)
    {
        var result = new List<Marker>();
        if (mod.Config.BubbleFinder && location.fishSplashPoint.Value != Point.Zero)
            result.Add(new(location.fishSplashPoint.Value.ToVector2(), string.IsNullOrEmpty(location.fishFrenzyFish.Value) ? "BUBBLES" : "FISH FRENZY", Color.Cyan));
        foreach (var pair in location.Objects.Pairs)
        {
            if (mod.Config.ForageFinder && IsForage(pair.Value)) result.Add(new(pair.Key, "FORAGE", Color.LightGreen));
            else if (mod.Config.ForageFinder && pair.Value.ItemId is "590" or "SeedSpot") result.Add(new(pair.Key, "DIG", Color.Gold));
            else if (mod.Config.MiningFinder && IsNode(pair.Value)) result.Add(new(pair.Key, "ORE / GEM", Color.Orange));
            if (mod.Config.HiddenLadderFinder && location is MineShaft mine
                && LadderFinder.WillRevealExit(mine, (int)pair.Key.X, (int)pair.Key.Y, Game1.player))
                result.Add(new(pair.Key, "BREAK FOR EXIT", Color.Violet));
        }
        if (mod.Config.MiningFinder && location is MineShaft && location.Map?.GetLayer("Buildings") is { } layer)
            for (int y = 0; y < layer.LayerHeight; y++)
                for (int x = 0; x < layer.LayerWidth; x++)
                    if (layer.Tiles[x, y] is { } tile && tile.TileSheet.Id == "mine" && tile.TileIndex is 173 or 174)
                        result.Add(new(new(x, y), tile.TileIndex == 174 ? "SHAFT" : "LADDER", Color.Lime));
        return result;
    }

    internal void Refresh()
    {
        scannedLocation = Game1.player.currentLocation;
        markers = Scan(scannedLocation);
    }

    internal bool ShouldWarn(Farmer player)
    {
        if (!IsMine(player.currentLocation) || player.health > player.maxHealth * .45f) healthWarned = false;
        if (!mod.Config.MineHealthWarning || !IsMine(player.currentLocation) || healthWarned || player.health <= 0
            || player.health > player.maxHealth * .3f) return false;
        healthWarned = true; return true;
    }

    internal int CollectNearby(Farmer player)
    {
        if (!mod.Config.AutoCollectForage || player.UsingTool || player.isRidingHorse() || player.IsSitting()) return 0;
        GameLocation location = player.currentLocation;
        foreach (var pair in location.Objects.Pairs.ToArray())
        {
            if (!IsForage(pair.Value) || Vector2.Distance(player.Tile, pair.Key) > 1.5f
                || !player.couldInventoryAcceptThisItem(pair.Value)
                || location.characters.Any(n => Vector2.Distance(n.Tile, pair.Key) < 1.5f)) continue;
            location.checkAction(new xTile.Dimensions.Location((int)pair.Key.X, (int)pair.Key.Y), Game1.viewport, player);
            // One pickup per second, using vanilla forage quality, XP and professions.
            return location.Objects.ContainsKey(pair.Key) ? 0 : 1;
        }
        return 0;
    }

    internal IEnumerable<string> Hud()
    {
        if (scannedLocation != Game1.player.currentLocation) Refresh();
        var player = Game1.player;
        if (mod.Config.BubbleFinder && player.CurrentTool is FishingRod rod)
        {
            Marker? bubble = markers.FirstOrDefault(m => m.Label is "BUBBLES" or "FISH FRENZY");
            yield return bubble == null ? "Bubbles: none here | F6 Fishing: other locations" : $"{bubble.Label}: {Bearing(player.Tile, bubble.Tile)}";
            yield return mod.Fishing.Supplies(rod);
        }
        if (mod.Config.MiningFinder && IsMine(player.currentLocation))
        {
            Marker? exit = markers.Where(m => m.Label is "LADDER" or "SHAFT").OrderBy(m => Vector2.DistanceSquared(player.Tile, m.Tile)).FirstOrDefault();
            yield return exit == null ? "Mine exit: no revealed ladder/shaft" : $"{exit.Label}: {Bearing(player.Tile, exit.Tile)}";
            yield return $"Ore/gem nodes: {markers.Count(m => m.Label == "ORE / GEM")}";
        }
        if (mod.Config.HiddenLadderFinder && player.currentLocation is MineShaft mine)
        {
            Marker? target = markers.Where(m => m.Label == "BREAK FOR EXIT").OrderBy(m => Vector2.DistanceSquared(player.Tile, m.Tile)).FirstOrDefault();
            if (mine.mustKillAllMonstersToAdvance()) yield return "Exit: clear this floor's monsters first";
            else if (target != null) yield return $"Break PURPLE rock: {Bearing(player.Tile, target.Tile)}";
            else if (!mine.ladderHasSpawned && mine.shouldCreateLadderOnThisLevel()) yield return "No exit rock yet - break a rock or defeat enemies";
        }
        if (mod.Config.ForageFinder && !IsMine(player.currentLocation))
        {
            Marker? closest = markers.Where(m => m.Label is "FORAGE" or "DIG").OrderBy(m => Vector2.DistanceSquared(player.Tile, m.Tile)).FirstOrDefault();
            if (closest != null) yield return $"{closest.Label}: {Bearing(player.Tile, closest.Tile)}";
        }
        if (CavernAssist.InCavern(player.currentLocation) && mod.Cavern != null)
            foreach (string hint in mod.Cavern.Hints((MineShaft)player.currentLocation)) yield return hint;
        if (mod.Config.MineHealthWarning && IsMine(player.currentLocation) && player.health <= player.maxHealth * .3f)
            yield return "LOW HEALTH - eat or head for the exit!";
    }

    internal static List<string> BubbleReport()
    {
        var lines = new List<string> { "LIVE BUBBLE LOCATIONS", "Locations with active bubbles in the current game state; no spawn predictions.", "Directions are straight-line bearings, not walking routes. Some spots may be out of casting range.", "" };
        Utility.ForEachLocation(location =>
        {
            if (location.fishSplashPoint.Value != Point.Zero)
            {
                Point p = location.fishSplashPoint.Value;
                string frenzy = string.IsNullOrEmpty(location.fishFrenzyFish.Value) ? "Bubbles" : "Frenzy: " + ItemRegistry.GetDataOrErrorItem(location.fishFrenzyFish.Value).DisplayName;
                lines.Add($"{location.DisplayName}: {frenzy} at tile {p.X}, {p.Y}" + (location == Game1.player.currentLocation ? " - " + Bearing(Game1.player.Tile, p.ToVector2()) : ""));
            }
            return true;
        });
        if (lines.Count == 4) lines.Add("No active bubble spots found right now. Check again as the day progresses.");
        return lines;
    }

    internal void Draw(SpriteBatch b)
    {
        if (scannedLocation != Game1.player.currentLocation) Refresh();
        foreach (Marker marker in markers)
        {
            if (marker.Label is "BUBBLES" or "FISH FRENZY" && Game1.player.CurrentTool is not FishingRod) continue;
            if (marker.Label == "BREAK FOR EXIT" && (Game1.player.currentLocation is not MineShaft mine
                || !LadderFinder.WillRevealExit(mine, (int)marker.Tile.X, (int)marker.Tile.Y, Game1.player))) continue;
            Vector2 at = Game1.GlobalToLocal(Game1.viewport, marker.Tile * 64);
            if (at.X < -64 || at.Y < -64 || at.X > Game1.viewport.Width || at.Y > Game1.viewport.Height) continue;
            var rect = new Rectangle((int)at.X + 2, (int)at.Y + 2, 60, 60);
            Color color = marker.Color * .85f;
            b.Draw(Game1.staminaRect, new Rectangle(rect.X, rect.Y, rect.Width, 3), color);
            b.Draw(Game1.staminaRect, new Rectangle(rect.X, rect.Bottom - 3, rect.Width, 3), color);
            b.Draw(Game1.staminaRect, new Rectangle(rect.X, rect.Y, 3, rect.Height), color);
            b.Draw(Game1.staminaRect, new Rectangle(rect.Right - 3, rect.Y, 3, rect.Height), color);
            if (marker.Label is "BUBBLES" or "FISH FRENZY" or "LADDER" or "SHAFT" or "BREAK FOR EXIT")
                b.DrawString(Game1.smallFont, marker.Label, at - new Vector2(0, 23), marker.Color, 0, Vector2.Zero, .7f, SpriteEffects.None, 1);
        }
    }
}
