#if MELONLOADER
using Il2Cpp;
using Il2CppAssets.Scripts.Inventory__Items__Pickups;
using Il2CppAssets.Scripts.Inventory__Items__Pickups.Items;
using Il2CppAssets.Scripts.Managers;
using Il2CppAssets.Scripts.UI.HUD;
#else
using Assets.Scripts.Inventory__Items__Pickups;
using Assets.Scripts.Inventory__Items__Pickups.Items;
using Assets.Scripts.Managers;
using Assets.Scripts.UI.HUD;
#endif
using System;
using System.Collections;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace Bonkipelago
{
    internal enum RunStartItemTiming
    {
        PerTier,
        OncePerRun,
    }

    internal static class RunStartItems
    {
        static readonly string[] Rarities = { "Common", "Rare", "Epic", "Legendary" };
        static Dictionary<string, int> _rolled;
        static bool _rolledThisRun;
        static RunStartItemTiming _timing;

        struct Granted
        {
            public string Rarity;
            public int Count;
            public bool Missing;
        }

        public static void Configure(RunStartItemTiming timing)
        {
            _timing = timing;
        }

        public static void Grant()
        {
            var firstStage = MapController.IsFirstStage();
            if (_timing == RunStartItemTiming.OncePerRun && !firstStage)
                return;

            var items = Inventory();
            if (items == null)
                return;

            var total = 0;
            foreach (var rarityName in Rarities)
                total += Save.StartingSlotCount(rarityName);
            var granted = new List<string>();
            var lines = new List<Granted>();
            var skipCapped = ItemCaps.Enabled && total == 1;
            foreach (var rarityName in Rarities)
            {
                var slots = Save.StartingSlotCount(rarityName);
                if (slots < 1)
                    continue;
                var given = TryGive(rarityName, slots, items, granted, skipCapped,
                    ignoreBanishes: firstStage);
                if (given > 0)
                    lines.Add(new Granted { Rarity = rarityName, Count = given });
                if (given < slots)
                    lines.Add(new Granted { Rarity = rarityName, Missing = true });
            }

            Remember();
            if (granted.Count > 0)
                Log.Msg("Run start items: " + string.Join(", ", granted));
            if (lines.Count > 0)
                Loader.StartCoroutine(ShowWhenReady(lines));
        }

        public static void Received(string rarityName)
        {
            if (_timing == RunStartItemTiming.OncePerRun || !_rolledThisRun || !IsInRun())
                return;
            var now = Save.StartingSlotCount(rarityName);
            _rolled.TryGetValue(rarityName, out var already);
            if (now <= already)
                return;

            var items = Inventory();
            var granted = new List<string>();
            var given = items == null ? 0 : TryGive(rarityName, 1, items, granted);
            if (given > 0)
            {
                Log.Msg("Run start items: " + string.Join(", ", granted));
                Announce(rarityName, given);
            }
            else if (items != null)
                AnnounceEmpty(rarityName);
            _rolled[rarityName] = now;
        }

        static IEnumerator ShowWhenReady(List<Granted> lines)
        {
            var waited = 0f;
            while (waited < 10f)
            {
                var ui = Cache.FindObject<ScoreUi>();
                if (ui != null && ui.gameObject.activeInHierarchy && IsInRun())
                {
                    yield return new WaitForSecondsRealtime(0.25f);
                    if (!IsInRun())
                        yield break;
                    foreach (var line in lines)
                    {
                        if (line.Missing)
                            AnnounceEmpty(line.Rarity);
                        else
                            Announce(line.Rarity, line.Count);
                    }
                    yield break;
                }
                waited += Time.unscaledDeltaTime;
                yield return null;
            }
        }

        static void Remember()
        {
            _rolled = new Dictionary<string, int>();
            foreach (var rarityName in Rarities)
                _rolled[rarityName] = Save.StartingSlotCount(rarityName);
            _rolledThisRun = true;
        }

        static int TryGive(string rarityName, int slots, ItemInventory items, List<string> granted, bool skipCapped = false, bool ignoreBanishes = false)
        {
            if (!Enum.TryParse(rarityName, out EItemRarity rarity))
                return 0;
            var pool = Unlocked(rarity, ignoreBanishes);
            if (pool.Count == 0)
                return 0;
            var given = 0;
            for (var i = 0; i < slots; i++)
            {
                var pick = Pick(pool, items, skipCapped);
                if (pick == null)
                    break;
                items.AddItem(pick.eItem, 1);
                granted.Add(pick.eItem.ToString());
                given++;
            }
            return given;
        }

        static List<ItemData> Unlocked(EItemRarity rarity, bool ignoreBanishes)
        {
            var pool = new List<ItemData>();
            var manager = DataManager.Instance;
            if (manager == null)
                return pool;
            var banished = RunUnlockables.banishedItems;
            foreach (var id in Save.Data.unlockedPassives)
            {
                if (!Enum.TryParse(id, out EItem eItem) || Items.CustomItems.ContainsKey(eItem))
                    continue;
                var data = manager.GetItem(eItem);
                if (data == null || data.rarity != rarity || !Items.IsTurnedOn(data)
                    || (!ignoreBanishes && banished != null && banished.Contains(data)))
                    continue;
                pool.Add(data);
            }
            return pool;
        }

        static ItemData Pick(List<ItemData> pool, ItemInventory items, bool skipCapped)
        {
            if (skipCapped)
            {
                var uncapped = new List<ItemData>();
                foreach (var data in pool)
                {
                    if (data.maxAmount > 0 || data.maxAmountPerRun > 0)
                        continue;
                    if (HasRoom(items, data))
                        uncapped.Add(data);
                }
                if (uncapped.Count == 0)
                    return null;
                return uncapped[UnityEngine.Random.Range(0, uncapped.Count)];
            }

            var pick = pool[UnityEngine.Random.Range(0, pool.Count)];
            if (HasRoom(items, pick))
                return pick;

            var open = new List<ItemData>();
            foreach (var data in pool)
            {
                if (HasRoom(items, data))
                    open.Add(data);
            }
            if (open.Count == 0)
                return null;
            return open[UnityEngine.Random.Range(0, open.Count)];
        }

        static bool HasRoom(ItemInventory items, ItemData data)
        {
            if (data.maxAmount <= 0 && data.maxAmountPerRun <= 0)
                return true;
            var amount = items.GetAmount(data.eItem);
            if (data.maxAmount > 0 && amount >= data.maxAmount)
                return false;
            if (data.maxAmountPerRun > 0 && amount >= data.maxAmountPerRun)
                return false;
            return true;
        }

        static bool IsInRun()
        {
            var game = GameManager.Instance;
            return game != null && game.IsPlaying() && !game.isGameOver;
        }

        static ItemInventory Inventory()
        {
            var inventory = GameManager.Instance != null ? GameManager.Instance.GetPlayerInventory() : null;
            return inventory != null ? inventory.itemInventory : null;
        }

        static void Announce(string rarityName, int count)
        {
            var label = count == 1 ? "Item" : "Items";
            Utils.ShowScore("<color=" + RarityColor(rarityName) + ">+" + count + "</color>", "<color=" + RarityColor(rarityName) + ">" + rarityName + "</color> " + label, numberFirst: false);
        }

        static void AnnounceEmpty(string rarityName)
        {
            Utils.ShowScore("", "No <color=" + RarityColor(rarityName) + ">" + rarityName
                + "</color> to roll from", numberFirst: false);
        }

        static string RarityColor(string rarityName)
        {
            if (rarityName == "Rare")
                return "#4A90E0";
            if (rarityName == "Epic")
                return "#E15EC8";
            if (rarityName == "Legendary")
                return "#E6C14A";
            return "#5DCE6A";
        }
    }

    [HarmonyPatch(typeof(GameManager), "StartPlaying")]
    internal static class RunStartItemsPatch
    {
        public static void Postfix()
        {
            RunStartItems.Grant();
        }
    }
}