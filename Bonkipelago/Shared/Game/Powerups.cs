#if MELONLOADER
using Il2Cpp;
using Il2CppAssets.Scripts.Inventory__Items__Pickups.Pickups;
#else
using Assets.Scripts.Inventory__Items__Pickups.Pickups;
#endif
using System;
using System.Collections.Generic;
using HarmonyLib;
using Newtonsoft.Json.Linq;

namespace Bonkipelago
{
    internal static class Powerups
    {
        static readonly Dictionary<EPickup, string[]> All = new();

        static Powerups()
        {
            foreach (var powerup in GameData.Powerups)
            {
                if (!Enum.TryParse(powerup.Pickup, out EPickup pickup))
                    throw new InvalidOperationException($"game_data.json powerup {powerup.Id} has unknown pickup {powerup.Pickup}");
                All[pickup] = new[] { powerup.Pickup, powerup.Name, powerup.Id };
            }
        }

        internal static readonly HashSet<EPickup> Randomized = new();
        internal static bool OrbDropped { get; set; }
        static EPickup DroppedOrb { get; set; }

        public static void Configure(object slotData)
        {
            JToken token = slotData as JToken;
            if (token == null && slotData != null)
                token = JToken.FromObject(slotData);
            if (token is not JObject slot || slot["powerups"] is not JObject powerups)
            {
                RandomizeAll();
                return;
            }

            Randomized.Clear();
            foreach (var pair in All)
            {
                if (powerups[pair.Value[2]] is JToken value && Utils.IsOn(value))
                    Randomized.Add(pair.Key);
            }
        }

        public static bool Unlock(string itemName)
        {
            foreach (var pair in All)
            {
                if (pair.Value[1] != itemName)
                    continue;
                return Save.UnlockPowerup(pair.Value[0]);
            }
            return false;
        }

        static void RandomizeAll()
        {
            Randomized.Clear();
            foreach (var pickup in All.Keys)
                Randomized.Add(pickup);
        }

        public static bool HasAllowed(bool requireBoost = false)
        {
            foreach (var pair in All)
            {
                if (requireBoost && pair.Key == EPickup.Magnet) continue;
                if (!Randomized.Contains(pair.Key) || Save.IsPowerupUnlocked(pair.Value[0]))
                    return true;
            }
            return false;
        }

        public static bool IsUnlocked(EPickup pickup)
        {
            if (!All.TryGetValue(pickup, out var powerup))
                return false;
            return Save.IsPowerupUnlocked(powerup[0]);
        }

        public static bool IsRandomized(EPickup pickup)
        {
            return Randomized.Contains(pickup);
        }

        public static bool TryPick(out EPickup pickup)
        {
            var allowed = new List<EPickup>();
            foreach (var pair in All)
            {
                if (!Randomized.Contains(pair.Key) || Save.IsPowerupUnlocked(pair.Value[0]))
                    allowed.Add(pair.Key);
            }
            if (allowed.Count == 0)
            {
                pickup = EPickup.Xp;
                return false;
            }

            pickup = allowed[UnityEngine.Random.Range(0, allowed.Count)];
            return true;
        }

        internal static bool IsTracked(EPickup pickup)
        {
            return All.ContainsKey(pickup);
        }

        internal static EPickup ShownType(EPickup ePickup)
        {
            if (Randomized.Count == 0)
                return ePickup;
            if (!IsRandomized(ePickup) || IsUnlocked(ePickup))
                return ePickup;
            if (TryPick(out var picked))
                return picked;
            return ePickup;
        }

        internal static void RecordDroppedOrb(EPickup ePickup)
        {
            if (!IsTracked(ePickup))
                return;
            DroppedOrb = ShownType(ePickup);
            OrbDropped = IsTracked(DroppedOrb);
        }

        internal static bool HasDroppedOrb(out EPickup pickup)
        {
            pickup = DroppedOrb;
            return OrbDropped;
        }

        internal static bool CanSpawnOrb(EPickup ePickup)
        {
            if (Randomized.Count == 0)
                return true;
            if (!IsRandomized(ePickup))
                return true;
            if (IsUnlocked(ePickup))
                return true;
            return HasAllowed();
        }
    }

    [HarmonyPatch(typeof(PickupManager), "CanSpawnPowerup")]
    internal static class PickupManagerCanSpawnPowerupPatch
    {
        public static void Postfix(ref bool __result)
        {
            if (Powerups.Randomized.Count == 0)
                return;
            if (!Powerups.HasAllowed())
                __result = false;
        }
    }

    [HarmonyPatch(typeof(PickupManager), "GetRandomPowerup")]
    internal static class PickupManagerGetRandomPowerupPatch
    {
        public static void Postfix(ref EPickup __result)
        {
            if (Powerups.HasDroppedOrb(out var dropped))
            {
                __result = dropped;
                return;
            }
            if (Powerups.Randomized.Count == 0)
                return;
            if (Powerups.TryPick(out var picked))
                __result = picked;
        }
    }

    [HarmonyPatch(typeof(PickupManager), "SpawnPickup")]
    internal static class PickupManagerSpawnPickupPatch
    {
        public static bool Prefix(ref EPickup ePickup, ref Pickup __result)
        {
            if (Powerups.HasDroppedOrb(out var dropped))
            {
                ePickup = dropped;
                Powerups.OrbDropped = false;
            }
            if (!Powerups.IsRandomized(ePickup))
                return true;
            if (Powerups.IsUnlocked(ePickup))
                return true;
            if (!Powerups.TryPick(out var picked))
            {
                __result = null;
                return false;
            }

            ePickup = picked;
            return true;
        }
    }

    [HarmonyPatch(typeof(EffectManager), "SpawnPickupOrb")]
    internal static class EffectManagerSpawnPickupOrbPatch
    {
        public static bool Prefix(ref EPickup ePickup)
        {
            ePickup = Powerups.ShownType(ePickup);
            return Powerups.CanSpawnOrb(ePickup);
        }
    }

    [HarmonyPatch(typeof(PickupOrb), "OnCollisionEnter")]
    internal static class PickupOrbLandingPatch
    {
        public static void Prefix(PickupOrb __instance)
        {
            Powerups.RecordDroppedOrb(__instance.ePickup);
        }

        public static void Postfix()
        {
            Powerups.OrbDropped = false;
        }
    }
}