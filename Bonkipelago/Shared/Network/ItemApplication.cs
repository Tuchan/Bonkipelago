namespace Bonkipelago
{
    internal static class ArchipelagoItemApplication
    {
        public static bool TryApplyItem(string apItemName)
        {
            if (string.IsNullOrEmpty(apItemName))
                return false;

            if (apItemName == "Unlock - Shrines")
                return Shrines.UnlockCharge();
            if (apItemName == "Unlock - Moai")
                return RunInteractables.UnlockMoai();
            if (apItemName == "Unlock - Balance Shrine")
                return RunInteractables.UnlockBalance();
            if (apItemName == "Unlock - Shady Guy")
                return RunInteractables.UnlockShady();
            if (apItemName == "Unlock - Microwaves")
                return RunInteractables.UnlockMicrowave();
            if (apItemName == "Unlock - Shrine of Succ")
                return RunInteractables.UnlockSucc();
            if (apItemName == "Unlock - Pots")
                return RunInteractables.UnlockPots();
            if (apItemName == "Unlock - Tumbleweeds")
                return RunInteractables.UnlockTumbleweeds();
            if (apItemName == "Pot" || apItemName == "Unlock - Normal Pot" || apItemName == "Pot - Normal")
                return RunInteractables.UnlockPotType("Pot");
            if (apItemName == "Silver Pot" || apItemName == "Unlock - Silver Pot" || apItemName == "Pot - Silver")
                return RunInteractables.UnlockPotType("Silver");
            if (apItemName == "Unlock - Chests")
                return RunInteractables.UnlockChests();
            if (apItemName == "Unlock - Crypt")
                return RunInteractables.UnlockCrypt();
            if (apItemName == "Unlock - Difficulty Shrines")
                return RunInteractables.UnlockDifficultyShrines();
            if (apItemName == "Unlock - Greed Shrine")
                return RunInteractables.UnlockGreedShrine();
            if (apItemName == "Unlock - Boss Curse Shrine")
                return RunInteractables.UnlockDifficultyKind("Boss Curse");
            if (apItemName == "Unlock - Challenge Shrine")
                return RunInteractables.UnlockDifficultyKind("Challenge");
            if (apItemName == "Progressive - Fog")
                return Save.AddFogProgress();
            if (apItemName == ItemNames.WeaponSlot)
            {
                Save.AddWeaponSlot();
                SlotUnlocks.RefreshHud();
                return true;
            }
            if (apItemName == ItemNames.TomeSlot)
            {
                Save.AddTomeSlot();
                SlotUnlocks.RefreshHud();
                return true;
            }
            if (apItemName == ArchipelagoChests.UpgradeItem)
            {
                ArchipelagoChests.RefreshTracker();
                ArchipelagoChests.RefreshHud();
                ArchipelagoChests.SnapPriceButton();
                UI.ChestUpgrade.RefreshOpen();
                return true;
            }

            var idx = apItemName.IndexOf(" - ", System.StringComparison.Ordinal);
            if (idx < 0)
            {
                Log.Warning($"Archipelago item has no category prefix: {apItemName}");
                return false;
            }

            var category = apItemName.Substring(0, idx);
            var gameId = apItemName.Substring(idx + " - ".Length);
            if (string.IsNullOrEmpty(gameId))
                return false;

            return category switch
            {
                "Character" => Save.UnlockCharacter(ItemNames.Resolve("characters", gameId)),
                "Skin" => Save.UnlockSkin(ItemNames.Resolve("skins", gameId)),
                "Progressive Tier" => Save.AddProgressiveTier(gameId),
                "Starting Item" => ApplyStartingItem(gameId),
                "Map" => Save.UnlockMap(gameId),
                "Unlock" => UnlockVisibility(gameId),
                "Weapon" => Save.UnlockWeapon(ItemNames.Resolve("weapons", gameId)),
                "Item" => UnlockPassive(ItemNames.Resolve("items", gameId)),
                "Tome" => Save.UnlockTome(ItemNames.Resolve("tomes", gameId)),
                "Shop" => Save.UpgradeShopItem(ItemNames.Resolve("shop", gameId)),
                "Hat" => Save.UnlockHat(ItemNames.Resolve("hats", gameId)),
                "Powerup" => Powerups.Unlock(gameId),
                "Shrine Upgrade" => Shrines.Unlock(gameId),
                "Shady Guy" => RunInteractables.UnlockShadyColor(gameId),
                "Microwave" => RunInteractables.UnlockMicrowaveTier(gameId),
                "Chest" => RunInteractables.UnlockChestKind(gameId),
                "Difficulty" => RunInteractables.UnlockDifficultyKind(gameId),
                "Trap" => true,
                "Filler" => true,
                _ => UnknownCategory(category, apItemName),
            };
        }

        private static bool ApplyStartingItem(string rarity)
        {
            if (!Save.AddStartingSlot(rarity))
                return false;
            RunStartItems.Received(rarity);
            return true;
        }

        private static bool UnlockVisibility(string gameId)
        {
            if (gameId != "Fog")
                return UnknownCategory("Unlock", "Unlock - " + gameId);
            if (!Save.UnlockMapVisibility())
                return false;
            MapFog.Clear();
            return true;
        }

        private static bool UnlockPassive(string gameId)
        {
            if (!Save.UnlockPassive(gameId))
                return false;
            Items.AddToRunItemPool(gameId);
            return true;
        }

        private static bool UnknownCategory(string category, string fullName)
        {
            Log.Warning($"Unknown Archipelago item category '{category}' in {fullName}");
            return false;
        }
    }
}