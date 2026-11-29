#if MELONLOADER
using Il2Cpp;
using Il2CppAssets.Scripts.Inventory__Items__Pickups.Items;
using Il2CppAssets.Scripts.Inventory__Items__Pickups;
#else
using Assets.Scripts.Inventory__Items__Pickups.Items;
using Assets.Scripts.Inventory__Items__Pickups;
#endif
using System.Collections.Generic;
using HarmonyLib;
using System.Reflection;

namespace Bonkipelago
{
    internal static class ItemCaps
    {
        internal static bool Enabled { get; private set; } = true;
        static readonly Dictionary<EItem, int> _maxAmount = new();
        static readonly Dictionary<EItem, int> _maxPerRun = new();
        static bool _waiting;

        internal static void SetCaps(bool enabled)
        {
            Enabled = enabled;
            Log.Msg("Item stack caps: " + (Enabled ? "on" : "off"));
            if (Items.IsRegistered)
            {
                Write();
                return;
            }
            if (_waiting)
                return;
            _waiting = true;
            Items.WhenRegistered(Write);
        }

        static void Write()
        {
            _waiting = false;
            ArchipelagoChests.InvalidateRollableItems();
            var manager = DataManager.Instance;
            if (manager == null)
                return;
            if (manager.unsortedItems != null)
            {
                var items = manager.unsortedItems;
                for (var i = 0; i < items.Count; i++)
                    SetCap(items[i]);
            }
            if (manager.itemData != null)
            {
                foreach (var pair in manager.itemData)
                    SetCap(pair.Value);
            }
        }

        static void SetCap(ItemData item)
        {
            if (item == null)
                return;
            if (!_maxAmount.ContainsKey(item.eItem))
            {
                _maxAmount[item.eItem] = item.maxAmount;
                _maxPerRun[item.eItem] = item.maxAmountPerRun;
            }
            if (Enabled)
            {
                item.maxAmount = _maxAmount[item.eItem];
                item.maxAmountPerRun = _maxPerRun[item.eItem];
            }
            else
            {
                item.maxAmount = 0;
                item.maxAmountPerRun = 0;
            }
        }
    }

    [HarmonyPatch]
    internal static class ItemRollPoolChangedPatch
    {
        static IEnumerable<MethodBase> TargetMethods()
        {
            yield return AccessTools.Method(typeof(RunUnlockables), "Init");
            yield return AccessTools.Method(typeof(RunUnlockables), "Cleanup");
            yield return AccessTools.Method(typeof(RunUnlockables), "OnNewRunStarted");
            yield return AccessTools.Method(typeof(RunUnlockables), "AddItemToPool");
            yield return AccessTools.Method(typeof(RunUnlockables), "BanishItem");
        }

        static void Prefix()
        {
            ArchipelagoChests.InvalidateRollableItems();
        }
    }
}