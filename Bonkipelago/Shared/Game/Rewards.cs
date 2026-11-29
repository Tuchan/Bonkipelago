#if MELONLOADER
using Il2Cpp;
using Il2CppAssets.Scripts.Actors.Player;
using Il2CppAssets.Scripts.Inventory__Items__Pickups;
using Il2CppAssets.Scripts.Inventory__Items__Pickups.Interactables;
using Il2CppAssets.Scripts.Inventory__Items__Pickups.Items;
using Il2CppAssets.Scripts.UI.InGame.Levelup;
using Il2CppAssets.Scripts.UI.InGame.Rewards;
using Il2CppAssets.Scripts.Utility;
#else
using Assets.Scripts.Actors.Player;
using Assets.Scripts.Inventory__Items__Pickups;
using Assets.Scripts.Inventory__Items__Pickups.Interactables;
using Assets.Scripts.Inventory__Items__Pickups.Items;
using Assets.Scripts.UI.InGame.Levelup;
using Assets.Scripts.UI.InGame.Rewards;
using Assets.Scripts.Utility;
#endif
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace Bonkipelago
{
    internal static class Rewards
    {
        static readonly List<string> Waiting = new();
        static readonly List<EEncounter> Deferred = new();
        static bool _laterNoticeShown;
        static bool _openingFillerChest;
        static bool _activeFillerChest;
        static string _activeFiller;

        static ChargeShrine _rewardShrine;
        static PauseUi _pause;
        internal static bool MapReady { get; set; }

        internal static void SuspendDelivery()
        {
            MapReady = false;
            Deferred.Clear();
            _activeFillerChest = false;
            _activeFiller = null;
        }

        public static void Reset()
        {
            Waiting.Clear();
            Deferred.Clear();
            _laterNoticeShown = false;
            _openingFillerChest = false;
            _activeFillerChest = false;
            _activeFiller = null;
        }

        public static void Queue(string kind)
        {
            if (!Known(kind))
            {
                Log.Warning("Unknown reward: " + kind);
                return;
            }
            Waiting.Add(kind);
        }

        public static void Tick()
        {
            if (Waiting.Count == 0 && Deferred.Count == 0)
            {
                _laterNoticeShown = false;
                return;
            }
            if (!InRun() || Paused() || AlreadyShowing() || _activeFiller != null)
                return;

            var hasItems = ArchipelagoChests.HasRollableItem();
            if (hasItems)
                _laterNoticeShown = false;
            else if (Deferred.Count > 0 || Waiting.Exists(NeedsItems))
                ShowLaterNotice();

            if (hasItems && Deferred.Count > 0)
            {
                var windows = Encounters();
                if (windows == null)
                    return;
                windows.AddEncounter(Deferred[0]);
                Deferred.RemoveAt(0);
                return;
            }

            var kind = Waiting.Find(entry => CanOpen(entry, hasItems));
            if (kind != null)
                Open(kind);
        }

        static bool Known(string kind)
        {
            return NeedsItems(kind) || kind == "Shrine";
        }

        static bool NeedsItems(string kind)
        {
            return kind == "Chest" || kind == "Moai";
        }

        static bool CanOpen(string kind, bool hasItems)
        {
            if (NeedsItems(kind))
                return hasItems;
            return !Shrines.IsFilteringOffers() || Shrines.HasStat();
        }

        static void Open(string kind)
        {
            var windows = Encounters();
            if (windows == null)
                return;

            _activeFiller = kind;
            if (kind == "Chest")
            {
                _openingFillerChest = true;
                try { windows.AddEncounter(ChestUtility.ChestTypeToEncounter(EChest.Free)); }
                finally { _openingFillerChest = false; }
            }
            else if (kind == "Moai")
                windows.AddEncounter(EEncounter.Moai);
            else if (kind == "Shrine")
            {
                ChargeShrine.lastRewardShrine = RewardShrine();
                windows.AddEncounter(EEncounter.RandomStats);
            }
        }

        static EncounterWindows Encounters()
        {
            var ui = UiManager.Instance;
            if (ui == null)
                return null;
            return ui.encounterWindows;
        }

        static bool Paused()
        {
            if (_pause == null)
            {
                var found = Cache.FindObjects<PauseUi>(true);
                if (found.Length == 0)
                    return false;
                _pause = found[0];
            }
            return _pause.IsPaused();
        }

        static bool AlreadyShowing()
        {
            if (ArchipelagoChests.IsShowing())
                return true;
            var windows = Encounters();
            return windows != null && windows.HasEncounter();
        }

        static bool InRun()
        {
            var game = GameManager.Instance;
            var player = MyPlayer.Instance;
            return MapReady && game != null && game.IsPlaying() && !game.isGameOver
                && !game.cutscene && player != null && !player.IsDead()
                && player.inventory != null;
        }

        internal static void Defer(EEncounter encounter)
        {
            Deferred.Add(encounter);
            Utils.ShowPopup("No items to roll from");
        }

        internal static void ChestOpened()
        {
            _activeFillerChest = _openingFillerChest;
        }

        internal static void ChestClosed()
        {
            _activeFillerChest = false;
        }

        internal static void EmptyChest(EEncounter encounter)
        {
            if (!_activeFillerChest)
            {
                Defer(encounter);
                return;
            }
            _activeFillerChest = false;
            _activeFiller = null;
            ShowLaterNotice();
        }

        internal static void Delivered()
        {
            if (_activeFiller == null)
                return;
            Waiting.Remove(_activeFiller);
            _activeFiller = null;
            Traps.StoreIndex();
        }

        internal static JArray Pending()
        {
            return new JArray(Waiting);
        }

        internal static void Restore(JToken pending)
        {
            Waiting.Clear();
            if (pending is not JArray entries)
                return;
            foreach (var entry in entries)
            {
                var kind = entry.Type == JTokenType.String ? entry.Value<string>() : null;
                if (Known(kind))
                    Waiting.Add(kind);
            }
        }

        static void ShowLaterNotice()
        {
            if (_laterNoticeShown)
                return;
            _laterNoticeShown = true;
            Utils.ShowPopup("No items to roll from. Reward will return later.");
        }

        static ChargeShrine RewardShrine()
        {
            if (_rewardShrine != null)
                return _rewardShrine;
            var shrine = new GameObject("Bonkipelago Shrine Reward");
            shrine.SetActive(false);
            _rewardShrine = shrine.AddComponent<ChargeShrine>();
            UnityEngine.Object.DontDestroyOnLoad(shrine);
            return _rewardShrine;
        }
    }

    [HarmonyPatch(typeof(OpenChest), "OnTriggerStay")]
    internal static class EmptyDroppedChestPickupPatch
    {
        static float _nextNotice;

        static bool Prefix(OpenChest __instance, Collider other)
        {
            if (__instance == null || other == null || other.gameObject.layer != LayerMask.NameToLayer("Player")
                || ArchipelagoChests.HasRollableItem())
                return true;
            if (Time.unscaledTime >= _nextNotice)
            {
                _nextNotice = Time.unscaledTime + 2f;
                Utils.ShowPopup("No items to roll from");
            }
            return false;
        }
    }

    [HarmonyPatch]
    internal static class SuspendRewardsPatch
    {
        static IEnumerable<MethodBase> TargetMethods()
        {
            yield return AccessTools.Method(typeof(GameManager), "OnDied");
            yield return AccessTools.Method(typeof(InteractablesStatus), "PreMapGeneration");
        }

        public static void Prefix()
        {
            Rewards.SuspendDelivery();
        }
    }

    [HarmonyPatch(typeof(EffectManager), "OnMapGenerationComplete")]
    internal static class ResumeRewardsAfterGenerationPatch
    {
        public static void Postfix()
        {
            Rewards.MapReady = true;
        }
    }

    [HarmonyPatch(typeof(EncounterWindows), "PopReward")]
    internal static class EmptyItemEncounterPatch
    {
        static bool Prefix(EncounterWindows __instance)
        {
            var queue = __instance.rewardQueue;
            if (ArchipelagoChests.IsShowing() || queue == null || queue.Count == 0 || !IsItemEncounter(queue.Peek())
                || ArchipelagoChests.HasRollableItem())
                return true;

            do
            {
                Rewards.Defer(queue.Dequeue());
            } while (queue.Count > 0 && IsItemEncounter(queue.Peek()));

            if (queue.Count > 0)
                return true;

            if (__instance.closedEncounterThisFrame && MyTime.paused)
                MyTime.Unpause();
            return false;
        }

        static bool IsItemEncounter(EEncounter encounter)
        {
            return encounter == EEncounter.Moai || encounter == EEncounter.ChestNormal || encounter == EEncounter.ChestFree
                || encounter == EEncounter.ChestEvil || encounter == EEncounter.ChestFreeCrypt
                || encounter == EEncounter.ChestGhost;
        }
    }

    [HarmonyPatch(typeof(InteractableShrineMoai), "Interact")]
    internal static class EmptyMoaiInteractPatch
    {
        static bool Prefix(InteractableShrineMoai __instance, ref bool __result)
        {
            if (__instance == null || !RunInteractables.AllowsMoai() || ArchipelagoChests.HasRollableItem())
                return true;
            __result = false;
            Utils.ShowPopup("No items to roll from");
            return false;
        }
    }

    [HarmonyPatch(typeof(EncounterWindows), "RewardFinished")]
    internal static class FillerFinishedPatch
    {
        internal static bool Prefix(EncounterWindows __instance, out bool __state)
        {
            __state = __instance != null && __instance.activeEncounterWindow != null;
            var taking = ArchipelagoChestTakePatch.TakingWindow;
            if (__state || taking == null)
                return true;
            ArchipelagoChestTakePatch.TakenWithoutEncounter = true;
            ArchipelagoChests.CloseTakenChestWithoutEncounter(taking);
            return false;
        }

        internal static void Postfix(bool __state)
        {
            if (__state)
                Rewards.Delivered();
        }
    }
}