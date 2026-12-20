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
using Archipelago.MultiClient.Net;
using Archipelago.MultiClient.Net.Enums;
using Archipelago.MultiClient.Net.Models;
using Newtonsoft.Json.Linq;
using HarmonyLib;
using UnityEngine;
using UnityEngine.Localization.Components;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Bonkipelago
{
    internal static partial class ArchipelagoChests
    {
        internal static bool TryInteract(InteractableChest chest)
        {
            if (Spent.Contains(chest.GetInstanceID()) || _pending != null || _scouting)
                return false;

            if (SaveManager.Instance != null && SaveManager.Instance.config.cfGameSettings.skip_chest_animation == 1)
                return OpenInstantly(chest);

            var encounters = UiManager.Instance != null ? UiManager.Instance.encounterWindows : null;
            var window = encounters != null && encounters.chestWindow != null
                ? encounters.chestWindow.TryCast<ChestWindowUi>() : null;
            if (window == null || encounters == null || encounters.HasEncounter()
                || encounters.rewardQueue == null || encounters.rewardQueue.Count != 0)
                return false;
            _pending = chest;
            _window = window;
            _paid = false;
            _token++;
            PrepareOpening(window);
            encounters.AddEncounter(ChestUtility.ChestTypeToEncounter(EChest.Normal));
            if (encounters.activeEncounterWindow == null
                || encounters.activeEncounterWindow.GetInstanceID() != window.GetInstanceID())
            {
                if (encounters.rewardQueue.Count == 1)
                    encounters.rewardQueue.Dequeue();
                ClearPending();
                return false;
            }
            PaintOpening();
            return true;
        }

        static bool OpenInstantly(InteractableChest chest)
        {
            if (!Network.RoomConnected)
            {
                Utils.ShowPopup("Reconnect before opening this chest");
                return false;
            }
            if (!CanPay(chest))
            {
                Utils.ShowPopup("Not enough silver");
                return false;
            }
            bool check = TryNextLocation(out var locationId, out _);
            ItemData item = null;
            if (!check)
            {
                if (!HasRollableItem() || (item = ItemUtility.GetRandomChestItem(EChest.Free,
                    Il2CppAssets.Scripts.Inventory.Stats.PlayerStats.GetStat(Il2CppAssets.Scripts.Menu.Shop.EStat.Luck))) == null)
                {
                    Utils.ShowPopup("No items to roll from");
                    return false;
                }
            }
            SaveManager.Instance.progression.RemoveSilver(NextPrice());
            MarkSpent(chest);
            chest.gameObject.SetActive(false);
            if (check)
            {
                InstantChecks.Add(locationId);
                Network.CompleteLocationId(locationId);
                if (EffectManager.Instance != null)
                    EffectManager.Instance.OnItemAdded(Items.ArchipelagoGreenItem);
            }
            else
                MyPlayer.Instance.inventory.itemInventory.AddItem(item.eItem);
            Il2CppAssets.Scripts.Saves___Serialization.Progression.Stats.MyStats.AddValue(
                Il2CppAssets.Scripts.Saves___Serialization.Progression.Stats.EMyStat.chestsOpened, 1f);
            Il2CppAssets.Scripts.Saves___Serialization.Progression.Stats.RunStats.AddValue(
                Il2CppAssets.Scripts.Saves___Serialization.Progression.Stats.EMyStat.chestsOpened, 1);
            InteractableObjectives.OnUsed("open_chest");
            RefreshHud();
            SaveManager.Instance.SaveProgression();
            return true;
        }

        internal static void Closed()
        {
            if (_committing)
                return;
            ClearPending();
        }

        internal static bool LeaveCloses(ChestWindowUi window)
        {
            if (_pending == null)
                return false;
            if (!IsExiting())
                return true;
            Silence(window);
            CloseChestWindow(window);
            return true;
        }

        internal static bool BlockBanish()
        {
            return _pending != null;
        }

        internal static bool IsSpent(InteractableChest chest)
        {
            return chest != null && Spent.Contains(chest.GetInstanceID());
        }

        internal static void PressLeave()
        {
            if (!IsExiting())
                return;
            _window.b_leave.button.onClick.Invoke();
        }

        internal static void ShowExit(ChestWindowUi window)
        {
            if (!IsExiting() || window.b_leave == null)
                return;
            var leave = window.b_leave;
            leave.gameObject.SetActive(true);
            leave.SetInteractable(true);
            var text = Cache.FindChild(leave.transform, "T_Text");
            Utils.SetTextAndDisableLocalization(text, "Close");
            leave.GetComponent<ButtonTextWrapper>().Refresh();
            SnapPriceButton();
            window.window.FindAllButtonsInWindow();
            MyInputManager.RefreshHorizontalNavigationForChests(true);
        }

        internal static void HideExit(ChestWindowUi window)
        {
            if (window.b_leave == null)
                return;
            window.b_leave.gameObject.SetActive(false);
            var text = Cache.FindChild(window.b_leave.transform, "T_Text");
            var localization = text.GetComponent<LocalizeStringEvent>();
            if (localization != null)
                localization.enabled = true;
            RestoreOpenLabel(window);
        }

        internal static void SnapPriceButton()
        {
            if (!IsExiting() || _window == null || _window.b_open == null)
                return;
            var open = _window.b_open;
            var button = open.gameObject;
            open.SetInteractable(true);
            var label = "Open: " + NextPrice() + " <sprite name=\"silver\">";
            var text = Cache.FindChild(open.transform, "T_Text");
            var tmp = text.GetComponent<TextMeshProUGUI>() ?? text.GetComponentInChildren<TextMeshProUGUI>();
            var resize = open.GetComponent<ResizeOnLocalization>();
            if (resize != null)
                resize.enabled = false;
            if (tmp == null || tmp.text != label)
            {
                RememberOpenButton(button.GetComponent<RectTransform>());
                Utils.SetTextAndDisableLocalization(text, label);
                _priceLayoutUntil = Time.unscaledTime + 0.5f;
            }
            if (Time.unscaledTime > _priceLayoutUntil)
                return;
            if (tmp != null)
                tmp.ForceMeshUpdate(true);
            open.GetComponent<ButtonTextWrapper>().Refresh();
        }

        static void RememberOpenButton(RectTransform rect)
        {
            if (_openButtonSizeSaved)
                return;
            _openButtonSize = rect.sizeDelta;
            _openButtonPosition = rect.anchoredPosition;
            _openButtonSizeSaved = true;
        }

        static void RestoreOpenLabel(ChestWindowUi window)
        {
            if (window.b_open == null)
                return;
            var text = Cache.FindChild(window.b_open.transform, "T_Text");
            var localization = text.GetComponent<LocalizeStringEvent>();
            if (localization != null)
                localization.enabled = true;
            var resize = window.b_open.GetComponent<ResizeOnLocalization>();
            if (resize != null)
                resize.enabled = true;
            if (!_openButtonSizeSaved)
                return;
            var rect = window.b_open.GetComponent<RectTransform>();
            rect.sizeDelta = _openButtonSize;
            rect.anchoredPosition = _openButtonPosition;
        }

        internal static void BeginOpen(ChestWindowUi window)
        {
            if (_pending == null || _scouting || _paid)
                return;
            if (!Network.RoomConnected)
            {
                Utils.ShowPopup("Reconnect before opening this chest");
                return;
            }
            if (!CanPay(_pending))
            {
                Utils.ShowPopup("Not enough silver", window.b_open.transform.position);
                ShowExit(window);
                return;
            }
            if (!TryNextLocation(out var locationId, out _))
            {
                BeginOrdinary(window);
                return;
            }

            var chestId = _pending.GetInstanceID();
            var token = _token;
            var session = Network.session;
            _scouting = true;
            LocationScouts.GetAsync(session, locationId).ContinueWith(task =>
            {
                Utils.RunLater(() => FinishScout(window, chestId, token, locationId, session, task));
            });
        }

        internal static void HideTrade(ChestWindowUi window)
        {
            if (_pending == null && !_paid)
                return;
            if (window.b_banish != null)
                window.b_banish.gameObject.SetActive(false);
            if (window.b_leave != null)
                window.b_leave.gameObject.SetActive(false);
        }

        static void FinishScout(ChestWindowUi window, int chestId, int token, long locationId, ArchipelagoSession session, Task<NetworkItem[]> task)
        {
            if (token != _token || _pending == null || _pending.GetInstanceID() != chestId || _paid)
                return;
            _scouting = false;
            if (!Network.RoomConnected || session != Network.session)
            {
                Utils.ShowPopup("Reconnect before opening this chest");
                return;
            }
            if (!task.IsCompletedSuccessfully || task.Result.Length != 1)
            {
                Utils.ShowPopup("Could not look up the Archipelago item. Try again.");
                return;
            }
            var scout = task.Result[0];

            var chest = _pending;
            if (!CanPay(chest))
            {
                Utils.ShowPopup("Not enough silver", window.b_open.transform.position);
                ShowExit(window);
                return;
            }
            if (!TryNextLocation(out var stillId, out _) || stillId != locationId)
            {
                Utils.ShowPopup("No Archipelago items left");
                return;
            }
            if (!Items.TryGetCustomItem(CardFor(scout.Flags), out var card))
            {
                Log.Error("Archipelago chest card is not registered");
                return;
            }

            var player = session.Players.GetPlayerInfo(scout.Player);
            var title = session.Items.GetItemName(scout.Item, player?.Game);
            if (string.IsNullOrEmpty(title))
                title = "Archipelago Item";
            var who = player?.Name;
            if (string.IsNullOrEmpty(who))
                who = session.Players.GetPlayerName(scout.Player);
            if (string.IsNullOrEmpty(who))
                who = "Slot " + scout.Player;
            var description = "For " + who;

            var save = SaveManager.Instance.progression;
            save.RemoveSilver(NextPrice());
            RefreshHud();
            SaveManager.Instance.SaveProgression();
            _paid = true;
            _committing = true;
            Items.RewardLabeled = true;
            Items.RewardCard = card.eItem;
            Items.RewardTitle = title;
            Items.RewardDescription = description;
            ForcedItem = card;
            card.inItemPool = true;
            if (card.icon == null)
                card.icon = Items.LogoSmallOutlineColorTexture;
            if (card.maxAmount <= 0)
                card.maxAmount = 99;
            if (card.maxAmountPerRun <= 0)
                card.maxAmountPerRun = 99;
            LabelCard(card, title, description);
            if (window.chestOpening != null)
                EnsureRoll(window.chestOpening);
            _rewardLocationId = locationId;
            BeginTrapRoll(window.chestOpening);
            AllowVanillaOpen = true;
            try
            {
                window.OpenButton();
            }
            finally
            {
                AllowVanillaOpen = false;
            }
            _committing = false;
            HideTrade(window);
            Utils.RunNextFrame(() => HideTrade(window));
            MarkSpent(chest);
            chest.gameObject.SetActive(false);
        }

        internal static bool TakeReward(ChestWindowUi window)
        {
            if (_rewardLocationId == 0)
                return false;
            var location = _rewardLocationId;
            _rewardLocationId = 0;
            Network.CompleteLocationId(location);
            RefreshHud();
            Silence(window);
            CloseChestWindow(window);
            return true;
        }

        static void CloseChestWindow(ChestWindowUi window)
        {
            var encounters = UiManager.Instance != null ? UiManager.Instance.encounterWindows : null;
            if (window != null && encounters != null && encounters.activeEncounterWindow != null
                && encounters.activeEncounterWindow.GetInstanceID() == window.GetInstanceID())
            {
                encounters.RewardFinished();
                return;
            }
            if (window != null && window.window != null)
                window.window.Close();
            ClearPending();
            if (MyTime.paused && (encounters == null || !encounters.encounterInProgress))
                MyTime.Unpause();
        }

        internal static void CloseTakenChestWithoutEncounter(ChestWindowUi window)
        {
            if (window == null || window.window == null)
            {
                Log.Error("Cannot close taken chest: chest window is missing");
                return;
            }
            Silence(window);
            window.window.Close();
            Silence(window);
            ClearPending();
            var encounters = UiManager.Instance != null ? UiManager.Instance.encounterWindows : null;
            if (MyTime.paused && (encounters == null || !encounters.encounterInProgress))
                MyTime.Unpause();
        }

        static void BeginOrdinary(ChestWindowUi window)
        {
            if (!HasRollableItem())
            {
                Utils.ShowPopup("No items to roll from");
                ShowExit(window);
                return;
            }
            if (!CanPay(_pending))
            {
                Utils.ShowPopup("Not enough silver", window.b_open.transform.position);
                ShowExit(window);
                return;
            }
            if (TryNextLocation(out _, out _))
                return;
            var chest = _pending;
            var save = SaveManager.Instance.progression;
            save.RemoveSilver(NextPrice());
            RefreshHud();
            SaveManager.Instance.SaveProgression();
            _paid = true;
            AllowVanillaOpen = true;
            try
            {
                window.OpenButton();
            }
            finally
            {
                AllowVanillaOpen = false;
            }
            HideTrade(window);
            MarkSpent(chest);
            chest.gameObject.SetActive(false);
        }

        static EItem CardFor(ItemFlags flags)
        {
            const ItemFlags usefulProgression = ItemFlags.Advancement | ItemFlags.NeverExclude;
            if ((flags & ItemFlags.Trap) != 0)
                return Items.ArchipelagoMainItem;
            if ((flags & usefulProgression) == usefulProgression)
                return Items.ArchipelagoYellowItem;
            if ((flags & ItemFlags.Advancement) != 0)
                return Items.ArchipelagoPinkItem;
            if ((flags & ItemFlags.NeverExclude) != 0)
                return Items.ArchipelagoBlueItem;
            return Items.ArchipelagoGreenItem;
        }

        static ChestWindowUi ChestWindow()
        {
            foreach (var window in Cache.FindAllObjects<ChestWindowUi>())
            {
                if (window.gameObject.scene.IsValid())
                    return window;
            }
            return null;
        }

        static void LabelCard(ItemData card, string title, string descriptionText)
        {
            var table = card.rarity == EItemRarity.Epic ? "ItemsPink"
                : card.rarity == EItemRarity.Rare ? "ItemsBlue"
                : card.rarity == EItemRarity.Legendary ? "ItemsYellow"
                : "ItemsGray";
            var name = Utils.CreateLocalizedString(table, "BonkipelagoChestName", title);
            var description = Utils.CreateLocalizedString(table, "BonkipelagoChestDesc", descriptionText);
            if (name != null)
                card.localizedName = name;
            if (description != null)
                card.localizedDescription = description;
        }

        static void ClearPending()
        {
            EndTrapPresentation();
            _token++;
            _pending = null;
            _paid = false;
            _scouting = false;
            if (ForcedItem != null)
                ForcedItem.inItemPool = false;
            ForcedItem = null;
            _window = null;
            _rewardLocationId = 0;
            Items.RewardLabeled = false;
            Items.RewardTitle = null;
            Items.RewardDescription = null;
            var window = ChestWindow();
            if (window != null)
                HideExit(window);
            RestoreOpening();
        }

        internal static void PrepareOpening(ChestWindowUi window)
        {
            var opening = window.chestOpening;
            if (opening == null)
                return;
            opening.gameObject.SetActive(true);
            if (opening.chestRenderer != null)
                opening.chestRenderer.gameObject.SetActive(true);
            if (opening.chestAnimator != null)
            {
                opening.chestAnimator.enabled = true;
                opening.chestAnimator.Update(0f);
            }
        }

        static void Silence(ChestWindowUi window)
        {
            var opening = window.chestOpening;
            if (opening == null)
                return;
            opening.spinning = false;
            opening.opened = false;
            Stop(opening.sfxOpen);
            Stop(opening.sfxBuildup);
            Stop(opening.sfxBuildupIntro);
            if (opening.chestAnimator != null)
            {
                opening.chestAnimator.Rebind();
                opening.chestAnimator.Update(0f);
                opening.chestAnimator.enabled = false;
            }
            opening.gameObject.SetActive(false);
        }

        static void Stop(AudioSource source)
        {
            if (source != null)
                source.Stop();
        }

        static void RestoreOpening()
        {
            if (_openingRenderer != null)
            {
                if (_openingMesh != null)
                    _openingRenderer.sharedMesh = _openingMesh;
                if (_openingMaterial != null)
                    _openingRenderer.sharedMaterial = _openingMaterial;
            }
            _openingRenderer = null;
            _openingMaterial = null;
            _openingMesh = null;
        }

        static void EnsureOpeningMesh()
        {
            if (_openingSkinned != null || _openingMeshLoading || _openingMeshMissing)
                return;
            _openingMeshLoading = true;
            Utils.LoadMeshFromAssetBundleAsync("assets/cube_11.asset", mesh =>
            {
                _openingMeshLoading = false;
                if (mesh == null)
                {
                    _openingMeshMissing = true;
                    return;
                }
                _openingSkinned = mesh;
                if (_pending != null)
                    PaintOpening();
            });
        }

    }
}
