#if MELONLOADER
using Il2Cpp;
using Il2CppAssets.Scripts.Actors.Player;
using Il2CppAssets.Scripts.Game.Spawning;
using Il2CppAssets.Scripts.Inventory__Items__Pickups.Chests;
using Il2CppAssets.Scripts.Inventory__Items__Pickups.Interactables;
using Il2CppAssets.Scripts.Inventory__Items__Pickups.Items;
using Il2CppAssets.Scripts.Saves___Serialization.SaveFiles;
using Il2CppAssets.Scripts.Utility;
using Il2CppTMPro;
#else
using Assets.Scripts.Actors.Player;
using Assets.Scripts.Game.Spawning;
using Assets.Scripts.Inventory__Items__Pickups.Chests;
using Assets.Scripts.Inventory__Items__Pickups.Interactables;
using Assets.Scripts.Inventory__Items__Pickups.Items;
using Assets.Scripts.Saves___Serialization.SaveFiles;
using Assets.Scripts.Utility;
using TMPro;
#endif
using System;
using System.Collections.Generic;
using System.Reflection;
using Archipelago.MultiClient.Net.Enums;
using Newtonsoft.Json.Linq;
using HarmonyLib;
using UnityEngine;
using UnityEngine.Localization.Components;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Bonkipelago
{
    [HarmonyPatch(typeof(GameManager), "StartPlaying")]
    static class ArchipelagoChestRunPatch
    {
        public static void Postfix()
        {
            if (Network.deathLinkThreshold > 0)
                ArchipelagoChests.RefreshHud();
            else
                ArchipelagoChests.ResetPaid();
        }
    }

    [HarmonyPatch(typeof(GameManager), "OnDied")]
    static class ArchipelagoChestDeathPatch
    {
        public static void Postfix()
        {
            DeathDiagnostics.Write("death chest HUD refresh starting");
            if (Network.deathLinkThreshold > 0)
                ArchipelagoChests.ResetPaid();
            DeathDiagnostics.Write("death chest HUD refresh finished");
        }
    }

    [HarmonyPatch(typeof(KillsAndGoldCounter), "Start")]
    static class ArchipelagoChestPriceHudPatch
    {
        public static void Postfix()
        {
            ArchipelagoChests.RefreshHud();
        }
    }

    [HarmonyPatch(typeof(SpawnInteractables), "SpawnChests")]
    static class ArchipelagoChestSpawnPatch
    {
        public static void Postfix(SpawnInteractables __instance)
        {
            ArchipelagoChests.SpawnExtra(__instance);
        }
    }

    [HarmonyPatch(typeof(InteractableChest), "Awake")]
    static class ArchipelagoChestAwakePatch
    {
        public static void Prefix(InteractableChest __instance)
        {
            ArchipelagoChests.MarkArmed(__instance);
        }
    }

    [HarmonyPatch(typeof(InteractableChest), "Start")]
    static class ArchipelagoChestStartPatch
    {
        public static void Postfix(InteractableChest __instance)
        {
            if (ArchipelagoChests.Is(__instance))
            {
                ArchipelagoChests.PaintWorld(__instance);
                ArchipelagoChests.PaintIcon(__instance);
            }
        }
    }

    [HarmonyPatch(typeof(InteractableChest), "OnChestWindowClose")]
    static class ArchipelagoChestVanillaPaymentPatch
    {
        public static bool Prefix(InteractableChest __instance)
        {
            return !ArchipelagoChests.Is(__instance);
        }
    }

    [HarmonyPatch(typeof(InteractableChest), "OnDisable")]
    static class ArchipelagoChestDisablePatch
    {
        public static bool Prefix(InteractableChest __instance)
        {
            return !ArchipelagoChests.Is(__instance) || !ArchipelagoChests.IsSpent(__instance);
        }
    }

    [HarmonyPatch(typeof(InteractableChest), "OnDestroy")]
    static class ArchipelagoChestDestroyPatch
    {
        public static void Prefix(InteractableChest __instance)
        {
            ArchipelagoChests.Forget(__instance);
        }
    }

    [HarmonyPatch(typeof(ShrineInformationUi), "Init")]
    static class ArchipelagoChestTrackerInitPatch
    {
        public static void Postfix(ShrineInformationUi __instance)
        {
            ArchipelagoChests.RegisterTracker(__instance);
        }
    }

    [HarmonyPatch(typeof(ShrineInformationUi), "OnDestroy")]
    static class ArchipelagoChestTrackerDestroyPatch
    {
        public static void Prefix(ShrineInformationUi __instance)
        {
            ArchipelagoChests.ForgetTracker(__instance);
        }
    }

    [HarmonyPatch(typeof(ShrineInformationUi), "Refresh")]
    static class ArchipelagoChestTrackerRefreshPatch
    {
        public static void Postfix()
        {
            ArchipelagoChests.RefreshTracker();
        }
    }

    [HarmonyPatch(typeof(InteractablesStatus), "OnInteractableUse")]
    static class ArchipelagoChestDebugUsePatch
    {
        public static bool Prefix(BaseInteractable interactable)
        {
            var chest = interactable != null ? interactable.TryCast<InteractableChest>() : null;
            return !ArchipelagoChests.Is(chest) || ArchipelagoChests.RecordingUse;
        }
    }

    [HarmonyPatch(typeof(InteractableChest), "GetDebugName")]
    static class ArchipelagoChestNamePatch
    {
        public static bool Prefix(InteractableChest __instance, ref string __result)
        {
            if (!ArchipelagoChests.Is(__instance))
                return true;
            __result = "Archipelago Chests";
            return false;
        }
    }

    [HarmonyPatch(typeof(InteractableChest), "GetInteractString")]
    static class ArchipelagoChestPromptPatch
    {
        public static bool Prefix(InteractableChest __instance, ref string __result)
        {
            if (!ArchipelagoChests.Is(__instance))
                return true;
            __result = ArchipelagoChests.InteractionText;
            return false;
        }
    }

    [HarmonyPatch(typeof(InteractableChest), "Interact")]
    static class ArchipelagoChestInteractPatch
    {
        public static bool Prefix(InteractableChest __instance, ref bool __result)
        {
            if (!ArchipelagoChests.Is(__instance))
            {
                var locked = RunInteractables.ChestMessage(__instance);
                if (locked != null)
                {
                    Utils.ShowPopup(locked);
                    __result = false;
                    return false;
                }
                if (ArchipelagoChests.HasRollableItem())
                    return true;
                Utils.ShowPopup("No items to roll from");
                __result = false;
                return false;
            }
            __result = ArchipelagoChests.TryInteract(__instance);
            return false;
        }
    }

    [HarmonyPatch]
    static class ArchipelagoChestForcePromptPatch
    {
        static IEnumerable<MethodBase> TargetMethods()
        {
            yield return AccessTools.Method(typeof(DetectInteractables), "StartHovering");
            yield return AccessTools.Method(typeof(DetectInteractables), "RefreshCurrentInteractable");
            yield return AccessTools.Method(typeof(DetectInteractables), "Update");
        }

        public static void Postfix(DetectInteractables __instance)
        {
            ArchipelagoChests.ForcePrompt(__instance);
        }
    }

    [HarmonyPatch(typeof(ChestWindowUi), "OnClose")]
    static class ArchipelagoChestClosePatch
    {
        public static void Postfix()
        {
            Rewards.ChestClosed();
            ArchipelagoChests.Closed();
            ArchipelagoChests.SkipArmed = false;
        }
    }

    [HarmonyPatch(typeof(ChestWindowUi), "Open")]
    static class ArchipelagoChestOpenPatch
    {
        public static void Prefix(ChestWindowUi __instance)
        {
            Rewards.ChestOpened();
            ArchipelagoChestTakePatch.TakenWithoutEncounter = false;
            ArchipelagoChestOpenButtonPatch.OpenCounted = false;
            ArchipelagoChests.SkipArmed = false;
            ArchipelagoChests.PrepareOpening(__instance);
        }
    }

    [HarmonyPatch(typeof(ChestWindowUi), "ShowOpenButton")]
    static class ArchipelagoChestShowOpenPatch
    {
        public static void Postfix(ChestWindowUi __instance)
        {
            if (ArchipelagoChests.IsExiting())
                ArchipelagoChests.ShowExit(__instance);
            else
                ArchipelagoChests.HideExit(__instance);
        }
    }

    [HarmonyPatch(typeof(Window), "Update")]
    static class ArchipelagoChestWindowUpdatePatch
    {
        public static void Postfix()
        {
            ArchipelagoChests.SnapPriceButton();
            if (!ArchipelagoChests.IsExiting())
                return;
            if (MyInputManager.GetButtonDown(MyInputManager.UICancel))
                ArchipelagoChests.PressLeave();
        }
    }

    [HarmonyPatch(typeof(PauseUi), "Pause")]
    static class ArchipelagoChestPausePatch
    {
        public static bool Prefix()
        {
            if (!ArchipelagoChests.IsShowing())
                return true;
            if (ArchipelagoChests.IsExiting())
                ArchipelagoChests.PressLeave();
            return false;
        }
    }

    [HarmonyPatch(typeof(ChestWindowUi), "DiscardButton")]
    static class ArchipelagoChestDiscardPatch
    {
        public static bool Prefix(ChestWindowUi __instance)
        {
            return !ArchipelagoChests.LeaveCloses(__instance);
        }
    }

    [HarmonyPatch(typeof(ChestWindowUi), "TakeButton")]
    static class ArchipelagoChestTakePatch
    {
        internal static ChestWindowUi TakingWindow { get; private set; }
        internal static bool TakenWithoutEncounter { get; set; }

        public static bool Prefix(ChestWindowUi __instance)
        {
            TakingWindow = null;
            if (TakenWithoutEncounter)
                return false;
            if (ArchipelagoChests.TakeReward(__instance))
                return false;
            TakingWindow = __instance;
            return true;
        }

        public static void Finalizer()
        {
            TakingWindow = null;
        }
    }

    [HarmonyPatch(typeof(ChestWindowUi), "BanishButton")]
    static class ArchipelagoChestBanishPatch
    {
        public static bool Prefix()
        {
            return !ArchipelagoChests.BlockBanish();
        }
    }

    [HarmonyPatch(typeof(InteractableChest), "CanInteract")]
    static class ArchipelagoChestCanInteractPatch
    {
        public static bool Prefix(InteractableChest __instance, ref bool __result)
        {
            if (!ArchipelagoChests.IsSpent(__instance))
                return true;
            __result = false;
            return false;
        }
    }

    [HarmonyPatch(typeof(ChestWindowUi), "OpeningFinished")]
    static class ArchipelagoChestOpenedPatch
    {
        public static void Postfix(ChestWindowUi __instance)
        {
            ArchipelagoChests.HideTrade(__instance);
        }
    }

    [HarmonyPatch]
    static class ArchipelagoChestRollPatch
    {
        static IEnumerable<MethodBase> TargetMethods()
        {
            yield return AccessTools.Method(typeof(ItemUtility), "GetRandomChestItem");
            yield return AccessTools.Method(typeof(ItemUtility), "GetRandomItem");
            yield return AccessTools.Method(typeof(ItemUtility), "GetRandomItemFromRarity");
        }

        public static bool Prefix(ref ItemData __result)
        {
            return ArchipelagoChests.TakeForcedRoll(ref __result);
        }

        public static void Postfix(ref ItemData __result)
        {
            ArchipelagoChests.KeepRoll(ref __result);
        }

        public static Exception Finalizer(ref ItemData __result, Exception __exception)
        {
            return ArchipelagoChests.KeepRoll(ref __result, __exception);
        }
    }

    [HarmonyPatch(typeof(ChestOpening), "OpenChest")]
    static class ArchipelagoChestOpenChestPatch
    {
        public static void Prefix(ChestOpening __instance)
        {
            ArchipelagoChests.MarkRollLive();
            if (ArchipelagoChests.ForcedItem != null)
                ArchipelagoChests.EnsureRoll(__instance);
        }

        public static void Postfix(ChestOpening __instance)
        {
            ArchipelagoChests.EnsureRoll(__instance);
            ArchipelagoChests.SkipArmed = true;
            ArchipelagoChests.SkipFrame = Time.frameCount;
        }

        public static Exception Finalizer(ChestOpening __instance, Exception __exception)
        {
            if (__exception == null)
                return null;
            Log.Error("Archipelago chest open: " + __exception.GetBaseException().Message);
            return null;
        }
    }

    [HarmonyPatch(typeof(ChestOpening), "Update")]
    static class ArchipelagoChestRollIconPatch
    {
        public static void Prefix(ChestOpening __instance)
        {
            if (ArchipelagoChests.SkipArmed && !__instance.skipped && Time.frameCount > ArchipelagoChests.SkipFrame)
                __instance.canSkip = true;
            if (!ArchipelagoChests.SpinStuck(__instance) || ArchipelagoChests.ForcedItem == null)
                return;
            ArchipelagoChests.EnsureRoll(__instance);
        }

        public static void Postfix(ChestOpening __instance)
        {
            if (ArchipelagoChests.ForcedItem != null && ArchipelagoChests.ForcedItem.eItem == Items.ArchipelagoMainItem)
                ArchipelagoChests.WatchTrapRoll(__instance);
            else if (ArchipelagoChests.ForcedItem != null)
                ArchipelagoChests.SkipRoll(__instance);
        }

        public static Exception Finalizer(ChestOpening __instance, Exception __exception)
        {
            if (__exception == null || !ArchipelagoChests.SpinStuck(__instance))
                return __exception;
            Log.Error("Archipelago chest roll: " + __exception.GetBaseException().Message);
            return null;
        }
    }

    [HarmonyPatch(typeof(ChestWindowUi), "OpeningFinished")]
    static class ArchipelagoChestFinishedGuardPatch
    {
        public static void Prefix(ChestWindowUi __instance)
        {
            ArchipelagoChests.SkipArmed = false;
            if (ArchipelagoChests.ForcedItem == null)
                return;
            var title = string.IsNullOrEmpty(Items.RewardTitle) ? "Archipelago Item" : Items.RewardTitle;
            var description = Items.RewardDescription ?? "";
            if (__instance.t_itemName != null)
                __instance.t_itemName.text = title;
            if (__instance.t_itemDesc != null)
                __instance.t_itemDesc.text = description;
            ArchipelagoChests.RestoreTrapBeams(__instance.chestOpening);
        }

        public static void Postfix(ChestWindowUi __instance)
        {
            ArchipelagoChests.PaintTrapLabel(__instance);
        }

        public static Exception Finalizer(ChestWindowUi __instance, Exception __exception)
        {
            if (__exception == null)
                return null;
            Log.Error("Archipelago chest finished: " + __exception.GetBaseException().Message);
            var takeShown = __instance.b_take != null && __instance.b_take.gameObject.activeSelf;
            if (takeShown)
            {
                if (ArchipelagoChests.ForcedItem != null)
                    ArchipelagoChests.HideTrade(__instance);
                return null;
            }
            ArchipelagoChests.RecoverEmpty(__instance);
            return null;
        }
    }

    [HarmonyPatch(typeof(ChestOpening), "SetRender")]
    static class ArchipelagoChestRenderPatch
    {
        public static void Postfix(ChestOpening __instance)
        {
            ArchipelagoChests.RememberOpeningBase(__instance.chestRenderer);
            ArchipelagoChests.PaintOpening();
        }
    }

    [HarmonyPatch(typeof(ChestWindowUi), "OpenButton")]
    internal static class ArchipelagoChestOpenButtonPatch
    {
        internal static bool OpenCounted { get; set; }

        public static bool Prefix(ChestWindowUi __instance, out bool __state)
        {
            __state = (ArchipelagoChests.AllowVanillaOpen || !ArchipelagoChests.IsShowing()) && !OpenCounted
                && __instance.b_open != null && __instance.b_open.gameObject.activeInHierarchy;
            ArchipelagoChests.PrepareOpenAttempt();
            if (!ArchipelagoChests.IsShowing() && !ArchipelagoChests.HasRollableItem())
            {
                __state = false;
                ArchipelagoChests.RecoverEmpty(__instance, false);
                return false;
            }
            if (ArchipelagoChests.AllowVanillaOpen || !ArchipelagoChests.IsShowing())
                return true;
            ArchipelagoChests.BeginOpen(__instance);
            return false;
        }

        public static void Postfix(bool __state)
        {
            if (!__state || OpenCounted) return;
            OpenCounted = true;
            if (Rewards.IsFillerChest)
                OpenChest.A_Open?.Invoke();
            if (!ArchipelagoChests.IsShowing())
                InteractableObjectives.MarkArmedChest();
            InteractableObjectives.OnUsed("open_chest");
        }

        public static Exception Finalizer(ChestWindowUi __instance, Exception __exception)
        {
            if (__exception == null)
                return null;
            Log.Error("Chest open failed: " + __exception.GetBaseException().Message);
            if (ArchipelagoChests.ForcedItem != null || __instance.itemData != null)
                ArchipelagoChests.FinishWithoutRoll(__instance);
            else
                ArchipelagoChests.RecoverEmpty(__instance);
            return null;
        }
    }
}