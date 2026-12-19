#if MELONLOADER
using Il2Cpp;
using Il2CppAssets.Scripts.Inventory__Items__Pickups.Upgrades;
using Il2CppAssets.Scripts.Menu.Shop;
using Il2CppAssets.Scripts.UI.InGame.Rewards;
#else
using Assets.Scripts.Inventory__Items__Pickups.Upgrades;
using Assets.Scripts.Menu.Shop;
using Assets.Scripts.UI.InGame.Rewards;
#endif
using System.Collections.Generic;
using HarmonyLib;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace Bonkipelago
{
    internal enum ShrineMode
    {
        Off,
        Charge,
        Stats,
    }

    internal static class Shrines
    {
        public static ShrineMode Mode { get; private set; }
        internal static IEnumerable<string> StatNames => Stats.Keys;

        static readonly Dictionary<string, EStat> Stats = new()
        {
            ["Max HP"] = EStat.MaxHealth,
            ["HP Regen"] = EStat.HealthRegen,
            ["Shield"] = EStat.Shield,
            ["Thorns"] = EStat.Thorns,
            ["Armor"] = EStat.Armor,
            ["Evasion"] = EStat.Evasion,
            ["Size"] = EStat.SizeMultiplier,
            ["Duration"] = EStat.DurationMultiplier,
            ["Projectile Speed"] = EStat.ProjectileSpeedMultiplier,
            ["Damage"] = EStat.DamageMultiplier,
            ["Attack Speed"] = EStat.AttackSpeed,
            ["Projectile Count"] = EStat.Projectiles,
            ["Lifesteal"] = EStat.Lifesteal,
            ["Crit Chance"] = EStat.CritChance,
            ["Crit Damage"] = EStat.CritDamage,
            ["Elite Damage"] = EStat.EliteDamageMultiplier,
            ["Knockback"] = EStat.KnockbackMultiplier,
            ["Move Speed"] = EStat.MoveSpeedMultiplier,
            ["Jump Height"] = EStat.JumpHeight,
            ["Extra Jumps"] = EStat.ExtraJumps,
            ["Pickup Range"] = EStat.PickupRange,
            ["Luck"] = EStat.Luck,
            ["Gold Gain"] = EStat.GoldIncreaseMultiplier,
            ["XP Gain"] = EStat.XpIncreaseMultiplier,
            ["Elite Spawn"] = EStat.EliteSpawnIncrease,
            ["Powerup Multiplier"] = EStat.PowerupBoostMultiplier,
            ["Powerup Chance"] = EStat.PowerupChance,
            ["Difficulty"] = EStat.Difficulty,
        };

        public static void Configure(object slotData)
        {
            Mode = ShrineMode.Off;
            JToken token = slotData as JToken;
            if (token == null && slotData != null)
                token = JToken.FromObject(slotData);
            if (token is not JObject slot)
                return;
            Mode = ReadMode(slot["shrine_randomization"]);
        }

        public static bool UnlockCharge()
        {
            var added = Save.UnlockShrineCharge();
            if (added)
                LockedTint.Refresh();
            return added;
        }

        public static bool Unlock(string gameId)
        {
            if (!Stats.TryGetValue(gameId, out var stat))
                return false;
            return Save.UnlockShrineStat(stat.ToString());
        }

        public static Il2CppSystem.Collections.Generic.List<EStat> AllowedStats()
        {
            var allowed = new Il2CppSystem.Collections.Generic.List<EStat>();
            foreach (var stat in Stats.Values)
            {
                if (Save.IsShrineStatUnlocked(stat.ToString()))
                    allowed.Add(stat);
            }
            return allowed;
        }

        static ShrineMode ReadMode(JToken value)
        {
            if (value == null || value.Type == JTokenType.Null)
                return ShrineMode.Off;
            if (value.Type == JTokenType.Integer)
            {
                var mode = (ShrineMode)(int)value.Value<long>();
                if (mode == ShrineMode.Charge || mode == ShrineMode.Stats)
                    return mode;
                return ShrineMode.Off;
            }
            var text = value.ToString().Trim().ToLowerInvariant();
            if (text == "charge" || text == "1")
                return ShrineMode.Charge;
            if (text == "charge_and_stats" || text == "stats" || text == "2")
                return ShrineMode.Stats;
            return ShrineMode.Off;
        }

        public static bool HasStat()
        {
            foreach (var stat in Stats.Values)
            {
                if (Save.IsShrineStatUnlocked(stat.ToString()))
                    return true;
            }
            return false;
        }

        public static bool CanCharge()
        {
            if (!IsChargeLocked())
                return true;
            if (!Save.HasShrineCharge())
                return false;
            return !IsFilteringOffers() || HasStat();
        }

        public static bool CanBoost(EStat stat)
        {
            return CanCharge() && (!IsFilteringOffers() || !Stats.ContainsValue(stat) || Save.IsShrineStatUnlocked(stat.ToString()));
        }

        public static bool IsChargeLocked()
        {
            return Mode == ShrineMode.Charge || Mode == ShrineMode.Stats;
        }

        public static bool IsFilteringOffers()
        {
            return Mode == ShrineMode.Stats;
        }
    }

    [HarmonyPatch(typeof(ChargeShrine), "Update")]
    internal static class ChargeShrineUpdatePatch
    {
        public static bool Prefix(ChargeShrine __instance)
        {
            if (__instance == null)
                return false;
            if (Shrines.CanCharge() || __instance.completed)
                return true;
            __instance.charging = false;
            __instance.chargeProgress = 0f;
            __instance.currentChargeTime = 0f;
            EmptyShrineNotice.Tick(__instance);
            return false;
        }
    }

    [HarmonyPatch(typeof(ChargeShrine), "OnTriggerEnter")]
    internal static class ChargeShrineEnterPatch
    {
        public static bool Prefix(ChargeShrine __instance)
        {
            if (__instance == null)
                return false;
            if (Shrines.CanCharge())
                return true;
            EmptyShrineNotice.Enter(__instance);
            return false;
        }
    }

    [HarmonyPatch(typeof(ChargeShrine), "OnTriggerExit")]
    internal static class ChargeShrineExitPatch
    {
        public static bool Prefix(ChargeShrine __instance)
        {
            if (__instance == null)
                return false;
            if (Shrines.CanCharge())
                return true;
            EmptyShrineNotice.Exit(__instance);
            return false;
        }
    }

    internal static class EmptyShrineNotice
    {
        static int _insideId;
        static float _enteredAt;
        static bool _shown;

        public static void Enter(ChargeShrine shrine)
        {
            if (!IsWaiting())
                return;
            _insideId = shrine.GetInstanceID();
            _enteredAt = Time.time;
            _shown = false;
        }

        public static void Exit(ChargeShrine shrine)
        {
            if (shrine.GetInstanceID() == _insideId)
                _insideId = 0;
        }

        public static void Tick(ChargeShrine shrine)
        {
            if (_insideId != shrine.GetInstanceID() || _shown || !IsWaiting())
                return;
            if (Time.time - _enteredAt < 1f)
                return;
            _shown = true;
            Utils.ShowPopup("No upgrades unlocked");
        }

        static bool IsWaiting()
        {
            return Shrines.IsFilteringOffers() && Save.HasShrineCharge() && !Shrines.HasStat();
        }
    }

    [HarmonyPatch(typeof(ChargeShrine), "Reward")]
    internal static class ChargeShrineRewardPatch
    {
        public static bool Prefix(ChargeShrine __instance)
        {
            if (__instance == null)
                return false;
            if (!Shrines.IsFilteringOffers() || Shrines.HasStat())
                return true;
            __instance.rewardGiven = true;
            return false;
        }
    }

    [HarmonyPatch(typeof(EncounterUtility), nameof(EncounterUtility.GetRandomStatOffers))]
    internal static class ShrineOfferPatch
    {
        static Il2CppSystem.Collections.Generic.List<EStat> _saved;

        public static bool Prefix(
            ref int amount,
            bool useShrineStats,
            ref Il2CppSystem.Collections.Generic.List<EncounterOffer> __result,
            out bool __state)
        {
            __state = false;
            if (!useShrineStats || !Shrines.IsFilteringOffers())
                return true;

            var allowed = Shrines.AllowedStats();
            if (allowed.Count == 0)
            {
                __result = new Il2CppSystem.Collections.Generic.List<EncounterOffer>();
                return false;
            }

            var current = EncounterUtility.upgradableStatsShrines;
            _saved = new Il2CppSystem.Collections.Generic.List<EStat>();
            for (var i = 0; i < current.Count; i++)
                _saved.Add(current[i]);
            current.Clear();
            for (var i = 0; i < allowed.Count; i++)
                current.Add(allowed[i]);
            if (amount > allowed.Count)
                amount = allowed.Count;
            __state = true;
            return true;
        }

        public static Exception Finalizer(bool __state, Exception __exception)
        {
            if (!__state || _saved == null)
                return __exception;
            var current = EncounterUtility.upgradableStatsShrines;
            current.Clear();
            for (var i = 0; i < _saved.Count; i++)
                current.Add(_saved[i]);
            _saved = null;
            return __exception;
        }
    }
}