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
    internal static partial class Items
    {
        public static void AddToRunItemPool(string itemId)
        {
            if (!System.Enum.TryParse(itemId, out EItem eItem) || CustomItems.ContainsKey(eItem))
                return;
            if (RunUnlockables.availableItems == null)
                return;

            Data.Initialize();
            ItemData itemData = null;
            if (Data.ItemData != null)
                Data.ItemData.TryGetValue(eItem, out itemData);
            if (itemData == null)
                itemData = DataManager.Instance?.GetItem(eItem);
            if (itemData == null || !itemData.inItemPool || !IsTurnedOn(itemData))
                return;

            var banished = RunUnlockables.banishedItems;
            if (banished != null && banished.Contains(itemData))
                return;

            AccessTools.Method(typeof(RunUnlockables), "AddItemToPool")
                .Invoke(null, new object[] { itemData });
        }

        public static void EnableAlwaysToggle()
        {
            foreach (var weapon in DataManager.Instance.unsortedWeapons)
                weapon.canAlwaysToggle = true;
            foreach (var tome in DataManager.Instance.unsortedTomes)
                tome.canAlwaysToggle = true;
            foreach (var item in DataManager.Instance.unsortedItems)
            {
                if (CustomItems.ContainsKey(item.eItem))
                    continue;
                item.canAlwaysToggle = true;
            }

            UI.UnlocksTab.RefreshItems();
        }

        internal static bool IsTurnedOn(UnlockableBase unlockable)
        {
            var inactivated = SaveManager.Instance.progression.inactivated;
            if (inactivated == null)
                return true;
            return !inactivated.Contains(unlockable.GetInternalName());
        }

        internal static bool InCatalog(ItemData item)
        {
            if (item == null)
                return false;
            if (CustomItems.ContainsKey(item.eItem))
                return true;
            return ItemNames.Has("items", item.eItem.ToString());
        }

        internal static bool IsLastEnabled(ItemData item)
        {
            if (!CountsForRarity(item.rarity))
                return false;
            var items = DataManager.Instance.unsortedItems;
            for (int i = 0; i < items.Count; i++)
            {
                var other = items[i];
                if (other == null || other.eItem == item.eItem)
                    continue;
                if (other.rarity != item.rarity)
                    continue;
                if (CustomItems.ContainsKey(other.eItem))
                    continue;
                if (!IsTurnedOn(other))
                    continue;
                if (!Save.IsPassiveUnlocked(other.eItem.ToString()))
                    continue;
                return false;
            }
            return true;
        }

        internal static void DropTurnedOffFromPool()
        {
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
            for (int r = 0; r < rarities.Length; r++)
            {
                if (!pool.TryGetValue(rarities[r], out var list) || list == null)
                    continue;
                for (int i = list.Count - 1; i >= 0; i--)
                {
                    var entry = list[i];
                    if (entry != null && (!IsTurnedOn(entry) || !InCatalog(entry)))
                    {
                        list.RemoveAt(i);
                        ArchipelagoChests.InvalidateRollableItems();
                    }
                }
            }
        }

        internal static void SyncRunPool(ItemData item)
        {
            DropTurnedOffFromPool();
            if (!IsTurnedOn(item) || !item.inItemPool || !InCatalog(item))
                return;
            var pool = RunUnlockables.availableItems;
            if (pool == null)
                return;
            if (pool.TryGetValue(item.rarity, out var list) && list != null)
            {
                for (int i = 0; i < list.Count; i++)
                {
                    var entry = list[i];
                    if (entry != null && entry.eItem == item.eItem)
                        return;
                }
            }
            AddToRunItemPool(item.eItem.ToString());
        }

        static bool CountsForRarity(EItemRarity rarity)
        {
            return rarity == EItemRarity.Common
                || rarity == EItemRarity.Rare
                || rarity == EItemRarity.Epic
                || rarity == EItemRarity.Legendary
                || rarity == EItemRarity.Corrupted
                || rarity == EItemRarity.Quest;
        }
    }

    [HarmonyPatch(typeof(UnlockContainer), "ToggleActivation")]
    public static class ItemToggleActivationPatch
    {
        static bool _blocked;

        public static bool Prefix(UnlockContainer __instance)
        {
            _blocked = false;
            var unlockable = __instance.unlockable;
            if (unlockable == null)
                return true;
            var item = unlockable.TryCast<ItemData>();
            if (item == null || !Items.IsTurnedOn(item) || Items.CustomItems.ContainsKey(item.eItem))
                return true;
            if (!Save.IsPassiveUnlocked(item.eItem.ToString()))
                return true;
            if (!Items.IsLastEnabled(item))
                return true;

            _blocked = true;
            var message = "Keep at least one " + item.rarity + " item on";
            var toggle = __instance.activationToggle;
            if (toggle != null)
                Utils.ShowPopup(message, toggle.transform.position);
            else
                Utils.ShowPopup(message);
            return false;
        }

        public static void Postfix(UnlockContainer __instance)
        {
            if (_blocked)
                return;
            var unlockable = __instance.unlockable;
            if (unlockable == null)
                return;
            var item = unlockable.TryCast<ItemData>();
            if (item == null || Items.CustomItems.ContainsKey(item.eItem))
                return;
            Items.SyncRunPool(item);
        }
    }

    [HarmonyPatch(typeof(RunUnlockables), "OnNewRunStarted")]
    public static class RunPoolTogglePatch
    {
        public static void Postfix()
        {
            Items.DropTurnedOffFromPool();
        }
    }

    [HarmonyPatch(typeof(InventoryUtility), "CanUnlockItem")]
    public static class CanUnlockItemTogglePatch
    {
        public static void Postfix(IUpgradable upgradable, ref bool __result)
        {
            if (!__result || upgradable == null)
                return;
            var box = upgradable as Il2CppObjectBase;
            if (box == null)
                return;
            var unlockable = box.TryCast<UnlockableBase>();
            if (unlockable != null && !Items.IsTurnedOn(unlockable))
                __result = false;
        }
    }

    [HarmonyPatch(typeof(UnlockUtility), nameof(UnlockUtility.GetAvailableWeapons))]
    public static class AvailableWeaponsPatch
    {
        public static void Postfix(ref Il2CppSystem.Collections.Generic.List<WeaponData> __result)
        {
            if (__result == null)
                return;
            for (int i = __result.Count - 1; i >= 0; i--)
            {
                var weapon = __result[i];
                if (weapon != null && LevelupOffers.CanOfferWeapon(weapon))
                    continue;
                __result.RemoveAt(i);
            }
        }
    }

    [HarmonyPatch(typeof(UnlockUtility), nameof(UnlockUtility.GetAvailableTomes))]
    public static class AvailableTomesPatch
    {
        public static void Postfix(ref Il2CppSystem.Collections.Generic.HashSet<TomeData> __result)
        {
            if (__result == null)
                return;
            var drop = new List<TomeData>();
            foreach (var tome in __result)
            {
                if (tome == null || !MyAchievements.IsAvailable(tome))
                    drop.Add(tome);
            }
            for (int i = 0; i < drop.Count; i++)
                __result.Remove(drop[i]);
        }
    }

    [HarmonyPatch(typeof(InventoryUtility), "GetRandomItemsShadyGuy")]
    public static class ShadyItemTogglePatch
    {
        public struct RemovedItem
        {
            public Il2CppSystem.Collections.Generic.List<ItemData> Pool;
            public int Index;
            public ItemData Item;
        }

        public static void Prefix(out List<RemovedItem> __state)
        {
            __state = new List<RemovedItem>();
            Items.DropTurnedOffFromPool();
            var pool = RunUnlockables.availableItems;
            if (pool == null)
                return;
            var banished = RunUnlockables.banishedItems;
            foreach (var pair in pool)
            {
                var items = pair.Value;
                if (items == null)
                    continue;
                for (var i = items.Count - 1; i >= 0; i--)
                {
                    var item = items[i];
                    if (ArchipelagoChests.CanReceive(item)
                        && (banished == null || !banished.Contains(item)))
                        continue;
                    __state.Add(new RemovedItem { Pool = items, Index = i, Item = item });
                    items.RemoveAt(i);
                }
            }
        }

        public static void Finalizer(List<RemovedItem> __state)
        {
            if (__state == null)
                return;
            for (var i = __state.Count - 1; i >= 0; i--)
            {
                var removed = __state[i];
                removed.Pool.Insert(removed.Index, removed.Item);
            }
        }
    }

    [HarmonyPatch(typeof(InventoryUtility), "GetRandomItemsMoai")]
    public static class MoaiItemTogglePatch
    {
        public static void Prefix()
        {
            Items.DropTurnedOffFromPool();
        }
    }
}