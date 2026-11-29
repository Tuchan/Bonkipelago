#if MELONLOADER
using Il2Cpp;
using Il2CppAssets.Scripts._Data.ShopItems;
#else
using Assets.Scripts._Data.ShopItems;
#endif
using System;
using System.Collections;
using HarmonyLib;
using UnityEngine;

namespace Bonkipelago
{
    internal static class ShopUnlocks
    {
        static int _refreshMax = 6;
        static int _skipMax = 6;
        static int _banishMax = 6;
        static int _configuration;

        public static void Configure(int refresh, int skip, int banish)
        {
            _refreshMax = Math.Clamp(refresh, 1, 20);
            _skipMax = Math.Clamp(skip, 1, 20);
            _banishMax = Math.Clamp(banish, 1, 20);
            _configuration++;
            if (!WriteChargeMax())
                Loader.StartCoroutine(ConfigureWhenReady());
        }

        static IEnumerator ConfigureWhenReady()
        {
            var configuration = _configuration;
            for (var i = 0; i < 300; i++)
            {
                if (configuration != _configuration)
                    yield break;
                if (WriteChargeMax())
                    yield break;
                yield return null;
            }
        }

        public static void Apply(string shopItemName)
        {
            if (!Enum.TryParse(shopItemName, out EShopItem item))
            {
                Log.Warning("Unknown shop item " + shopItemName);
                return;
            }

            var level = Save.GetShopItemLevel(shopItemName);
            Write(item, level);
            Log.Msg("Shop " + shopItemName + " level " + level);
        }

        public static void LockSlotShopItems()
        {
            Write(EShopItem.Weapons, 0);
            Write(EShopItem.Tomes, 0);
        }

        public static void Sync()
        {
            foreach (var pair in Save.Data.shopItemLevels)
            {
                if (!Enum.TryParse(pair.Key, out EShopItem item))
                    continue;
                Write(item, pair.Value);
            }
            LockSlotShopItems();
        }

        static bool WriteChargeMax()
        {
            var rows = Cache.FindAllObjects<ShopItemData>();
            var seen = 0;
            for (int i = 0; i < rows.Length; i++)
            {
                var data = rows[i];
                if (data == null || !IsChargeShopItem(data.eShopItem))
                    continue;
                data.maxLevel = data.eShopItem == EShopItem.Refresh ? _refreshMax
                    : data.eShopItem == EShopItem.Skip ? _skipMax : _banishMax;
                seen++;
            }
            if (seen == 0)
                return false;
            UI.ShopTab.RefreshOpen();
            return true;
        }

        static void Write(EShopItem item, int level)
        {
            if (IsSlotShopItem(item))
                level = 0;
            var saved = SaveManager.Instance.progression.shopItems;
            if (IsSlotShopItem(item) && saved[item] == level)
                return;
            saved[item] = level;
            if (item == EShopItem.Toggler && level > 0)
                Items.EnableAlwaysToggle();
            if (item != EShopItem.Boombox || !UI.MenuVisibility.IsMapsVisible())
                return;
            var maps = Cache.FindAllObjects<MapSelectionUi>();
            for (int i = 0; i < maps.Length; i++)
                maps[i].jukebox.SetActive(level > 0);
        }

        public static bool IsSlotShopItem(ShopItemData data)
        {
            return data != null && IsSlotShopItem(data.eShopItem);
        }

        public static bool IsChargeShopItem(EShopItem item)
        {
            return item == EShopItem.Refresh || item == EShopItem.Skip || item == EShopItem.Banish;
        }

        static bool IsSlotShopItem(EShopItem item)
        {
            return item == EShopItem.Weapons || item == EShopItem.Tomes;
        }
    }

    [HarmonyPatch(typeof(MapSelectionUi), "OnEnable")]
    internal static class MapSelectionShopSyncPatch
    {
        public static void Prefix()
        {
            ShopUnlocks.Sync();
        }
    }
}