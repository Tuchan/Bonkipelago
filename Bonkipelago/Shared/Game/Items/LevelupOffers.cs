#if MELONLOADER
using Il2Cpp;
using Il2CppAssets.Scripts._Data;
using Il2CppAssets.Scripts.Inventory__Items__Pickups;
using Il2CppAssets.Scripts.Inventory__Items__Pickups.Items;
using Il2CppAssets.Scripts.Inventory__Items__Pickups.Progression;
using Il2CppAssets.Scripts.Saves___Serialization.Progression.Achievements;
using Il2CppAssets.Scripts.Saves___Serialization.Progression.Unlocks;
#else
using Assets.Scripts._Data;
using Assets.Scripts.Inventory__Items__Pickups;
using Assets.Scripts.Inventory__Items__Pickups.Items;
using Assets.Scripts.Inventory__Items__Pickups.Progression;
using Assets.Scripts.Saves___Serialization.Progression.Achievements;
using Assets.Scripts.Saves___Serialization.Progression.Unlocks;
#endif
using System.Collections.Generic;
using HarmonyLib;
using Il2CppInterop.Runtime.InteropTypes;
using UnityEngine;

namespace Bonkipelago
{
    [HarmonyPatch(typeof(InventoryUtility), "GetRandomUpgrades")]
    public static class UpgradeTogglePatch
    {
        public static void Postfix(ref Il2CppSystem.Collections.Generic.List<IUpgradable> __result)
        {
            if (__result == null)
                return;
            for (int i = __result.Count - 1; i >= 0; i--)
            {
                var entry = __result[i];
                if (entry == null)
                    continue;
                var box = entry as Il2CppObjectBase;
                if (box == null)
                    continue;
                var weapon = box.TryCast<WeaponData>();
                if (weapon != null)
                {
                    if (!LevelupOffers.CanOfferWeapon(weapon))
                        __result.RemoveAt(i);
                    continue;
                }
                var tome = box.TryCast<TomeData>();
                if (tome != null && !LevelupOffers.Owns(tome) && !MyAchievements.IsAvailable(tome))
                {
                    __result.RemoveAt(i);
                    continue;
                }
                var unlockable = box.TryCast<UnlockableBase>();
                if (unlockable != null && !Items.IsTurnedOn(unlockable))
                    __result.RemoveAt(i);
            }
            LevelupOffers.Fill(__result);
        }
    }

    static class LevelupOffers
    {
        public static void Fill(Il2CppSystem.Collections.Generic.List<IUpgradable> result)
        {
            Dedupe(result);
            int want = OfferCount();
            while (result.Count > want)
                result.RemoveAt(result.Count - 1);
            Draw(result, want);
            AddItems(result, want);
        }

        static void Draw(Il2CppSystem.Collections.Generic.List<IUpgradable> result, int want)
        {
            if (result.Count >= want)
                return;
            Data.Initialize();
            var leveled = new List<Il2CppObjectBase>();
            var fresh = new List<Il2CppObjectBase>();
            foreach (var pair in Data.WeaponData)
                Consider(pair.Value, result, leveled, fresh);
            foreach (var pair in Data.TomeData)
                Consider(pair.Value, result, leveled, fresh);

            int candidates = leveled.Count + fresh.Count;
            if (candidates == 0)
                return;
            int open = want - result.Count;
            int slots = open < candidates ? open : candidates;
            float chance = candidates > 3 ? 1f / 3f : 1f / candidates;
            for (int i = 0; i < slots; i++)
            {
                var pool = PickPool(leveled, fresh, chance);
                if (pool == null)
                    return;
                int index = UnityEngine.Random.Range(0, pool.Count);
                Add(result, pool[index]);
                pool.RemoveAt(index);
            }
        }

        static void Consider(
            Il2CppObjectBase entry,
            Il2CppSystem.Collections.Generic.List<IUpgradable> result,
            List<Il2CppObjectBase> leveled,
            List<Il2CppObjectBase> fresh)
        {
            if (entry == null || Contains(result, entry))
                return;
            var upgradable = entry.TryCast<IUpgradable>();
            if (upgradable == null || !Allowed(entry))
                return;
            int level = upgradable.GetLevel();
            if (level >= upgradable.GetMaxLevel())
                return;
            if (level <= 0)
            {
                if (CanUnlock(upgradable))
                    fresh.Add(entry);
                return;
            }
            leveled.Add(entry);
        }

        internal static bool CanOfferWeapon(WeaponData weapon)
        {
            if (RunUnlockables.banishedUpgradables?.Contains(weapon) == true)
                return false;
            return MyAchievements.IsAvailable(weapon) || (Owns(weapon) && Items.IsTurnedOn(weapon));
        }

        static bool Allowed(Il2CppObjectBase entry)
        {
            var weapon = entry.TryCast<WeaponData>();
            if (weapon != null)
                return CanOfferWeapon(weapon);
            var tome = entry.TryCast<TomeData>();
            if (tome != null)
                return (Owns(tome) || MyAchievements.IsAvailable(tome)) && TurnedOn(entry);
            return false;
        }

        static bool TurnedOn(Il2CppObjectBase entry)
        {
            var unlockable = entry.TryCast<UnlockableBase>();
            return unlockable == null || Items.IsTurnedOn(unlockable);
        }

        static bool CanUnlock(IUpgradable upgradable)
        {
            var allowed = AccessTools.Method(typeof(InventoryUtility), "CanUnlockItem").Invoke(null, new object[] { upgradable });
            return allowed is bool open && open;
        }

        static List<Il2CppObjectBase> PickPool(List<Il2CppObjectBase> leveled, List<Il2CppObjectBase> fresh, float chance)
        {
            if (leveled.Count == 0)
                return fresh.Count == 0 ? null : fresh;
            if (fresh.Count == 0)
                return leveled;
            return chance > UnityEngine.Random.value ? leveled : fresh;
        }

        static void Dedupe(Il2CppSystem.Collections.Generic.List<IUpgradable> result)
        {
            for (int i = result.Count - 1; i >= 0; i--)
            {
                var entry = result[i] as Il2CppObjectBase;
                if (entry == null)
                    continue;
                for (int j = 0; j < i; j++)
                {
                    var earlier = result[j] as Il2CppObjectBase;
                    if (earlier != null && Same(earlier, entry))
                    {
                        result.RemoveAt(i);
                        break;
                    }
                }
            }
        }

        static void AddItems(Il2CppSystem.Collections.Generic.List<IUpgradable> result, int want)
        {
            if (result.Count >= want)
                return;
            var pool = RunUnlockables.availableItems;
            if (pool == null)
                return;
            var rarities = new[]
            {
                EItemRarity.Common,
                EItemRarity.Rare,
                EItemRarity.Epic,
                EItemRarity.Legendary,
                EItemRarity.Corrupted,
                EItemRarity.Quest
            };
            for (int r = 0; r < rarities.Length && result.Count < want; r++)
            {
                if (!pool.TryGetValue(rarities[r], out var list) || list == null)
                    continue;
                for (int i = 0; i < list.Count && result.Count < want; i++)
                {
                    var item = list[i];
                    if (item != null && MyAchievements.IsAvailable(item) && !Contains(result, item))
                        Add(result, item);
                }
            }
        }

        static bool Contains(Il2CppSystem.Collections.Generic.List<IUpgradable> result, Il2CppObjectBase entry)
        {
            for (int i = 0; i < result.Count; i++)
            {
                var other = result[i] as Il2CppObjectBase;
                if (other != null && Same(other, entry))
                    return true;
            }
            return false;
        }

        static bool Same(Il2CppObjectBase a, Il2CppObjectBase b)
        {
            if (a.Pointer == b.Pointer)
                return true;
            var weaponA = a.TryCast<WeaponData>();
            var weaponB = b.TryCast<WeaponData>();
            if (weaponA != null && weaponB != null)
                return weaponA.eWeapon == weaponB.eWeapon;
            var tomeA = a.TryCast<TomeData>();
            var tomeB = b.TryCast<TomeData>();
            if (tomeA != null && tomeB != null)
                return tomeA.eTome == tomeB.eTome;
            var itemA = a.TryCast<ItemData>();
            var itemB = b.TryCast<ItemData>();
            return itemA != null && itemB != null && itemA.eItem == itemB.eItem;
        }

        static void Add(Il2CppSystem.Collections.Generic.List<IUpgradable> result, Il2CppObjectBase entry)
        {
            var upgradable = entry.TryCast<IUpgradable>();
            if (upgradable != null)
                result.Add(upgradable);
        }

        static int OfferCount()
        {
            var count = AccessTools.Method(typeof(InventoryUtility), "GetNumUpgrades").Invoke(null, null);
            return count is int amount && amount > 0 ? amount : 3;
        }

        public static bool Owns(WeaponData weapon)
        {
            var inventory = GameManager.Instance != null ? GameManager.Instance.GetPlayerInventory() : null;
            var held = inventory != null && inventory.weaponInventory != null ? inventory.weaponInventory.weapons : null;
            return held != null && held.ContainsKey(weapon.eWeapon);
        }

        public static bool Owns(TomeData tome)
        {
            var inventory = GameManager.Instance != null ? GameManager.Instance.GetPlayerInventory() : null;
            var held = inventory != null ? inventory.tomeInventory : null;
            return held != null && held.HasTome(tome.eTome);
        }
    }
}