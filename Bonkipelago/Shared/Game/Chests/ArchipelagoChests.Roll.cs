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
using Archipelago.MultiClient.Net.Enums;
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
        internal static void PrepareOpenAttempt()
        {
            _emptyHandled = false;
        }

        internal static ItemData UnlockedItem()
        {
            var pool = Il2CppAssets.Scripts.Inventory__Items__Pickups.RunUnlockables.availableItems;
            if (pool == null)
                return null;
            var open = new List<ItemData>();
            var rarities = new[]
            {
                EItemRarity.Common,
                EItemRarity.Rare,
                EItemRarity.Epic,
                EItemRarity.Legendary,
                EItemRarity.Corrupted
            };
            for (var r = 0; r < rarities.Length; r++)
            {
                if (!pool.TryGetValue(rarities[r], out var list) || list == null)
                    continue;
                for (var i = 0; i < list.Count; i++)
                {
                    var item = list[i];
                    if (!CanReceive(item))
                        continue;
                    open.Add(item);
                }
            }
            if (open.Count == 0)
                return null;
            return open[UnityEngine.Random.Range(0, open.Count)];
        }

        static bool? _hasUncappedItem;

        internal static void InvalidateRollableItems()
        {
            _hasUncappedItem = null;
        }

        internal static bool HasRollableItem()
        {
            if (_hasUncappedItem == true)
                return true;
            var pool = Il2CppAssets.Scripts.Inventory__Items__Pickups.RunUnlockables.availableItems;
            if (pool == null)
                return false;
            var rarities = new[]
            {
                EItemRarity.Common,
                EItemRarity.Rare,
                EItemRarity.Epic,
                EItemRarity.Legendary,
                EItemRarity.Corrupted
            };
            var canReceive = false;
            for (var r = 0; r < rarities.Length; r++)
            {
                if (!pool.TryGetValue(rarities[r], out var list) || list == null)
                    continue;
                for (var i = 0; i < list.Count; i++)
                {
                    var item = list[i];
                    if (item != null && !Items.CustomItems.ContainsKey(item.eItem)
                        && Items.IsTurnedOn(item)
                        && item.maxAmount <= 0 && item.maxAmountPerRun <= 0)
                    {
                        _hasUncappedItem = true;
                        return true;
                    }
                    if (CanReceive(item))
                        canReceive = true;
                }
            }
            _hasUncappedItem = false;
            return canReceive;
        }

        internal static bool CanReceive(ItemData item)
        {
            if (item == null || Items.CustomItems.ContainsKey(item.eItem) || !Items.IsTurnedOn(item))
                return false;
            if (item.maxAmount <= 0 && item.maxAmountPerRun <= 0)
                return true;
            var inventory = GameManager.Instance != null ? GameManager.Instance.GetPlayerInventory() : null;
            var items = inventory != null ? inventory.itemInventory : null;
            if (items == null)
                return false;
            var amount = items.GetAmount(item.eItem);
            if (item.maxAmount > 0 && amount >= item.maxAmount)
                return false;
            if (item.maxAmountPerRun > 0)
            {
                var pickedUp = Il2CppAssets.Scripts.Inventory__Items__Pickups.RunUnlockables.numItemsPickedupThisRun;
                var received = pickedUp != null && pickedUp.TryGetValue(item.eItem, out var count) ? count : amount;
                if (received >= item.maxAmountPerRun)
                    return false;
            }
            return true;
        }

        internal static bool TakeForcedRoll(ref ItemData result)
        {
            Items.DropTurnedOffFromPool();
            if (ForcedItem == null)
                return true;
            result = ForcedItem;
            return false;
        }

        internal static void KeepRoll(ref ItemData result)
        {
            if (ForcedItem != null || result != null)
                return;
            result = UnlockedItem();
        }

        internal static Exception KeepRoll(ref ItemData result, Exception exception)
        {
            if (exception == null)
                return null;
            var item = ForcedItem != null ? ForcedItem : UnlockedItem();
            if (item == null)
                return exception;
            result = item;
            return null;
        }

        internal static bool SpinStuck(ChestOpening opening)
        {
            if (opening == null || !opening.spinning)
                return false;
            var list = opening.rollingItems;
            return list == null || list.Count == 0;
        }

        internal static void MarkRollLive()
        {
            if (ForcedItem != null)
                _rollLive = true;
        }

        internal static void SkipRoll(ChestOpening opening)
        {
            if (opening.skipped || (!opening.spinning && !opening.canSkip))
                return;
            if (!MyInputManager.GetButtonDown(MyInputManager.Interact) && !MouseClicked())
                return;
            opening.skipped = true;
        }

        static bool MouseClicked()
        {
            if (Input.GetMouseButtonDown(0))
                return true;
            if (!Il2CppRewired.ReInput.isReady)
                return false;
            var mouse = Il2CppRewired.ReInput.controllers.Mouse;
            return mouse != null && mouse.GetButtonDown(0);
        }

        static bool MouseHeld()
        {
            if (Input.GetMouseButton(0))
                return true;
            if (!Il2CppRewired.ReInput.isReady)
                return false;
            var mouse = Il2CppRewired.ReInput.controllers.Mouse;
            return mouse != null && mouse.GetButton(0);
        }

        internal static void FinishWithoutRoll(ChestWindowUi window)
        {
            if (_rollLive || _emptyHandled)
                return;
            if (window == null)
                window = _window != null ? _window : ChestWindow();
            var item = ForcedItem != null ? ForcedItem : window != null ? window.itemData : null;
            if (window == null || item == null)
            {
                RecoverEmpty(window);
                return;
            }
            window.itemData = item;
            var opening = window.chestOpening;
            if (opening != null)
            {
                opening.spinning = false;
                opening.opened = true;
                opening.itemData = item;
                if (ForcedItem != null)
                {
                    EnsureRoll(opening);
                    PaintRollIcon(opening);
                }
            }
            try
            {
                window.OpeningFinished(item);
                _emptyHandled = true;
                if (ForcedItem != null)
                    HideTrade(window);
            }
            catch (Exception e)
            {
                Log.Error("Chest roll failed: " + e.GetBaseException().Message);
                _emptyHandled = false;
                RecoverEmpty(window);
            }
        }

        internal static void RecoverEmpty(ChestWindowUi window, bool showPopup = true)
        {
            if (_emptyHandled)
                return;
            _emptyHandled = true;
            if (_rewardLocationId != 0)
            {
                var location = _rewardLocationId;
                _rewardLocationId = 0;
                Network.CompleteLocationId(location);
                RefreshHud();
            }
            if (window == null)
                window = _window != null ? _window : ChestWindow();
            if (showPopup && (IsShowing() || window == null))
                Utils.ShowPopup("No items to roll from");
            if (window != null)
            {
                if (!IsShowing())
                    Rewards.EmptyChest(ChestUtility.ChestTypeToEncounter(window.chestType));
                Silence(window);
                CloseChestWindow(window);
                return;
            }
            ClearPending();
            var encounters = UiManager.Instance != null ? UiManager.Instance.encounterWindows : null;
            if (MyTime.paused && (encounters == null || !encounters.HasEncounter()))
                MyTime.Unpause();
        }

        internal static void EnsureRoll(ChestOpening opening)
        {
            var item = ForcedItem;
            if (item == null || opening == null)
                return;
            if (item.icon == null)
                item.icon = Items.LogoSmallOutlineColorTexture;
            var list = opening.rollingItems;
            if (list == null)
            {
                list = new Il2CppSystem.Collections.Generic.List<ItemData>();
                opening.rollingItems = list;
            }
            var missing = true;
            for (var i = 0; i < list.Count; i++)
            {
                if (list[i] == item)
                {
                    missing = false;
                    break;
                }
            }
            if (missing)
            {
                list.Clear();
                for (var i = 0; i < 8; i++)
                    list.Add(item);
            }
        }

        internal static void PaintRollIcon(ChestOpening opening)
        {
            var item = ForcedItem;
            if (item == null || opening == null || opening.itemIcon == null)
                return;
            var icon = item.icon != null ? item.icon : Items.LogoSmallOutlineColorTexture;
            if (icon != null)
                opening.itemIcon.texture = icon;
        }

        static bool IsTrapCard()
        {
            return ForcedItem != null && ForcedItem.eItem == Items.ArchipelagoMainItem;
        }

        sealed class TrapRoll(EItemRarity rarity, string buildupPath, string skipPath)
        {
            internal EItemRarity Rarity => rarity;
            internal AudioClip Buildup { get; private set; }
            internal AudioClip Skip { get; private set; }

            internal void LoadAudio()
            {
                Utils.LoadAudioClipFromAssetBundleAsync(buildupPath, clip => Buildup = clip);
                Utils.LoadAudioClipFromAssetBundleAsync(skipPath, clip =>
                {
                    if (clip != null && clip.loadState == AudioDataLoadState.Unloaded)
                        clip.LoadAudioData();
                    Skip = clip;
                });
            }

            internal (AudioClip, AudioClip) ReplaceAudio(ChestOpening opening, (AudioClip, AudioClip) clips)
            {
                (AudioClip, AudioClip) previous;
                switch (rarity)
                {
                    case EItemRarity.Rare:
                        previous = (opening.buildupRare, opening.skipRare);
                        (opening.buildupRare, opening.skipRare) = clips;
                        break;
                    case EItemRarity.Epic:
                        previous = (opening.buildupEpic, opening.skipEpic);
                        (opening.buildupEpic, opening.skipEpic) = clips;
                        break;
                    case EItemRarity.Legendary:
                        previous = (opening.buildupLegendary, opening.skipLegendary);
                        (opening.buildupLegendary, opening.skipLegendary) = clips;
                        break;
                    default:
                        throw new ArgumentOutOfRangeException(nameof(rarity));
                }
                return previous;
            }
        }

        internal static void EnsureTrapAudio()
        {
            if (_trapAudioRequested)
                return;
            _trapAudioRequested = true;
            foreach (var roll in TrapRolls)
                roll.LoadAudio();
        }

        static void BeginTrapRoll(ChestOpening opening)
        {
            if (!IsTrapCard() || _trapRoll != null)
                return;
            _trapRoll = TrapRolls[System.Random.Shared.Next(TrapRolls.Length)];
            ForcedItem.rarity = _trapRoll.Rarity;
            _trapOpening = opening;
            _holdOpenClick = true;
            _trapSpinningSeen = false;
            _trapHit = false;
            MuteHitAudio(opening);
            if (opening != null && _trapRoll.Buildup != null && _trapRoll.Skip != null)
                _stockTrapClips = _trapRoll.ReplaceAudio(opening, (_trapRoll.Buildup, _trapRoll.Skip));
        }

        internal static void WatchTrapRoll(ChestOpening opening)
        {
            if (opening != _trapOpening || !IsTrapCard())
                return;
            if (_holdOpenClick)
            {
                opening.skipped = false;
                if (!MouseHeld())
                    _holdOpenClick = false;
            }
            if (opening.spinning)
                _trapSpinningSeen = true;
            if (!_trapSpinningSeen || _trapHit || opening.spinning)
                return;
            _trapHit = true;
            RestoreTrapRarity();
        }

        internal static void RestoreTrapBeams(ChestOpening opening)
        {
            if (!_trapHit)
                return;
            ShowTrapHit(opening);
        }

        static void ShowTrapHit(ChestOpening opening)
        {
            if (opening == null)
                return;
            SetFx(opening.fxCommon, false);
            SetFx(opening.fxRare, false);
            SetFx(opening.fxEpic, false);
            SetFx(opening.fxLegendary, false);
            SetFx(opening.fxFinal, false);
            SetFx(opening.fxCorrupted, true);
            TintParticle(opening.backgroundGlow, ref _glowSaved, ref _stockGlow);
            TintParticle(opening.itemShine, ref _shineSaved, ref _stockShine);
        }

        static void RestoreTrapRarity()
        {
            if (_trapRoll != null && IsTrapCard())
                ForcedItem.rarity = Items.ArchipelagoRarity;
        }

        static void SetFx(GameObject fx, bool on)
        {
            if (fx != null && fx.activeSelf != on)
                fx.SetActive(on);
        }

        static void TintParticle(ParticleSystem particles, ref bool saved, ref ParticleSystem.MinMaxGradient stock)
        {
            if (particles == null)
                return;
            var main = particles.main;
            if (!saved)
            {
                stock = main.startColor;
                saved = true;
            }
            main.startColor = TrapRed;
        }

        internal static void PaintTrapLabel(ChestWindowUi window)
        {
            if (!IsTrapCard() || window.t_itemRarity == null)
                return;
            window.t_itemRarity.text = "Trap";
            window.t_itemRarity.color = TrapRed;
        }

        static void EndTrapPresentation()
        {
            if (_trapOpening != null)
            {
                if (_stockTrapClips is { } clips)
                    _trapRoll.ReplaceAudio(_trapOpening, clips);
                RestoreParticle(_trapOpening.backgroundGlow, ref _glowSaved, ref _stockGlow);
                RestoreParticle(_trapOpening.itemShine, ref _shineSaved, ref _stockShine);
                if (_trapHit && _trapOpening.fxCorrupted != null)
                    _trapOpening.fxCorrupted.SetActive(false);
                RestoreHitAudio(_trapOpening);
            }
            RestoreTrapRarity();
            _stockTrapClips = null;
            _trapRoll = null;
            _trapOpening = null;
            _holdOpenClick = false;
            _trapSpinningSeen = false;
            _trapHit = false;
            _rollLive = false;
        }

        static void MuteHitAudio(ChestOpening opening)
        {
            if (opening == null || _hitAudioMuted)
                return;
            SilenceBeam(opening.fxCorrupted);
            _hitAudioMuted = true;
        }

        static void SilenceBeam(GameObject fx)
        {
            if (fx == null)
                return;
            var source = fx.GetComponent<AudioSource>();
            if (source != null)
            {
                source.Stop();
                source.enabled = false;
            }
            var play = fx.GetComponent<PlaySfxOnEnable>();
            if (play != null)
                play.enabled = false;
        }

        static void RestoreHitAudio(ChestOpening opening)
        {
            if (!_hitAudioMuted || opening == null)
                return;
            if (opening.fxCorrupted != null)
                opening.fxCorrupted.SetActive(false);
            RestoreBeam(opening.fxCorrupted);
            _hitAudioMuted = false;
        }

        static void RestoreBeam(GameObject fx)
        {
            if (fx == null)
                return;
            var source = fx.GetComponent<AudioSource>();
            if (source != null)
                source.enabled = true;
            var play = fx.GetComponent<PlaySfxOnEnable>();
            if (play != null)
                play.enabled = true;
        }

        static void RestoreParticle(ParticleSystem particles, ref bool saved, ref ParticleSystem.MinMaxGradient stock)
        {
            if (!saved || particles == null)
                return;
            var main = particles.main;
            main.startColor = stock;
            saved = false;
        }

    }
}