#if MELONLOADER
using Il2Cpp;
using Il2CppAssets.Scripts.Inventory__Items__Pickups;
#else
using Assets.Scripts.Inventory__Items__Pickups;
#endif
using HarmonyLib;

namespace Bonkipelago
{
    internal static class SlotUnlocks
    {
        public static int WeaponStart { get; set; } = 2;
        public static int WeaponMax { get; set; } = 4;
        public static int TomeStart { get; set; } = 2;
        public static int TomeMax { get; set; } = 4;

        public static void Reset()
        {
            WeaponStart = 2;
            WeaponMax = 4;
            TomeStart = 2;
            TomeMax = 4;
        }

        public static void Configure(int weaponStart, int weaponMax, int tomeStart, int tomeMax)
        {
            WeaponStart = ClampStart(weaponStart);
            WeaponMax = ClampMax(weaponMax, WeaponStart);
            TomeStart = ClampStart(tomeStart);
            TomeMax = ClampMax(tomeMax, TomeStart);
        }

        public static void RefreshHud()
        {
            if (GameManager.Instance == null || GameManager.Instance.GetPlayerInventory() == null)
                return;

            var huds = Cache.FindObjects<InventoryHud>();
            for (var i = 0; i < huds.Length; i++)
                huds[i].Refresh();
        }

        static int ClampStart(int value)
        {
            if (value < 1)
                return 1;
            if (value > 7)
                return 7;
            return value;
        }

        static int ClampMax(int value, int start)
        {
            if (value < start)
                return start;
            if (value > 7)
                return 7;
            return value;
        }

        static int Available(int start, int received, int max)
        {
            var count = start + received;
            if (count > max)
                count = max;
            if (count < 1)
                count = 1;
            return count;
        }

        [HarmonyPatch(typeof(InventoryUtility), "GetNumAvailableWeaponSlots")]
        internal static class WeaponSlotPatch
        {
            public static bool Prefix(ref int __result)
            {
                __result = Available(WeaponStart, Save.WeaponSlotCount(), WeaponMax);
                return false;
            }
        }

        [HarmonyPatch(typeof(InventoryUtility), "GetNumAvailableTomeSlots")]
        internal static class TomeSlotPatch
        {
            public static bool Prefix(ref int __result)
            {
                __result = Available(TomeStart, Save.TomeSlotCount(), TomeMax);
                return false;
            }
        }

        [HarmonyPatch(typeof(InventoryUtility), "GetNumMaxWeaponSlots")]
        internal static class WeaponMaxPatch
        {
            public static bool Prefix(ref int __result)
            {
                __result = WeaponMax;
                return false;
            }
        }

        [HarmonyPatch(typeof(InventoryUtility), "GetNumMaxTomeSlots")]
        internal static class TomeMaxPatch
        {
            public static bool Prefix(ref int __result)
            {
                __result = TomeMax;
                return false;
            }
        }
    }
}