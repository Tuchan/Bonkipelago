#if MELONLOADER
using Il2Cpp;
using Il2CppAssets.Scripts.Actors.Player;
using Il2CppAssets.Scripts.Inventory__Items__Pickups;
using Il2CppAssets.Scripts.Inventory__Items__Pickups.GoldAndMoney;
using Il2CppAssets.Scripts.Inventory__Items__Pickups.Interactables;
using Il2CppAssets.Scripts.Inventory__Items__Pickups.Items;
using Il2CppAssets.Scripts.UI.InGame.Levelup;
using Il2CppAssets.Scripts.UI.InGame.Rewards;
using Il2CppAssets.Scripts.Utility;
#else
using Assets.Scripts.Actors.Player;
using Assets.Scripts.Inventory__Items__Pickups;
using Assets.Scripts.Inventory__Items__Pickups.GoldAndMoney;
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
        static int _goldAmount = 200;
        static int _goldVariance;
        static int _silverAmount = 20;
        static int _silverVariance;
        static int _goldMode;
        static int _goldPercent = 100;
        static int _silverMode;
        static int _silverPercent = 100;
        static bool _crowdFiller;

        static ChargeShrine _rewardShrine;
        static PauseUi _pause;
        internal static bool MapReady { get; set; }

        internal static void Configure(JToken slot)
        {
            _goldAmount = Number(slot, "reward_gold_amount", 200);
            _goldVariance = Number(slot, "reward_gold_variance", 0);
            _silverAmount = Number(slot, "reward_silver_amount", 20);
            _silverVariance = Number(slot, "reward_silver_variance", 0);
            _goldMode = Number(slot, "reward_gold_mode", 0);
            _goldPercent = Number(slot, "reward_gold_percent", 100);
            _silverMode = Number(slot, "reward_silver_mode", 0);
            _silverPercent = Number(slot, "reward_silver_percent", 100);
        }

        static int Number(JToken slot, string key, int fallback)
        {
            return int.TryParse(slot?[key]?.ToString(), out var value)
                ? Mathf.Clamp(value, 0, 99999) : fallback;
        }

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
            if (Waiting.Contains("Silver") && (_silverMode == 0 || IsInRun())
                && SaveManager.Instance != null && SaveManager.Instance.progression != null)
            {
                var amount = _silverMode == 0 ? Roll(_silverAmount, _silverVariance)
                    : PercentOf(ArchipelagoChests.NextPrice(), _silverPercent);
                SaveManager.Instance.progression.AddSilver(amount);
                SaveManager.Instance.SaveProgression();
                Utils.ShowScore("<b><color=#c0c9d2>+" + amount + "</color></b>", "Silver");
                Waiting.Remove("Silver");
                Traps.StoreIndex();
                return;
            }
            if (!IsInRun() || IsBlockingUiOpen() || _activeFiller != null)
                return;

            if (Waiting.Contains("Gold"))
            {
                var amount = _goldMode == 0 ? Roll(_goldAmount, _goldVariance)
                    : PercentOf(MoneyUtility.GetChestPrice(), _goldPercent);
                MyPlayer.Instance.inventory.ChangeGold(amount);
                Utils.ShowScore("<b><color=#e6c14a>+" + amount + "</color></b>", "Gold");
                Waiting.Remove("Gold");
                Traps.StoreIndex();
                return;
            }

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
            return NeedsItems(kind) || kind == "Shrine" || kind == "Gold" || kind == "Silver";
        }

        static int Roll(int amount, int variance)
        {
            return Mathf.Max(0, amount + UnityEngine.Random.Range(-variance, variance + 1));
        }

        static int PercentOf(int price, int percent)
        {
            return (int)System.Math.Min(int.MaxValue, System.Math.Floor((double)price * percent / 100 + 0.5));
        }

        static bool NeedsItems(string kind)
        {
            return kind == "Chest" || kind == "Moai";
        }

        static bool CanOpen(string kind, bool hasItems)
        {
            if (NeedsItems(kind))
                return hasItems;
            return kind == "Shrine" && (!Shrines.IsFilteringOffers() || Shrines.HasStat());
        }

        internal static bool CanDeliverVote()
        {
            return IsInRun() && !MyTime.paused && Time.timeScale > 0f && !IsBlockingUiOpen() && _activeFiller == null;
        }

        internal static bool OpenCrowdReward(string kind)
        {
            return NeedsItems(kind) && CanDeliverVote() && ArchipelagoChests.HasRollableItem() && Open(kind, true);
        }

        static bool Open(string kind, bool crowd = false)
        {
            var windows = Encounters();
            if (windows == null)
                return false;

            _activeFiller = kind;
            _crowdFiller = crowd;
            _openingFillerChest = kind == "Chest";
            try
            {
                if (_openingFillerChest)
                    windows.AddEncounter(ChestUtility.ChestTypeToEncounter(EChest.Free));
                else if (kind == "Moai")
                    windows.AddEncounter(EEncounter.Moai);
                else if (kind == "Shrine")
                {
                    ChargeShrine.lastRewardShrine = RewardShrine();
                    windows.AddEncounter(EEncounter.RandomStats);
                }
                return true;
            }
            catch
            {
                _activeFillerChest = false;
                _activeFiller = null;
                throw;
            }
            finally { _openingFillerChest = false; }
        }

        static EncounterWindows Encounters()
        {
            var ui = UiManager.Instance;
            if (ui == null)
                return null;
            return ui.encounterWindows;
        }

        internal static bool IsBlockingUiOpen()
        {
            if (_pause == null)
                _pause = Cache.FindObject<PauseUi>(true);
            if ((_pause != null && _pause.IsPaused()) || ArchipelagoChests.IsShowing())
                return true;
            var windows = Encounters();
            return windows != null && windows.HasEncounter();
        }

        internal static bool IsInRun()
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
            if (!_crowdFiller) ShowLaterNotice();
        }

        internal static void Delivered()
        {
            if (_activeFiller == null)
                return;
            var kind = _activeFiller;
            _activeFiller = null;
            if (_crowdFiller) return;
            Waiting.Remove(kind);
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