using StardewModdingAPI;
using StardewValley;
using StardewValley.Buildings;
using StardewValley.Characters;
using StardewValley.Locations;
using StardewValley.Objects;

namespace ValleyCompanion;

internal sealed class MorningCare
{
    private readonly ModEntry mod;
    private readonly Action<string> record;
    private int lastDay = -1;
    internal MorningCare(ModEntry mod, Action<string> record) { this.mod = mod; this.record = record; }
    internal void Reset() => lastDay = -1;
    internal void Run()
    {
        if (Context.IsMultiplayer || !Context.IsMainPlayer || lastDay == Game1.Date.TotalDays) return;
        lastDay = Game1.Date.TotalDays;
        int bowls = 0, pets = 0, animals = 0;
        var seenPets = new HashSet<Pet>();
        var seenAnimals = new HashSet<long>();
        Utility.ForEachLocation(location =>
        {
            if (mod.Config.AutoWaterPetBowls)
                foreach (PetBowl bowl in location.buildings.OfType<PetBowl>())
                    if (!bowl.watered.Value && !bowl.isUnderConstruction()) { bowl.watered.Value = true; bowls++; }
            if (mod.Config.AutoPetPets)
                foreach (Pet pet in location.characters.OfType<Pet>())
                    if (seenPets.Add(pet) && PetOnce(pet, Game1.player)) pets++;
            if (mod.Config.MorningAnimalCare)
                foreach (FarmAnimal animal in location.Animals.Values)
                    if (seenAnimals.Add(animal.myID.Value) && !animal.wasPet.Value && !animal.wasAutoPet.Value)
                    { animal.pet(Game1.player, true); animals++; }
            return true;
        });
        if (bowls + pets + animals > 0)
            record($"Morning care: filled {bowls} pet bowl(s), petted {pets} pet(s), cared for {animals} farm animal(s).");
        if (mod.Config.AutoLearnCookingShow) LearnCookingShow();
    }

    internal static bool PetOnce(Pet pet, Farmer player)
    {
        if (pet.mutex.IsLocked() || (pet.lastPetDay.TryGetValue(player.UniqueMultiplayerID, out int day) && day == Game1.Date.TotalDays)) return false;
        // Pet.checkAction also equips hats and prompts for Butterfly Powder. Hide the
        // selected item only for this synchronous interaction so neither can happen.
        int slot = player.CurrentToolIndex;
        Item? held = player.Items.ElementAtOrDefault(slot);
        if (slot >= 0 && slot < player.Items.Count) player.Items[slot] = null;
        try { return pet.checkAction(player, pet.currentLocation); }
        finally { if (slot >= 0 && slot < player.Items.Count) player.Items[slot] = held; }
    }

    internal int LearnCookingShow()
    {
        string day = Game1.shortDayNameFromDayOfSeason(Game1.dayOfMonth);
        if (day != "Sun" && !(day == "Wed" && Game1.stats.DaysPlayed > 7)) return 0;
        TV? television = null;
        Utility.ForEachLocation(location =>
        {
            if (location is FarmHouse) television ??= location.furniture.OfType<TV>().FirstOrDefault();
            return true;
        });
        if (television == null || television.Location.IsGreenRainingHere()) return 0;
        var known = Game1.player.cookingRecipes.Keys.ToHashSet();
        typeof(TV).GetMethod("getWeeklyRecipe", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic,
            null, Type.EmptyTypes, null)!.Invoke(television, null);
        string[] learned = Game1.player.cookingRecipes.Keys.Where(k => !known.Contains(k)).ToArray();
        foreach (string recipe in learned) record($"Queen of Sauce: learned {new CraftingRecipe(recipe, true).DisplayName}.");
        return learned.Length;
    }
}
