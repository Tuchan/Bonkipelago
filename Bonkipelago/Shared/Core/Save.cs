#if MELONLOADER
using Il2Cpp;
using Il2CppAssets.Scripts.Saves___Serialization.Progression.Achievements;
#else
using Assets.Scripts.Saves___Serialization.Progression.Achievements;
#endif
using System;
using System.Collections;
using System.Collections.Generic;

namespace Bonkipelago
{
    public class SaveData
    {
        public List<string> unlockedCharacters = new List<string>();
        public List<string> unlockedWeapons = new List<string>();
        public List<string> unlockedPassives = new List<string>();
        public List<string> unlockedTomes = new List<string>();
        public Dictionary<string, int> shopItemLevels = new Dictionary<string, int>();
        public List<string> unlockedHats = new List<string>();
        public List<string> unlockedSkins = new List<string>();
        public List<string> completedQuests = new List<string>();
        public Dictionary<string, List<string>> characterQuests = new Dictionary<string, List<string>>();
        public Dictionary<string, int> questKills = new Dictionary<string, int>();
        public Dictionary<string, List<string>> questTierClears = new Dictionary<string, List<string>>();
        public Dictionary<string, int> progressiveTiers = new Dictionary<string, int>();
        public Dictionary<string, int> startingSlots = new Dictionary<string, int>();
        public List<string> unlockedMaps = new List<string>();
        public List<string> unlockedPowerups = new List<string>();
        public List<string> unlockedShrineStats = new List<string>();
        public bool shrineCharge;
        public bool moaiUnlocked;
        public bool balanceShrineUnlocked;
        public bool shadyUnlocked;
        public List<string> unlockedShadyColors = new List<string>();
        public bool microwaveUnlocked;
        public bool succShrineUnlocked;
        public List<string> unlockedMicrowaveTiers = new List<string>();
        public bool potsUnlocked;
        public List<string> unlockedPotTypes = new List<string>();
        public bool tumbleweedsUnlocked;
        public bool chestsUnlocked;
        public bool cryptUnlocked;
        public List<string> unlockedChestKinds = new List<string>();
        public bool difficultyShrinesUnlocked;
        public List<string> unlockedDifficultyKinds = new List<string>();
        public Dictionary<string, int> stageWins = new Dictionary<string, int>();
        public Dictionary<string, int> characterWins = new Dictionary<string, int>();
        public Dictionary<string, int> characterTierWins = new Dictionary<string, int>();
        public bool mapVisible;
        public int fogProgress;
        public int weaponSlots;
        public int tomeSlots;
    }

    internal static class Save
    {
        public static SaveData Data { get; private set; }
        private static readonly HashSet<string> MissingSkins = new();
        private static readonly List<string> BonusSkins = new();

        static Save()
        {
            Reset();
        }

        public static void Reset()
        {
            Data = new SaveData();
            MissingSkins.Clear();
            BonusSkins.Clear();
            foreach (var skins in GameData.Skins.Values)
                Data.unlockedSkins.Add(skins[0]);
        }

        public static bool IsCharacterUnlocked(string characterName)
        {
            return !string.IsNullOrEmpty(characterName) && Data.unlockedCharacters.Contains(characterName);
        }

        public static bool UnlockCharacter(string characterName)
        {
            if (IsCharacterUnlocked(characterName))
                return false;

            Data.unlockedCharacters.Add(characterName);
            return true;
        }

        public static void ConfigureSkins(IDictionary<string, int> totals)
        {
            foreach (var (character, skins) in GameData.Skins)
            {
                if (!CharacterRoster.Includes(character))
                    continue;
                foreach (var skin in skins.Skip(1))
                {
                    if (totals.ContainsKey(ItemNames.Skin(skin)))
                        MissingSkins.Add(skin);
                    else
                        BonusSkins.Add(skin);
                }
            }
            if (MissingSkins.Count == 0)
                Data.unlockedSkins.AddRange(BonusSkins);
        }

        public static bool IsSkinUnlocked(string skinName)
        {
            return !string.IsNullOrEmpty(skinName) && Data.unlockedSkins.Contains(skinName);
        }

        public static bool UnlockSkin(string skinName)
        {
            if (IsSkinUnlocked(skinName))
                return false;

            Data.unlockedSkins.Add(skinName);
            if (MissingSkins.Remove(skinName) && MissingSkins.Count == 0)
                Data.unlockedSkins.AddRange(BonusSkins);
            return true;
        }

        public static int ProgressiveTierCount(string mapName)
        {
            if (string.IsNullOrEmpty(mapName) || !Data.progressiveTiers.TryGetValue(mapName, out var count))
                return 0;
            return count;
        }

        public static bool AddProgressiveTier(string mapName)
        {
            if (string.IsNullOrEmpty(mapName))
                return false;
            Data.progressiveTiers.TryGetValue(mapName, out var count);
            Data.progressiveTiers[mapName] = count + 1;
            return true;
        }

        public static int StartingSlotCount(string rarity)
        {
            if (string.IsNullOrEmpty(rarity) || !Data.startingSlots.TryGetValue(rarity, out var count))
                return 0;
            return count;
        }

        public static bool AddStartingSlot(string rarity)
        {
            if (rarity != "Common" && rarity != "Rare" && rarity != "Epic" && rarity != "Legendary")
                return false;
            Data.startingSlots.TryGetValue(rarity, out var count);
            Data.startingSlots[rarity] = count + 1;
            return true;
        }

        public static bool IsMapUnlocked(string mapName)
        {
            return !string.IsNullOrEmpty(mapName) && Data.unlockedMaps.Contains(mapName);
        }

        public static bool UnlockMap(string mapName)
        {
            if (IsMapUnlocked(mapName))
                return false;
            Data.unlockedMaps.Add(mapName);
            return true;
        }

        public static bool IsMapVisible()
        {
            return Data.mapVisible;
        }

        public static bool UnlockMapVisibility()
        {
            if (Data.mapVisible)
                return false;
            Data.mapVisible = true;
            return true;
        }

        public static int FogProgress()
        {
            return Data.fogProgress;
        }

        public static bool AddFogProgress()
        {
            Data.fogProgress++;
            return true;
        }

        public static int WeaponSlotCount()
        {
            return Data.weaponSlots;
        }

        public static bool AddWeaponSlot()
        {
            Data.weaponSlots++;
            return true;
        }

        public static int TomeSlotCount()
        {
            return Data.tomeSlots;
        }

        public static bool AddTomeSlot()
        {
            Data.tomeSlots++;
            return true;
        }

        public static bool IsPowerupUnlocked(string powerupId)
        {
            return !string.IsNullOrEmpty(powerupId) && Data.unlockedPowerups.Contains(powerupId);
        }

        public static bool UnlockPowerup(string powerupId)
        {
            if (IsPowerupUnlocked(powerupId))
                return false;

            Data.unlockedPowerups.Add(powerupId);
            return true;
        }

        public static bool HasShrineCharge()
        {
            return Data.shrineCharge;
        }

        public static bool UnlockShrineCharge()
        {
            if (Data.shrineCharge)
                return false;

            Data.shrineCharge = true;
            return true;
        }

        public static bool IsShrineStatUnlocked(string statId)
        {
            return !string.IsNullOrEmpty(statId) && Data.unlockedShrineStats.Contains(statId);
        }

        public static bool UnlockShrineStat(string statId)
        {
            if (IsShrineStatUnlocked(statId))
                return false;

            Data.unlockedShrineStats.Add(statId);
            return true;
        }

        public static bool HasSuccShrine()
        {
            return Data.succShrineUnlocked;
        }

        public static bool UnlockSuccShrine()
        {
            if (Data.succShrineUnlocked)
                return false;

            Data.succShrineUnlocked = true;
            return true;
        }

        public static bool HasMoai()
        {
            return Data.moaiUnlocked;
        }

        public static bool UnlockMoai()
        {
            if (Data.moaiUnlocked)
                return false;

            Data.moaiUnlocked = true;
            return true;
        }

        public static bool HasBalanceShrine()
        {
            return Data.balanceShrineUnlocked;
        }

        public static bool UnlockBalanceShrine()
        {
            if (Data.balanceShrineUnlocked)
                return false;

            Data.balanceShrineUnlocked = true;
            return true;
        }

        public static bool HasShadyGuy()
        {
            return Data.shadyUnlocked;
        }

        public static bool UnlockShadyGuy()
        {
            if (Data.shadyUnlocked)
                return false;

            Data.shadyUnlocked = true;
            return true;
        }

        public static bool HasShadyColor(string color)
        {
            return !string.IsNullOrEmpty(color) && Data.unlockedShadyColors.Contains(color);
        }

        public static bool UnlockShadyColor(string color)
        {
            if (HasShadyColor(color))
                return false;

            Data.unlockedShadyColors.Add(color);
            return true;
        }

        public static bool HasMicrowave()
        {
            return Data.microwaveUnlocked;
        }

        public static bool UnlockMicrowave()
        {
            if (Data.microwaveUnlocked)
                return false;

            Data.microwaveUnlocked = true;
            return true;
        }

        public static bool HasMicrowaveTier(string tier)
        {
            return !string.IsNullOrEmpty(tier) && Data.unlockedMicrowaveTiers.Contains(tier);
        }

        public static bool UnlockMicrowaveTier(string tier)
        {
            if (HasMicrowaveTier(tier))
                return false;

            Data.unlockedMicrowaveTiers.Add(tier);
            return true;
        }

        public static bool HasPots()
        {
            return Data.potsUnlocked;
        }

        public static bool UnlockPots()
        {
            if (Data.potsUnlocked)
                return false;

            Data.potsUnlocked = true;
            return true;
        }

        public static bool HasPotType(string type)
        {
            return !string.IsNullOrEmpty(type) && Data.unlockedPotTypes.Contains(type);
        }

        public static bool UnlockPotType(string type)
        {
            if (HasPotType(type))
                return false;

            Data.unlockedPotTypes.Add(type);
            return true;
        }

        public static bool HasTumbleweeds()
        {
            return Data.tumbleweedsUnlocked;
        }

        public static bool UnlockTumbleweeds()
        {
            if (Data.tumbleweedsUnlocked)
                return false;

            Data.tumbleweedsUnlocked = true;
            return true;
        }

        public static bool HasChests()
        {
            return Data.chestsUnlocked;
        }

        public static bool UnlockChests()
        {
            if (Data.chestsUnlocked)
                return false;

            Data.chestsUnlocked = true;
            return true;
        }

        public static bool HasCrypt()
        {
            return Data.cryptUnlocked;
        }

        public static bool UnlockCrypt()
        {
            if (Data.cryptUnlocked)
                return false;

            Data.cryptUnlocked = true;
            return true;
        }

        public static bool HasChestKind(string kind)
        {
            return !string.IsNullOrEmpty(kind) && Data.unlockedChestKinds.Contains(kind);
        }

        public static bool UnlockChestKind(string kind)
        {
            if (HasChestKind(kind))
                return false;

            Data.unlockedChestKinds.Add(kind);
            return true;
        }

        public static bool HasDifficultyShrines()
        {
            return Data.difficultyShrinesUnlocked;
        }

        public static bool UnlockDifficultyShrines()
        {
            if (Data.difficultyShrinesUnlocked)
                return false;

            Data.difficultyShrinesUnlocked = true;
            return true;
        }

        public static bool HasDifficultyKind(string kind)
        {
            return !string.IsNullOrEmpty(kind) && Data.unlockedDifficultyKinds.Contains(kind);
        }

        public static bool UnlockDifficultyKind(string kind)
        {
            if (HasDifficultyKind(kind))
                return false;

            Data.unlockedDifficultyKinds.Add(kind);
            return true;
        }

        public static bool IsWeaponUnlocked(string weaponId)
        {
            return !string.IsNullOrEmpty(weaponId) && Data.unlockedWeapons.Contains(weaponId);
        }

        public static bool UnlockWeapon(string weaponId)
        {
            if (IsWeaponUnlocked(weaponId))
                return false;

            Data.unlockedWeapons.Add(weaponId);
            return true;
        }

        public static bool IsPassiveUnlocked(string passiveId)
        {
            return !string.IsNullOrEmpty(passiveId) && Data.unlockedPassives.Contains(passiveId);
        }

        public static bool UnlockPassive(string passiveId)
        {
            if (IsPassiveUnlocked(passiveId))
                return false;

            Data.unlockedPassives.Add(passiveId);
            return true;
        }

        public static bool IsTomeUnlocked(string tomeId)
        {
            return !string.IsNullOrEmpty(tomeId) && Data.unlockedTomes.Contains(tomeId);
        }

        public static bool UnlockTome(string tomeId)
        {
            if (IsTomeUnlocked(tomeId))
                return false;

            Data.unlockedTomes.Add(tomeId);
            return true;
        }

        public static int GetShopItemLevel(string shopItemName)
        {
            return Data.shopItemLevels.TryGetValue(shopItemName, out var lv) ? lv : 0;
        }

        public static bool UpgradeShopItem(string shopItemName)
        {
            if (shopItemName == "Weapons" || shopItemName == "Tomes")
            {
                ShopUnlocks.LockSlotShopItems();
                return false;
            }
            Data.shopItemLevels[shopItemName] = GetShopItemLevel(shopItemName) + 1;
            ShopUnlocks.Apply(shopItemName);
            return true;
        }

        public static bool IsHatUnlocked(string hatId)
        {
            return !string.IsNullOrEmpty(hatId) && Data.unlockedHats.Contains(hatId);
        }

        public static bool UnlockHat(string hatId)
        {
            if (IsHatUnlocked(hatId))
                return false;

            Data.unlockedHats.Add(hatId);
            return true;
        }

        static string QuestKey(string character, string questId)
        {
            return string.IsNullOrEmpty(character) ? questId : character + "\n" + questId;
        }

        public static int QuestCount(string character, string questId)
        {
            var key = QuestKey(character, questId);
            return Data.questKills.TryGetValue(key, out var count) ? count : 0;
        }

        public static void MarkTierCleared(string character, string questId, string tier)
        {
            MarkTierCleared(QuestKey(character, questId), tier);
        }

        public static int ClearedTierCount(string character, string questId, IReadOnlyList<string> tiers)
        {
            if (tiers == null || tiers.Count == 0)
                return 0;
            if (!Data.questTierClears.TryGetValue(QuestKey(character, questId), out var cleared))
                return 0;
            var count = 0;
            for (var i = 0; i < tiers.Count; i++)
            {
                if (cleared.Contains(tiers[i]))
                    count++;
            }
            return count;
        }

        public static void MarkTierCleared(string key, string tier)
        {
            if (!Data.questTierClears.TryGetValue(key, out var cleared))
                Data.questTierClears[key] = cleared = new List<string>();
            if (cleared.Contains(tier))
                return;
            cleared.Add(tier);
            Network.QuestProgressDirty = true;
        }

        public static void MigrateQuestTierClears()
        {
            var tierQuests = new HashSet<(string Id, bool Character)>();
            foreach (var def in GameData.Quests)
            {
                if (def.Kind == "complete_tier" && def.Rule == "every" && !string.IsNullOrEmpty(def.Id))
                    tierQuests.Add((def.Id, def.Character));
            }
            if (tierQuests.Count == 0)
                return;

            var migrated = new List<string>();
            foreach (var pair in Data.questKills)
            {
                int separator = pair.Key.IndexOf('\n');
                string id = separator < 0 ? pair.Key : pair.Key.Substring(separator + 1);
                if (!tierQuests.Contains((id, separator >= 0)))
                    continue;
                migrated.Add(pair.Key);
                if (pair.Value <= 0)
                    continue;

                var legacyClears = new BitArray(new[] { pair.Value });
                var tierCount = Math.Min(QuestTiers.Names.Count, legacyClears.Length);
                for (int i = 0; i < tierCount; i++)
                {
                    if (legacyClears[i])
                        MarkTierCleared(pair.Key, QuestTiers.Names[i]);
                }
            }
            foreach (var key in migrated)
                Data.questKills.Remove(key);
            if (migrated.Count > 0)
                Network.QuestProgressDirty = true;
        }

        public static int IncrementQuestCount(string character, string questId)
        {
            var key = QuestKey(character, questId);
            Data.questKills.TryGetValue(key, out var count);
            if (count < int.MaxValue)
                count++;
            Data.questKills[key] = count;
            Network.QuestProgressDirty = true;
            return count;
        }

        public static int AddQuestTargetKill(string character, string questId, string target, int goal)
        {
            var key = QuestKey(character, questId);
            var targetKey = key + "\t" + target;
            Data.questKills.TryGetValue(targetKey, out var count);
            if (count < goal)
                count++;
            Data.questKills[targetKey] = count;
            Data.questKills.TryGetValue(key, out var best);
            if (count > best)
                Data.questKills[key] = count;
            Network.QuestProgressDirty = true;
            return count;
        }

        public static bool TryRaiseQuestCount(string character, string questId, int count)
        {
            return TryRaiseQuestCount(QuestKey(character, questId), count);
        }

        public static bool TryRaiseQuestCount(string key, int count)
        {
            if (string.IsNullOrEmpty(key) || count <= 0)
                return false;
            Data.questKills.TryGetValue(key, out var current);
            if (count <= current)
                return false;
            Data.questKills[key] = count;
            Network.QuestProgressDirty = true;
            return true;
        }

        public static bool IsQuestCompleted(string questId)
        {
            return !string.IsNullOrEmpty(questId) && Data.completedQuests.Contains(questId);
        }

        public static bool CompleteQuest(string questId)
        {
            if (IsQuestCompleted(questId))
                return false;

            Data.completedQuests.Add(questId);
            Network.QuestProgressDirty = true;
            return true;
        }

        public static bool IsCharacterQuestCompleted(string character, string questId)
        {
            return !string.IsNullOrEmpty(character)
                && !string.IsNullOrEmpty(questId)
                && Data.characterQuests.TryGetValue(character, out var list)
                && list.Contains(questId);
        }

        public static int CompletedCharacterQuests(string character)
        {
            if (string.IsNullOrEmpty(character) || !Data.characterQuests.TryGetValue(character, out var list))
                return 0;

            int count = 0;
            foreach (var def in GameData.Quests)
            {
                if (def.Character && list.Contains(def.Id))
                    count++;
            }
            return count;
        }

        public static bool CompleteCharacterQuest(string character, string questId)
        {
            if (string.IsNullOrEmpty(character) || string.IsNullOrEmpty(questId))
                return false;
            if (IsCharacterQuestCompleted(character, questId))
                return false;

            if (!Data.characterQuests.TryGetValue(character, out var list))
            {
                list = new List<string>();
                Data.characterQuests[character] = list;
            }
            list.Add(questId);
            Network.QuestProgressDirty = true;
            return true;
        }

        public static bool IsUnlocked(CharacterData data)
        {
            return IsCharacterUnlocked(data.GetInternalName());
        }

        public static bool IsUnlocked(WeaponData data)
        {
            return IsWeaponUnlocked(data.eWeapon.ToString());
        }

        public static bool IsUnlocked(TomeData data)
        {
            return IsTomeUnlocked(data.eTome.ToString());
        }

        public static bool IsUnlocked(ItemData data)
        {
            return IsPassiveUnlocked(data.eItem.ToString());
        }

        public static bool IsUnlocked(HatData data)
        {
            return IsHatUnlocked(data.eHat.ToString());
        }

        public static bool IsUnlocked(UnlockableBase unlockable)
        {
            var character = unlockable.TryCast<CharacterData>();
            if (character != null)
                return IsUnlocked(character);
            var weapon = unlockable.TryCast<WeaponData>();
            if (weapon != null)
                return IsUnlocked(weapon);
            var tome = unlockable.TryCast<TomeData>();
            if (tome != null)
                return IsUnlocked(tome);
            var item = unlockable.TryCast<ItemData>();
            if (item != null)
                return IsUnlocked(item);
            var hat = unlockable.TryCast<HatData>();
            if (hat != null)
                return IsUnlocked(hat);
            return false;
        }
    }
}