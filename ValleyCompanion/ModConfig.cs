using StardewModdingAPI;

namespace ValleyCompanion;

public sealed class ModConfig
{
    public bool Enabled { get; set; } = true;
    public bool ShowHud { get; set; } = true;
    public int HudX { get; set; } = 16;
    public int HudY { get; set; } = 96;
    public int SpeedBonus { get; set; } = 1;
    public int ExtraPickupTiles { get; set; } = 4;
    public float IdleStaminaPerSecond { get; set; } = 1;
    public float FoodBuffDurationMultiplier { get; set; } = 2;
    public bool AutoPetNearbyAnimals { get; set; } = true;
    public int PetRadiusTiles { get; set; } = 3;
    public bool RefillWateringCanNearWater { get; set; } = true;
    public bool MorningCropWatering { get; set; } = true;
    public bool MorningAnimalFeeding { get; set; } = true;
    public int FishingBarExtraPixels { get; set; } = 48;
    public bool BubbleFinder { get; set; } = true;
    public bool AutoHookFish { get; set; } = true;
    public bool AutoRefillBait { get; set; } = true;
    public bool AutoReplaceTackle { get; set; } = true;
    public int FishingWaitPercent { get; set; } = 65;
    public bool EasyShippingEnabled { get; set; } = true;
    public bool ProtectBundleShipping { get; set; } = true;
    public SButton ShippingKey { get; set; } = SButton.V;
    public SButton MuseumKey { get; set; } = SButton.I;
    public bool BedtimeReview { get; set; } = true;
    public bool DonateFromChests { get; set; } = true;
    public bool DonateSpareMuseumItems { get; set; } = true;
    public bool AutoShipExtras { get; set; } = true;
    public int SaleCopiesToKeep { get; set; } = 1;
    public bool ContinuousSmelting { get; set; } = true;
    public bool AutoProcessMachines { get; set; } = true;
    public int ProduceReserve { get; set; } = 5;
    public bool AutoSmelt { get; set; } = true;
    public int BarStockTarget { get; set; } = 5;
    public bool AutoCook { get; set; } = true;
    public string StockMeal { get; set; } = "Fried Egg";
    public int MealStockTarget { get; set; } = 3;
    public bool RefillHotbar { get; set; } = true;
    public bool QuestReminders { get; set; } = true;
    public SButton ShopKey { get; set; } = SButton.O;
    public SButton KitchenKey { get; set; } = SButton.K;
    public bool CollectMachineGoods { get; set; } = true;
    public int MeleeDamageBonus { get; set; } = 75;
    public int LuckBonus { get; set; } = 5;
    public int MonsterDamageReduction { get; set; } = 65;
    public int HitRecoveryMs { get; set; } = 1500;
    public int EmergencyFoodPercent { get; set; } = 55;
    public int ShaftCushionPercent { get; set; } = 75;
    public int CavernRockLimit { get; set; } = 4;
    public SButton DescendKey { get; set; } = SButton.G;
    public bool QuickDescent { get; set; } = true;
    public bool MiningFinder { get; set; } = true;
    public bool HiddenLadderFinder { get; set; } = true;
    public bool MineHealthWarning { get; set; } = true;
    public bool ForageFinder { get; set; } = true;
    public bool AutoCollectForage { get; set; } = true;
    public bool MorningReminder { get; set; } = true;
    public bool AutoDonateBundles { get; set; } = true;
    public bool AutoSortChests { get; set; } = true;
    public bool SharedStorageEnabled { get; set; } = true;
    public bool ReplaceChestMenus { get; set; } = true;
    public SButton StorageKey { get; set; } = SButton.B;
    public bool AutoWaterPetBowls { get; set; } = true;
    public bool AutoPetPets { get; set; } = true;
    public bool MorningAnimalCare { get; set; } = true;
    public bool AutoLearnCookingShow { get; set; } = true;
    public bool AutoCollectBundleRewards { get; set; } = true;
    public bool AutoGreetVillagers { get; set; } = true;
    public int GreetingRadiusTiles { get; set; } = 3;
    public bool ActivityNotifications { get; set; } = true;
    public SButton RewardsKey { get; set; } = SButton.F4;
    public SButton DashboardKey { get; set; } = SButton.F6;
    public SButton SettingsKey { get; set; } = SButton.F7;
    public SButton HudKey { get; set; } = SButton.F5;

    public void Normalize()
    {
        SaleCopiesToKeep = Math.Clamp(SaleCopiesToKeep, 1, 99);
        MealStockTarget = Math.Clamp(MealStockTarget, 1, 50);
        MeleeDamageBonus = Math.Clamp(MeleeDamageBonus, 0, 200);
        LuckBonus = Math.Clamp(LuckBonus, 0, 10);
        MonsterDamageReduction = Math.Clamp(MonsterDamageReduction, 0, 90);
        HitRecoveryMs = Math.Clamp(HitRecoveryMs, 0, 3000);
        EmergencyFoodPercent = Math.Clamp(EmergencyFoodPercent, 0, 80);
        ShaftCushionPercent = Math.Clamp(ShaftCushionPercent, 0, 100);
        CavernRockLimit = Math.Clamp(CavernRockLimit, 0, 20);
        ProduceReserve = Math.Clamp(ProduceReserve, 0, 99);
        BarStockTarget = Math.Clamp(BarStockTarget, 1, 100);
        StockMeal = string.IsNullOrWhiteSpace(StockMeal) ? "Fried Egg" : StockMeal.Trim();
        SpeedBonus = Math.Clamp(SpeedBonus, 0, 4);
        ExtraPickupTiles = Math.Clamp(ExtraPickupTiles, 0, 12);
        IdleStaminaPerSecond = float.IsFinite(IdleStaminaPerSecond)
            ? Math.Clamp(IdleStaminaPerSecond, 0, 5) : 1;
        FoodBuffDurationMultiplier = float.IsFinite(FoodBuffDurationMultiplier)
            ? Math.Clamp(FoodBuffDurationMultiplier, 1, 4) : 2;
        PetRadiusTiles = Math.Clamp(PetRadiusTiles, 1, 8);
        GreetingRadiusTiles = Math.Clamp(GreetingRadiusTiles, 1, 6);
        FishingBarExtraPixels = Math.Clamp(FishingBarExtraPixels, 0, 192);
        FishingWaitPercent = Math.Clamp(FishingWaitPercent, 25, 100);
        HudX = Math.Max(0, HudX);
        HudY = Math.Max(0, HudY);
    }
}
