#if MELONLOADER
using Il2Cpp;
using Il2CppAssets.Scripts.Inventory__Items__Pickups;
using Il2CppAssets.Scripts.Inventory__Items__Pickups.Items;
using Il2CppAssets.Scripts.Inventory__Items__Pickups.Interactables;
#else
using Assets.Scripts.Inventory__Items__Pickups;
using Assets.Scripts.Inventory__Items__Pickups.Items;
using Assets.Scripts.Inventory__Items__Pickups.Interactables;
#endif
using HarmonyLib;
using UnityEngine;

namespace Bonkipelago
{
    [HarmonyPatch(typeof(DataManager), "GetItem")]
    public static class DataManagerGetItemPatch
    {
        public static bool Prefix(EItem item, ref ItemData __result)
        {
            if (Items.TryGetCustomItem(item, out var custom))
            {
                __result = custom;
                return false;
            }
            return true;
        }
    }

    [HarmonyPatch(typeof(ItemData), "GetName")]
    public static class ItemDataGetNamePatch
    {
        public static bool Prefix(ItemData __instance, ref string __result)
        {
            if (__instance == null)
            {
                __result = "";
                return false;
            }
            if (Items.TryGetCustomItem(__instance.eItem, out var custom))
            {
                __result = Items.RewardLabeled && __instance.eItem == Items.RewardCard
                    ? Items.RewardTitle
                    : custom.name;
                return false;
            }
            PlayDump.NoteItem("GetName", __instance);
            return true;
        }

        public static Exception Finalizer(Exception __exception, ref string __result)
        {
            PlayDump.NoteFinished(__exception, __result);
            return __exception;
        }
    }

    [HarmonyPatch(typeof(ItemData), "GetIcon")]
    public static class ItemDataGetIconPatch
    {
        public static bool Prefix(ItemData __instance, ref Texture __result)
        {
            if (__instance == null)
            {
                __result = null;
                return false;
            }
            if (!Items.TryGetCustomItem(__instance.eItem, out var custom))
                return true;
            __result = custom.icon != null ? custom.icon : Items.LogoSmallOutlineColorTexture;
            return false;
        }
    }

    [HarmonyPatch(typeof(ItemData), "GetShortDescription")]
    public static class ItemDataGetShortDescriptionPatch
    {
        public static bool Prefix(ItemData __instance, ref string __result)
        {
            if (__instance == null)
            {
                __result = "";
                return false;
            }
            if (!Items.TryGetCustomItem(__instance.eItem, out _))
            {
                PlayDump.NoteItem("GetShortDescription", __instance);
                return true;
            }
            __result = Items.RewardLabeled && __instance.eItem == Items.RewardCard
                ? Items.RewardDescription
                : "Take this item to send a Archipelago item!";
            return false;
        }

        public static Exception Finalizer(Exception __exception, ref string __result)
        {
            PlayDump.NoteFinished(__exception, __result);
            if (__exception == null)
                return null;
            __result = "";
            return null;
        }
    }

    [HarmonyPatch(typeof(ItemData), "GetDescription")]
    public static class ItemDataGetDescriptionPatch
    {
        public static bool Prefix(ItemData __instance, ref string __result)
        {
            if (__instance == null)
            {
                __result = "";
                return false;
            }
            if (Items.TryGetCustomItem(__instance.eItem, out var custom))
            {
                __result = Items.RewardLabeled && __instance.eItem == Items.RewardCard
                    ? Items.RewardDescription
                    : "Take this item to send a Archipelago item!";
                return false;
            }
            PlayDump.NoteItem("GetDescription", __instance);
            return true;
        }

        public static Exception Finalizer(Exception __exception, ref string __result)
        {
            PlayDump.NoteFinished(__exception, __result);
            return __exception;
        }
    }

    [HarmonyPatch(typeof(ChestWindowUi), "TakeButton")]
    public static class ChestWindowUiTakeButtonPatch
    {
        public static void Postfix(ChestWindowUi __instance)
        {
            var itemData = __instance?.itemData;
            if (itemData == null || !Items.CustomItems.ContainsKey(itemData.eItem))
                return;

            var effectManager = Cache.GetComponent<EffectManager>("Managers");
            if (effectManager != null)
                effectManager.OnItemAdded(Items.ArchipelagoMainItem);
        }
    }
}