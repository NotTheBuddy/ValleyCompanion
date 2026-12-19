using Microsoft.Xna.Framework;
using StardewValley;

namespace ValleyCompanion;

public interface IRemoteCraftingApi
{
    bool OpenCraftingMenu(bool cooking, bool silent_open = false, GameLocation? location = null,
        Vector2? position = null, Rectangle? area = null, bool discover_containers = true,
        IList<Tuple<object, GameLocation?>>? containers = null, IList<string>? listed_recipes = null,
        bool discover_buildings = false);
}
