using System.Runtime.CompilerServices;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewModdingAPI;
using StardewModdingAPI.Events;
using StardewModdingAPI.Utilities;
using StardewValley;
using StardewValley.Buffs;
using StardewValley.Menus;
using StardewValley.TerrainFeatures;
using StardewValley.Tools;

namespace ValleyCompanion;

public sealed class ModEntry : Mod
{
    private const string BuffId = "Owner.ValleyCompanion.Comfort";
    private readonly PerScreen<Session> sessions = new(() => new Session());
    private IGenericModConfigMenuApi? configMenu;
    internal ModConfig Config { get; private set; } = new();
    internal DailyAutomation Automation { get; private set; } = null!;
    internal SharedStorage Shared { get; private set; } = new();
    internal FishingAssist Fishing { get; private set; } = null!;
    internal FieldAssist Fields { get; private set; } = null!;
    internal CavernAssist Cavern { get; private set; } = null!;
    internal FarmJournal Journal { get; private set; } = null!;
    internal bool RunningAutomation { get; private set; }
    private bool outdoorFailed;
    private IRemoteCraftingApi? crafting;

    private sealed class Session
    {
        public ConditionalWeakTable<Buff, object> ExtendedBuffs = new();
        public string[] HudLines = Array.Empty<string>();
        public int LastSpeed = -1;
        public int LastMagnet = -1;
        public int LastAttack = -1;
        public int LastLuck = -1;
        public int Seconds;
    }

    public override void Entry(IModHelper helper)
    {
        Config = helper.ReadConfig<ModConfig>();
        Config.Normalize();
        helper.WriteConfig(Config);
        Automation = new DailyAutomation(this);
        Shared.Organizer = Automation.Storage.Sort;
        Fishing = new FishingAssist(this);
        Fields = new FieldAssist(this);
        Cavern = new CavernAssist(this);
        Journal = new FarmJournal(this);
        Cavern.Install();
        helper.Events.Player.Warped += (_, e) => { if (e.IsLocalPlayer) Journal.Visit(e.OldLocation, e.NewLocation); };
        helper.Events.GameLoop.DayEnding += (_, _) => Journal.Archive();
        helper.Events.GameLoop.ReturnedToTitle += (_, _) => Journal.Reset();
        helper.Events.GameLoop.GameLaunched += OnGameLaunched;
        helper.Events.GameLoop.SaveLoaded += (_, _) => RefreshHud();
        helper.Events.GameLoop.DayStarted += OnDayStarted;
        helper.Events.GameLoop.OneSecondUpdateTicked += OnSecond;
        helper.Events.GameLoop.ReturnedToTitle += (_, _) => { sessions.ResetAllScreens(); Automation.Reset(); Fishing.Reset(); Fields.Reset(); Cavern.Reset(); outdoorFailed = false; };
        helper.Events.GameLoop.UpdateTicked += (_, e) =>
        {
            if (e.IsMultipleOf(15)) Cavern.CheckFood();
            if (outdoorFailed || !e.IsMultipleOf(3)) return;
            try { Fishing.Tick(); }
            catch (Exception ex) { outdoorFailed = true; Monitor.Log($"Fishing assistance paused after an error: {ex}", LogLevel.Error); }
        };
        helper.Events.Display.RenderedWorld += (_, e) =>
        {
            if (Context.IsWorldReady && Config.Enabled && Config.ShowHud && Game1.activeClickableMenu == null && !Game1.eventUp) Fields.Draw(e.SpriteBatch);
        };
        helper.Events.World.ObjectListChanged += (_, e) =>
        {
            if (Context.IsWorldReady && e.Location == Game1.player.currentLocation)
                Fields.InvalidateScan(); // Recompute mine predictions immediately after a rock is removed.
        };
        helper.Events.Display.RenderedHud += DrawHud;
        helper.Events.Display.MenuChanged += OnMenuChanged;
        helper.Events.Input.ButtonPressed += OnButton;
        helper.ConsoleCommands.Add("valley_status", "Print Valley Companion's daily report.", (_, _) =>
        {
            if (!Context.IsWorldReady) { Monitor.Log("Load a farm first.", LogLevel.Info); return; }
            Monitor.Log(string.Join(Environment.NewLine, Reports.Today(Config)), LogLevel.Info);
        });
        helper.ConsoleCommands.Add("valley_menu", "Open the Valley Companion planner after loading a farm.", (_, _) =>
        {
            if (Context.IsWorldReady && !Game1.eventUp)
                Game1.activeClickableMenu = new CompanionMenu(this);
        });
        helper.ConsoleCommands.Add("valley_settings", "Open Valley Companion settings.", (_, _) => OpenSettings());
        helper.ConsoleCommands.Add("valley_rewards", "Collect earned bundle rewards remotely.", (_, _) => Automation.OpenRewards());
        helper.ConsoleCommands.Add("valley_storage", "Open your shared storage.", (_, _) => OpenStorage());
        helper.ConsoleCommands.Add("valley_shops", "Choose a remote shop.", (_, _) => OpenShops());
        helper.ConsoleCommands.Add("valley_kitchen", "Open the portable kitchen.", (_, _) => OpenKitchen());
        helper.ConsoleCommands.Add("valley_ship", "Open shipping from anywhere.", (_, _) => OpenShipping());
        helper.ConsoleCommands.Add("valley_bubbles", "List currently active fishing bubbles.", (_, _) =>
        {
            if (Context.IsWorldReady) Monitor.Log(string.Join(Environment.NewLine, FieldAssist.BubbleReport()), LogLevel.Info);
        });
        Monitor.Log($"Valley Companion loaded. {Config.DashboardKey} opens the planner, {Config.SettingsKey} opens settings, {Config.HudKey} toggles the HUD.", LogLevel.Info);
    }

    private void OnGameLaunched(object? sender, GameLaunchedEventArgs e)
    {
        crafting = Helper.ModRegistry.GetApi<IRemoteCraftingApi>("leclair.bettercrafting");
        Automation.Initialize();
        Shared.Initialize(Helper);
        configMenu = Helper.ModRegistry.GetApi<IGenericModConfigMenuApi>("spacechase0.GenericModConfigMenu");
        if (configMenu is null) return;
        configMenu.Register(ModManifest, () => Config = new ModConfig(), () =>
        {
            Config.Normalize();
            Helper.WriteConfig(Config);
            if (Context.IsWorldReady) { ApplyComfort(); RefreshHud(); }
        });
        void Section(string name) => configMenu.AddSectionTitle(ModManifest, () => name);
        void Toggle(string name, Func<bool> get, Action<bool> set, string tip) =>
            configMenu.AddBoolOption(ModManifest, get, set, () => name, () => tip);
        void Number(string name, Func<int> get, Action<int> set, int min, int max, string tip) =>
            configMenu.AddNumberOption(ModManifest, get, set, () => name, () => tip, min, max);
        Section("Dashboard and controls");
        Toggle("Enable conveniences", () => Config.Enabled, v => Config.Enabled = v,
            "Off keeps the planner, checklist and storage search available. On allows inventory changes, the journal and any automation you enable.");
        Toggle("Show on-screen checklist", () => Config.ShowHud, v => Config.ShowHud = v, "F5 toggles this while playing.");
        Toggle("Morning reminder", () => Config.MorningReminder, v => Config.MorningReminder = v, "Shows a short reminder when you wake up.");
        Number("Checklist horizontal position", () => Config.HudX, v => Config.HudX = v, 0, 2000, "Pixels from the left edge; clamped to the screen.");
        Number("Checklist vertical position", () => Config.HudY, v => Config.HudY = v, 0, 1500, "Pixels from the top edge; clamped to the screen.");
        configMenu.AddKeybind(ModManifest, () => Config.DashboardKey, v => Config.DashboardKey = v, () => "Open dashboard");
        configMenu.AddKeybind(ModManifest, () => Config.SettingsKey, v => Config.SettingsKey = v, () => "Open settings");
        configMenu.AddKeybind(ModManifest, () => Config.HudKey, v => Config.HudKey = v, () => "Toggle checklist");
        Section("Everyday comfort");
        Toggle("Automatically donate bundle items", () => Config.AutoDonateBundles, v => Config.AutoDonateBundles = v,
            "Uses exactly the required items from your backpack for unlocked Community Center bundles. Waits for full quantities. Single-player only; does not spend gold.");
        Toggle("Enable shared storage", () => Config.SharedStorageEnabled, v => Config.SharedStorageEnabled = v,
            "Single-player chest search works with conveniences off. Enable conveniences to move items and organize chests.");
        Toggle("Open shared view when clicking chests", () => Config.ReplaceChestMenus, v => Config.ReplaceChestMenus = v,
            "Requires conveniences and shared storage. Hold Ctrl to open the original chest menu.");
        configMenu.AddKeybind(ModManifest, () => Config.StorageKey, v => Config.StorageKey = v, () => "Shared storage key");
        Toggle("Fill pet bowls each morning", () => Config.AutoWaterPetBowls, v => Config.AutoWaterPetBowls = v, "Fills built pet bowls automatically.");
        Toggle("Pet cats and dogs each day", () => Config.AutoPetPets, v => Config.AutoPetPets = v, "Uses the normal daily pet interaction, once per pet.");
        Toggle("Care for farm animals each morning", () => Config.MorningAnimalCare, v => Config.MorningAnimalCare = v, "Applies the game's auto-petter benefit. Manual petting can still add its normal extra benefit.");
        Toggle("Learn Queen of Sauce recipes", () => Config.AutoLearnCookingShow, v => Config.AutoLearnCookingShow = v, "Learns the recipe actually airing on Sunday/Wednesday if you own a TV.");
        Toggle("Collect earned bundle rewards", () => Config.AutoCollectBundleRewards, v => Config.AutoCollectBundleRewards = v, "Collects only rewards that fit completely in your backpack. Others stay unclaimed.");
        Toggle("Greet nearby villagers", () => Config.AutoGreetVillagers, v => Config.AutoGreetVillagers = v,
            "Grants the normal daily conversation friendship when passing an awake villager you have met. Once per day, with a greeting notification. Does not give gifts.");
        Number("Greeting distance (tiles)", () => Config.GreetingRadiusTiles, v => Config.GreetingRadiusTiles = v, 1, 6, "Only villagers in your current location.");
        Toggle("Show automation notifications", () => Config.ActivityNotifications, v => Config.ActivityNotifications = v,
            "Donation, daily care, recipe and greeting receipts are also saved in F6 > Activity.");
        configMenu.AddKeybind(ModManifest, () => Config.RewardsKey, v => Config.RewardsKey = v, () => "Collect bundle rewards");
        Number("Movement speed bonus", () => Config.SpeedBonus, v => Config.SpeedBonus = v, 0, 4, "Adds a reversible buff. Zero uses normal speed.");
        Number("Extra pickup radius (tiles)", () => Config.ExtraPickupTiles, v => Config.ExtraPickupTiles = v, 0, 12, "Adds to your normal item magnet radius.");
        configMenu.AddNumberOption(ModManifest, () => Config.IdleStaminaPerSecond, v => Config.IdleStaminaPerSecond = v,
            () => "Idle stamina recovery / second", () => "Only while standing still in active play. Never while using tools, in menus, or during events.", 0f, 5f, 0.5f);
        configMenu.AddNumberOption(ModManifest, () => Config.FoodBuffDurationMultiplier, v => Config.FoodBuffDurationMultiplier = v,
            () => "New food/drink buff duration", () => "Multiplier for newly applied food/drink buffs only. Existing extensions expire naturally.", 1f, 4f, 0.5f);
        Toggle("Refill cans beside water", () => Config.RefillWateringCanNearWater, v => Config.RefillWateringCanNearWater = v,
            "Refills watering cans in your inventory when you stand beside a valid water tile.");
        Section("Farm chores");
        Toggle("Pet nearby farm animals", () => Config.AutoPetNearbyAnimals, v => Config.AutoPetNearbyAnimals = v,
            "Pets unpetted animals near you once per day using the normal pet interaction. Host/single-player only.");
        Number("Pet radius (tiles)", () => Config.PetRadiusTiles, v => Config.PetRadiusTiles = v, 1, 8, "Walk through the barn, coop, or pasture.");
        Toggle("Water farm crops each morning", () => Config.MorningCropWatering, v => Config.MorningCropWatering = v,
            "Waters living crops on the farm and in the greenhouse at day start. Host only. Does not harvest, grow, or fertilize crops.");
        Toggle("Fill animal troughs each morning", () => Config.MorningAnimalFeeding, v => Config.MorningAnimalFeeding = v,
            "Uses the game's feeding routine and your stored hay. Host only; does not create hay.");
        Section("Combat and Skull Cavern");
        Number("Melee damage bonus (%)", () => Config.MeleeDamageBonus, v => Config.MeleeDamageBonus = v, 0, 200, "Adds to the game's attack multiplier for normal melee weapon swings.");
        Number("Extra luck levels", () => Config.LuckBonus, v => Config.LuckBonus = v, 0, 10, "Adds buff luck to your farmer. The TV reports separate daily luck.");
        Number("Monster damage reduction (%)", () => Config.MonsterDamageReduction, v => Config.MonsterDamageReduction = v, 0, 90, "Reduces incoming monster base damage before the game applies defense.");
        Number("Extra recovery after a hit (ms)", () => Config.HitRecoveryMs, v => Config.HitRecoveryMs = v, 0, 3000, "Adds breathing room after a monster injures you.");
        Number("Eat healing food below HP (%)", () => Config.EmergencyFoodPercent, v => Config.EmergencyFoodPercent = v, 0, 80, "Uses one carried everyday snack during danger. Zero disables.");
        Number("Shaft fall damage reduction (%)", () => Config.ShaftCushionPercent, v => Config.ShaftCushionPercent = v, 0, 100, "Softens the landing when you choose to jump into a Skull Cavern shaft.");
        Number("Rocks until a cavern exit", () => Config.CavernRockLimit, v => Config.CavernRockLimit = v, 0, 20, "Guarantees an exit by this many broken rocks on ordinary Skull Cavern floors. Zero uses normal rolls.");
        Toggle("Use revealed cavern exits remotely", () => Config.QuickDescent, v => Config.QuickDescent = v, "Press G to use a revealed shaft or ladder on your current floor. Shafts still ask before you jump.");
        configMenu.AddKeybind(ModManifest, () => Config.DescendKey, v => Config.DescendKey = v, () => "Use revealed cavern exit");
        Section("Shared supplies");
        Toggle("Collect ready machine goods", () => Config.CollectMachineGoods, v => Config.CollectMachineGoods = v, "Collects ready gems, honey, mushrooms, tree products and other machine goods into shared chests. Repeating machines start their next cycle.");
        configMenu.AddKeybind(ModManifest, () => Config.ShopKey, v => Config.ShopKey = v, () => "Open remote shops");
        Toggle("Refill low hotbar stacks", () => Config.RefillHotbar, v => Config.RefillHotbar = v, "Tops up food, seeds and bait from matching stored stacks when three or fewer are left. Target is ten.");
        Toggle("Remind me about expiring quests", () => Config.QuestReminders, v => Config.QuestReminders = v, "Shows a checklist reminder for quests on their final day.");
        Toggle("Donate bundle items from chests", () => Config.DonateFromChests, v => Config.DonateFromChests = v, "Combines backpack and chest stacks for unlocked bundles.");
        Toggle("Donate museum spares", () => Config.DonateSpareMuseumItems, v => Config.DonateSpareMuseumItems = v, "Donates one missing exhibit when you have a spare in ordinary chests.");
        Toggle("Ship spare collectibles", () => Config.AutoShipExtras, v => Config.AutoShipExtras = v, "Ships spare Treasure Chests and selected already-donated artifacts. Keep: and Manual: chests are private.");
        Number("Copies of each collectible to keep", () => Config.SaleCopiesToKeep, v => Config.SaleCopiesToKeep = v, 1, 99, "Counts copies across eligible chests. V can undo a shipment before bed.");
        Toggle("Organize shared chests automatically", () => Config.AutoSortChests, v => Config.AutoSortChests = v, "Assigns category chests and routes items. Keep: and Manual: chests are excluded; machine groups sort separately.");
        Toggle("Automatically run processors", () => Config.AutoProcessMachines, v => Config.AutoProcessMachines = v, "Loads dairy, eggs, wool, produce, recycling and charcoal machines from shared storage. Finished goods return to chests.");
        Number("Raw produce to keep per type", () => Config.ProduceReserve, v => Config.ProduceReserve = v, 0, 99, "Keeps this many of each matching produce stack type for cooking and planting. Milk, ordinary eggs and wool can all be processed.");
        Toggle("Smelt all available ore", () => Config.ContinuousSmelting, v => Config.ContinuousSmelting = v, "Keep smelting until ore or coal runs short. Turn off to use the bar stock target.");
        Toggle("Smelt from stored ore and coal", () => Config.AutoSmelt, v => Config.AutoSmelt = v, "Runs your placed furnaces from ordinary chests. Stores completed bars in your chests when there is room.");
        Number("Target stock per bar type", () => Config.BarStockTarget, v => Config.BarStockTarget = v, 1, 100, "Counts bars in storage, backpack and furnaces. Applies when continuous smelting is off.");
        Toggle("Cook a supply of meals", () => Config.AutoCook, v => Config.AutoCook = v, "Cooks your selected learned recipe from stored normal-quality ingredients into your backpack.");
        configMenu.AddTextOption(ModManifest, () => Config.StockMeal, v => Config.StockMeal = v, () => "Meal to keep stocked",
            () => "Choose a recipe your farmer knows.", DataLoader.CookingRecipes(Game1.content).Keys.OrderBy(name => name).ToArray());
        Number("Meals to keep stocked", () => Config.MealStockTarget, v => Config.MealStockTarget = v, 1, 50, "Counts meals in your backpack and ordinary chests.");
        configMenu.AddKeybind(ModManifest, () => Config.KitchenKey, v => Config.KitchenKey = v, () => "Open portable kitchen");
        Section("Fishing");
        Toggle("Find fishing bubbles", () => Config.BubbleFinder, v => Config.BubbleFinder = v, "Hold a rod for bubble directions and a cyan marker. F6 Fishing lists active spots in other locations.");
        Toggle("Hook bites automatically", () => Config.AutoHookFish, v => Config.AutoHookFish = v, "Hooks a real bite using the normal action. You still play the catching minigame. Single-player, outside festivals.");
        Toggle("Refill bait from backpack", () => Config.AutoRefillBait, v => Config.AutoRefillBait = v, "Tops up matching bait when 10 or fewer remain. Empty unconfigured rods use basic bait if available. Does not refill while casting.");
        Toggle("Replace spent tackle from backpack", () => Config.AutoReplaceTackle, v => Config.AutoReplaceTackle = v, "Replaces empty tackle slots with the last type used there, if carried. Preserves durability and consumes the spare.");
        Number("Fishing wait (percent of normal)", () => Config.FishingWaitPercent, v => Config.FishingWaitPercent = v, 25, 100, "65 means 35% shorter waits; 100 restores normal waits. Each wait is adjusted only once.");
        Number("Extra fishing bar height", () => Config.FishingBarExtraPixels, v => Config.FishingBarExtraPixels = v, 0, 192,
            "Adds pixels once when each fishing minigame starts; capped at 90% of the track. Zero disables.");
        Section("Shipping, mining and foraging");
        Toggle("Offer a bedtime haul review", () => Config.BedtimeReview, v => Config.BedtimeReview = v, "Adds a review option to your bed. Choose the extras to ship, then go to sleep.");
        configMenu.AddKeybind(ModManifest, () => Config.MuseumKey, v => Config.MuseumKey = v, () => "Open museum and artifact guide");
        Toggle("Ship from anywhere", () => Config.EasyShippingEnabled, v => Config.EasyShippingEnabled = v, "V opens your real shipping bin. Click to ship or retrieve any queued item before bedtime. Single-player.");
        Toggle("Protect needed bundle items when shipping", () => Config.ProtectBundleShipping, v => Config.ProtectBundleShipping = v, "The V shipping screen keeps matching items for unfinished Community Center bundles, including locked rooms. Applies only to this screen.");
        configMenu.AddKeybind(ModManifest, () => Config.ShippingKey, v => Config.ShippingKey = v, () => "Shipping key");
        Toggle("Highlight ore and revealed mine exits", () => Config.MiningFinder, v => Config.MiningFinder = v, "Orange outlines: ore/gem nodes. Green: already revealed mine ladders/shafts. HUD gives exit direction.");
        Toggle("Find rocks that reveal mine exits", () => Config.HiddenLadderFinder, v => Config.HiddenLadderFinder = v, "Purple BREAK FOR EXIT markers predict rocks that reveal a ladder or shaft if broken next. Updates as rocks, monsters and luck change. Infested floors require combat.");
        Toggle("Warn about low health in mines", () => Config.MineHealthWarning, v => Config.MineHealthWarning = v, "Warns at 30% health; resets after healing above 45% or leaving. Does not use food automatically.");
        Toggle("Find forage and artifact spots", () => Config.ForageFinder, v => Config.ForageFinder = v, "Green forage outlines, gold dig spots, and a direction to the nearest. Dig spots still need your hoe.");
        Toggle("Pick up nearby ground forage", () => Config.AutoCollectForage, v => Config.AutoCollectForage = v, "Picks up one natural forage item per second within 1.5 tiles using normal quality, XP and professions. Waits if full; skips crops and quests. Single-player.");
    }

    private void OnButton(object? sender, ButtonPressedEventArgs e)
    {
        if (Game1.activeClickableMenu is ShippingMenu shipping && e.Button == Config.ShippingKey)
        { shipping.exitThisMenu(); Helper.Input.Suppress(e.Button); return; }
        if (Game1.activeClickableMenu is SharedStorageMenu storageMenu && e.Button == Config.StorageKey && !storageMenu.IsSearching)
        {
            storageMenu.exitThisMenu(); Helper.Input.Suppress(e.Button); return;
        }
        if (Game1.activeClickableMenu is CompanionMenu && e.Button == Config.DashboardKey)
        {
            Game1.exitActiveMenu();
            Helper.Input.Suppress(e.Button);
            return;
        }
        if (!Context.IsPlayerFree) return;
        if (e.Button == Config.MuseumKey && Config.Enabled)
        { Journal.Open(JournalView.Museum); Helper.Input.Suppress(e.Button); }
        else if (e.Button == Config.ShippingKey && Config.Enabled && (Helper.Input.IsDown(SButton.LeftShift) || Helper.Input.IsDown(SButton.RightShift)))
        { Journal.Open(CavernAssist.InCavern(Game1.currentLocation) ? JournalView.Cavern : JournalView.Today); Helper.Input.Suppress(e.Button); }
        else if (e.Button == Config.StorageKey && Config.SharedStorageEnabled
            && !Helper.Input.IsDown(SButton.LeftControl) && !Helper.Input.IsDown(SButton.RightControl)
            && !Helper.Input.IsDown(SButton.LeftShift) && !Helper.Input.IsDown(SButton.RightShift)
            && !Helper.Input.IsDown(SButton.LeftAlt) && !Helper.Input.IsDown(SButton.RightAlt))
        {
            OpenStorage(); Helper.Input.Suppress(e.Button);
        }
        else if (e.Button == Config.DescendKey && Config.Enabled && Config.QuickDescent && CavernAssist.InCavern(Game1.player.currentLocation))
        {
            Cavern.Descend();
            Helper.Input.Suppress(e.Button);
        }
        else if (e.Button == Config.ShopKey && Config.Enabled)
        {
            OpenShops();
            Helper.Input.Suppress(e.Button);
        }
        else if (e.Button == Config.KitchenKey && Config.Enabled)
        {
            OpenKitchen();
            Helper.Input.Suppress(e.Button);
        }
        else if (e.Button == Config.ShippingKey && Config.Enabled && Config.EasyShippingEnabled)
        { OpenShipping(); Helper.Input.Suppress(e.Button); }
        else if (e.Button == Config.DashboardKey)
        {
            Game1.activeClickableMenu = new CompanionMenu(this);
            Helper.Input.Suppress(e.Button);
        }
        else if (e.Button == Config.SettingsKey)
        {
            OpenSettings();
            Helper.Input.Suppress(e.Button);
        }
        else if (e.Button == Config.RewardsKey && Config.Enabled)
        {
            Automation.OpenRewards();
            Helper.Input.Suppress(e.Button);
        }
        else if (e.Button == Config.HudKey)
        {
            Config.ShowHud = !Config.ShowHud;
            Helper.WriteConfig(Config);
            Helper.Input.Suppress(e.Button);
        }
    }

    internal void OpenSettings()
    {
        if (configMenu != null) configMenu.OpenModMenu(ModManifest);
        else Game1.addHUDMessage(new HUDMessage("Install Generic Mod Config Menu or edit ValleyCompanion/config.json and restart.", HUDMessage.newQuest_type));
    }

    internal void OpenStorage()
    {
        if (!Context.IsPlayerFree || !Config.SharedStorageEnabled) return;
        if (Context.IsMultiplayer)
        {
            Game1.addHUDMessage(new HUDMessage("Shared storage is single-player only.", HUDMessage.newQuest_type));
            return;
        }
        Game1.activeClickableMenu = new SharedStorageMenu(Shared, allowChanges: Config.Enabled);
    }

    private static readonly (string Id, string Owner, string Label)[] Shops =
    {
        ("SeedShop", "Pierre", "Pierre - seeds and groceries"), ("FishShop", "Willy", "Willy - fishing supplies"),
        ("Blacksmith", "Clint", "Clint - ore and coal"), ("Carpenter", "Robin", "Robin - building supplies"),
        ("AnimalShop", "Marnie", "Marnie - ranch supplies"), ("Saloon", "Gus", "Gus - food and recipes")
    };

    internal void OpenShops()
    {
        if (!Context.IsPlayerFree || !Config.Enabled || Game1.isFestival()) return;
        var choices = Shops.Select(shop => new Response(shop.Id, shop.Label)).Append(new Response("Cancel", "Leave")).ToArray();
        Game1.currentLocation.createQuestionDialogue("Where would you like to shop?", choices, (_, answer) => OpenVendor(answer));
    }

    internal static bool OpenVendor(string id)
    {
        var shop = Shops.FirstOrDefault(s => s.Id == id);
        return shop.Id != null && Utility.TryOpenShopMenu(shop.Id, shop.Owner);
    }

    internal void OpenKitchen()
    {
        if (!Context.IsPlayerFree || !Config.Enabled) return;
        if (crafting?.OpenCraftingMenu(true) != true)
            Game1.addHUDMessage(new HUDMessage("The portable kitchen needs Better Crafting.", HUDMessage.newQuest_type));
    }

    internal void OpenShipping()
    {
        if (!Context.IsPlayerFree || !Config.Enabled || !Config.EasyShippingEnabled) return;
        if (Context.IsMultiplayer)
        { Game1.addHUDMessage(new HUDMessage("Remote shipping is single-player only.", HUDMessage.newQuest_type)); return; }
        Game1.activeClickableMenu = new ShippingMenu(this);
    }

    private void OnDayStarted(object? sender, DayStartedEventArgs e)
    {
        if (!Context.IsWorldReady) return;
        sessions.Value = new Session();
        Journal.Reset();
        Fields.Reset();
        if (Config.Enabled && Context.IsMainPlayer)
        {
            Utility.ForEachLocation(location =>
            {
                if (Config.MorningCropWatering && (location is Farm || location.Name == "Greenhouse"))
                    foreach (var dirt in location.terrainFeatures.Values.OfType<HoeDirt>())
                        if (dirt.crop != null && !dirt.crop.dead.Value)
                            dirt.state.Value = HoeDirt.watered;
                if (Config.MorningAnimalFeeding && location is AnimalHouse house)
                    house.feedAllAnimals();
                return true;
            });
        }
        ApplyComfort();
        RefreshHud();
        if (Config.MorningReminder)
            Game1.addHUDMessage(new HUDMessage($"Valley Companion: {Config.DashboardKey} for today's chores, people and bundles.", HUDMessage.newQuest_type));
    }

    private void OnSecond(object? sender, OneSecondUpdateTickedEventArgs e)
    {
        if (!Context.IsWorldReady) return;
        ApplyComfort();
        sessions.Value.Seconds++;
        if (!outdoorFailed)
        {
            try
            {
                Fields.Refresh();
                if (Config.Enabled && Context.IsPlayerFree && Game1.shouldTimePass() && !Game1.isFestival())
                {
                    if (!Context.IsMultiplayer)
                    {
                        if (Game1.player.CurrentTool is FishingRod rod) Fishing.Restock(rod, Game1.player);
                        Fields.CollectNearby(Game1.player);
                    }
                    if (Fields.ShouldWarn(Game1.player))
                    { Game1.addHUDMessage(new HUDMessage("Low health! Eat something or head for the mine exit.", HUDMessage.error_type)); Game1.playSound("cancel"); }
                }
            }
            catch (Exception ex) { outdoorFailed = true; Monitor.Log($"Outdoor assistance paused after an error: {ex}", LogLevel.Error); }
        }
        if (sessions.Value.Seconds % 2 == 0) RefreshHud();
        if (!Config.Enabled || !Context.IsPlayerFree || !Game1.shouldTimePass()) return;
        RunningAutomation = true;
        try { Automation.Tick(sessions.Value.Seconds); }
        finally { RunningAutomation = false; }
        Farmer player = Game1.player;
        if (Config.IdleStaminaPerSecond > 0 && !player.isMoving() && !player.UsingTool
            && player.health > 0 && player.Stamina > 0)
            player.Stamina = Math.Min(player.MaxStamina, player.Stamina + Config.IdleStaminaPerSecond);

        foreach (Buff buff in player.buffs.AppliedBuffs.Values.ToArray())
        {
            if (buff.id is not ("food" or "drink") || buff.millisecondsDuration <= 0
                || sessions.Value.ExtendedBuffs.TryGetValue(buff, out _)) continue;
            sessions.Value.ExtendedBuffs.Add(buff, new object());
            buff.millisecondsDuration = ScaleDuration(buff.millisecondsDuration, Config.FoodBuffDurationMultiplier);
            buff.totalMillisecondsDuration = ScaleDuration(buff.totalMillisecondsDuration, Config.FoodBuffDurationMultiplier);
        }

        GameLocation location = player.currentLocation;
        if (Config.AutoPetNearbyAnimals && Context.IsMainPlayer)
            foreach (FarmAnimal animal in location.Animals.Values)
                if (!animal.wasPet.Value && Vector2.Distance(animal.Position, player.Position) <= Config.PetRadiusTiles * 64)
                    animal.pet(player, false);

        if (Config.RefillWateringCanNearWater && !player.UsingTool)
        {
            Point tile = player.TilePoint;
            bool besideWater = false;
            for (int x = tile.X - 1; x <= tile.X + 1 && !besideWater; x++)
                for (int y = tile.Y - 1; y <= tile.Y + 1; y++)
                    if (location.CanRefillWateringCanOnTile(x, y)) { besideWater = true; break; }
            if (besideWater)
                foreach (WateringCan can in player.Items.OfType<WateringCan>())
                    can.WaterLeft = can.waterCanMax;
        }
    }

    internal static int ScaleDuration(int milliseconds, float multiplier) =>
        (int)Math.Min(int.MaxValue, Math.Round(milliseconds * (double)multiplier));

    private void ApplyComfort()
    {
        var state = sessions.Value;
        int attack = Context.IsMultiplayer ? 0 : Config.MeleeDamageBonus;
        int luck = Context.IsMultiplayer ? 0 : Config.LuckBonus;
        if (!Config.Enabled || (Config.SpeedBonus == 0 && Config.ExtraPickupTiles == 0 && attack == 0 && luck == 0))
        {
            Game1.player.buffs.Remove(BuffId);
            state.LastSpeed = state.LastMagnet = -1;
            return;
        }
        if (Game1.player.buffs.IsApplied(BuffId) && state.LastSpeed == Config.SpeedBonus
            && state.LastMagnet == Config.ExtraPickupTiles && state.LastAttack == attack && state.LastLuck == luck) return;
        Game1.player.buffs.Apply(new Buff(BuffId, duration: Buff.ENDLESS,
            effects: new BuffEffects
            {
                AttackMultiplier = { attack / 100f },
                LuckLevel = { luck },
                Speed = { Config.SpeedBonus },
                MagneticRadius = { Config.ExtraPickupTiles * 64 }
            }, displayName: "Valley Companion", description: "Comfort settings - F7 to adjust.")
            { visible = false });
        state.LastSpeed = Config.SpeedBonus;
        state.LastMagnet = Config.ExtraPickupTiles;
        state.LastAttack = attack;
        state.LastLuck = luck;
    }

    private void OnMenuChanged(object? sender, MenuChangedEventArgs e)
    {
        if (Context.IsWorldReady && !Context.IsMultiplayer && Config.Enabled && Config.SharedStorageEnabled && Config.ReplaceChestMenus
            && !Helper.Input.IsDown(SButton.LeftControl) && !Helper.Input.IsDown(SButton.RightControl)
            && e.NewMenu is ItemGrabMenu grab && grab.context is StardewValley.Objects.Chest chest
            && SharedStorage.IsEligible(chest) && grab.heldItem == null && Game1.activeClickableMenu == grab)
        {
            grab.exitThisMenu(false);
            Game1.activeClickableMenu = new SharedStorageMenu(Shared, allowChanges: Config.Enabled);
            return;
        }
        if (Context.IsWorldReady && Config.Enabled && e.NewMenu is BobberBar bar && Config.FishingBarExtraPixels > 0)
            bar.bobberBarHeight = Math.Max(bar.bobberBarHeight, Math.Min(510, bar.bobberBarHeight + Config.FishingBarExtraPixels));
    }

    private void RefreshHud()
    {
        if (!Context.IsWorldReady) return;
        try { sessions.Value.HudLines = Reports.Hud(Config).Concat(Config.Enabled ? Fields.Hud() : Array.Empty<string>()).Concat(Config.QuestReminders ? Reports.DueQuests().Take(1) : Array.Empty<string>()).ToArray(); }
        catch (Exception ex) { Monitor.LogOnce($"Couldn't refresh daily checklist: {ex.Message}", LogLevel.Warn); }
    }

    private void DrawHud(object? sender, RenderedHudEventArgs e)
    {
        if (!Context.IsWorldReady || !Config.ShowHud || Game1.activeClickableMenu != null
            || Game1.eventUp || !Game1.displayHUD) return;
        string[] lines = sessions.Value.HudLines;
        if (lines.Length == 0) return;
        const float scale = .75f;
        int width = Math.Min(Game1.uiViewport.Width - 16,
            (int)lines.Max(s => Game1.smallFont.MeasureString(s).X * scale) + 24);
        int height = lines.Length * 24 + 18;
        int x = Math.Clamp(Config.HudX, 0, Math.Max(0, Game1.uiViewport.Width - width));
        int y = Math.Clamp(Config.HudY, 0, Math.Max(0, Game1.uiViewport.Height - height));
        e.SpriteBatch.Draw(Game1.staminaRect, new Rectangle(x, y, width, height), new Color(20, 31, 26) * .88f);
        for (int i = 0; i < lines.Length; i++)
            e.SpriteBatch.DrawString(Game1.smallFont, lines[i], new Vector2(x + 12, y + 8 + 24 * i),
                i == 0 ? Color.LightGoldenrodYellow : Color.White, 0, Vector2.Zero, scale, SpriteEffects.None, 1);
    }
}
