#if MELONLOADER
using Il2Cpp;
using Il2CppAssets.Scripts.Saves___Serialization.Progression.Achievements;
#else
using Assets.Scripts.Saves___Serialization.Progression.Achievements;
#endif
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;

namespace Bonkipelago.UI
{
    internal static class UnlocksTab
    {
        public static UnlockableBase selectedUnlockable = null;
        static readonly HashSet<string> ShownToggles = new();

        public static void Select(UnlockContainer container)
        {
            if (container == null || container.unlockable == null) return;
            selectedUnlockable = container.unlockable;
            RefreshFooter();
            var unlockable = container.unlockable;
            Utils.RunNextFrame(() =>
            {
                if (selectedUnlockable == unlockable)
                    RefreshFooter();
            });
        }

        internal static void SetFooterDescription(UnlocksFooter footer, string text)
        {
            if (footer.t_unlockDescription != null)
                Utils.SetTextAndDisableLocalization(footer.t_unlockDescription.transform, text);

            var descGo = Cache.GetChildWithoutError(footer.gameObject, "Footer/Content/T_Desc (1)");
            if (descGo != null)
                Utils.SetTextAndDisableLocalization(descGo.transform, text);
        }

        private static string FooterDescription(string status)
        {
            if (!BonkipelagoSettings.ShowItemDescriptions)
                return status;
            string description;
            var character = selectedUnlockable.TryCast<CharacterData>();
            if (character != null)
                description = "Main weapon changed to " + character.weapon.GetName();
            else
                description = selectedUnlockable.GetDescription();
            if (string.IsNullOrEmpty(description))
                return status;
            if (string.IsNullOrEmpty(status))
                return description;
            return description + "\n" + status;
        }

        public static void Initialize()
        {
            if (!Cache.IsGameObjectActive("UI/Tabs/W_Unlocks")) return;
            // Log.Msg("Initializing UnlocksTab");
        }

        public static void SyncToggle(UnlockContainer container)
        {
            if (container == null) return;
            var unlockable = container.unlockable;
            if (unlockable == null || container.activationToggle == null) return;
            var toggleKey = unlockable.GetType().Name + "\n" + unlockable.GetInternalName();
            if (!Save.IsUnlocked(unlockable))
            {
                if (container.activationToggle.activeSelf)
                    ShownToggles.Add(toggleKey);
                container.activationToggle.SetActive(false);
                return;
            }
            if (unlockable.canAlwaysToggle || ShownToggles.Contains(toggleKey))
                container.activationToggle.SetActive(true);
        }

        public static void RefreshItems()
        {
            if (!MenuVisibility.IsUnlocksVisible()) return;
            var windows = Cache.FindObjects<UnlocksUi>();
            if (windows.Length == 0) return;

            HintCache.EnsureHintsFetched();
            for (int w = 0; w < windows.Length; w++)
            {
                var ui = windows[w];
                if (ui == null || !ui.isActiveAndEnabled) continue;
                if (UnlocksOther.Refresh(ui)) continue;
                var unlocksTab = Cache.FindChild(ui.transform, "WindowLayers/Content/ScrollRect/Content");
                if (unlocksTab == null) continue;
                for (int i = 0; i < unlocksTab.childCount; i++)
                {
                    var child = unlocksTab.GetChild(i);
                    if (!child.gameObject.activeInHierarchy) continue;
                    var container = Cache.GetComponent<UnlockContainer>(child.gameObject);
                    if (container == null) continue;
                    RefreshItem(container);

                }
            }
        }

        internal static void RefreshItem(UnlockContainer container)
        {
            if (container == null || !container.gameObject.activeInHierarchy) return;
            var child = container.transform;
            var unlockable = container.unlockable;
            if (unlockable == null) return;
            if (unlockable.GetInternalName() == Items.ArchipelagoMainItem.ToString()) return;
            var isUnlocked = Save.IsUnlocked(unlockable);
            SyncToggle(container);
            SetLocked(child.gameObject, !isUnlocked);
            var hintName = Utils.GetHintNameFromUnlockable(unlockable);
            ShowHintIcon(child.gameObject, !isUnlocked && !string.IsNullOrEmpty(hintName) && HintCache.HasHint(hintName));
        }

        internal static void SetLocked(GameObject card, bool locked)
        {
            UnavailableOverlay.EnsureUnavailableOverlay(card, locked, 0.6f);
            Cache.GetChildWithoutError(card, "BackgroundTexture (1)")?.SetActive(!locked);
        }

        internal static void ShowHintIcon(GameObject card, bool visible)
        {
            var hintIcon = Cache.GetChildWithoutError(card, "I_Hint");
            if (hintIcon == null && !visible) return;
            if (hintIcon == null)
            {
                var alert = Cache.GetChildWithoutError(card, "Alert (3)");
                if (alert != null)
                {
                    hintIcon = Cache.CacheGameObject(UnityEngine.Object.Instantiate(alert.gameObject, card.transform));
                    hintIcon.name = "I_Hint";
                    UnityEngine.Object.Destroy(Cache.GetComponent<AlertIcon>(hintIcon));
                    var animateUi = hintIcon.AddComponent<AnimateUi>();
                    animateUi.enabled = true;
                    var rawImage = Cache.GetComponent<RawImage>(hintIcon);
                    if (rawImage != null)
                    {
                        rawImage.texture = Items.LogoSmallOutlineColorTexture;
                        rawImage.color = new Color(1f, 1f, 1f, 1f);
                        rawImage.rectTransform.sizeDelta = new Vector2(45, 45);
                    }
                }
            }
            if (hintIcon != null)
                hintIcon.SetActive(visible);
        }

        internal static void Opened(UnlocksUi ui)
        {
            if (ui == null || !ui.isActiveAndEnabled) return;
            UnlocksRelease.Open(ui);
            selectedUnlockable = null;
            ClearFooter(GetFooter(ui));
            RefreshItems();
            Utils.RunNextFrame(() =>
            {
                if (ui != null && ui.isActiveAndEnabled)
                {
                    UnlocksOther.Install(ui);
                    RefreshItems();
                }
            });
        }

        internal static UnlocksFooter GetFooter(UnlocksUi ui)
        {
            return Cache.GetComponent<UnlocksFooter>(Cache.FindChild(ui.transform, "Footer"));
        }

        internal static void ClearFooter(UnlocksFooter footer)
        {
            if (footer == null) return;
            SetFooterWidth(footer, true);
            footer.lastSelected = null;
            footer.SetEmpty();
        }

        public static void RefreshFooter()
        {
            if (!MenuVisibility.IsUnlocksVisible()) return;
            var windows = Cache.FindObjects<UnlocksUi>();
            if (windows.Length == 0) return;
            HintCache.EnsureHintsFetched();
            for (int i = 0; i < windows.Length; i++)
            {
                if (windows[i] == null || !windows[i].isActiveAndEnabled) continue;
                if (UnlocksOther.RefreshFooter(windows[i]) || selectedUnlockable == null) continue;
                var unlocksFooterComponent = GetFooter(windows[i]);
                if (unlocksFooterComponent == null) continue;
                RefreshFooter(unlocksFooterComponent);
            }
        }

        private static void RefreshFooter(UnlocksFooter unlocksFooterComponent)
        {
            bool unlockableUnlocked = Save.IsUnlocked(selectedUnlockable);
            var unlockableHintName = Utils.GetHintNameFromUnlockable(selectedUnlockable);
            var displayName = selectedUnlockable.localizedName?.GetLocalizedString() ?? selectedUnlockable.GetInternalName();
            var unlockableName = displayName;
            if (!string.IsNullOrEmpty(unlockableHintName))
                unlockableName += $" <color={Utils.TextColors.TextColor}>({unlockableHintName})</color>";

            Utils.SetTextAndDisableLocalization(unlocksFooterComponent.t_unlockName.transform, unlockableName);
            var source = HintCache.GetUnlockDescriptionText(unlockableHintName, unlockableUnlocked);
            SetFooterDescription(unlocksFooterComponent, FooterDescription(source));
            var character = selectedUnlockable.TryCast<CharacterData>();
            if (character != null && unlocksFooterComponent.lastSelected?.unlockable == character)
                unlocksFooterComponent.unlockContainer.icon.enabled = true;
            var completion = character == null ? null : CharacterCompletion.For(character.GetInternalName());
            if (completion != null)
            {
                SetFinishButton(unlocksFooterComponent, displayName, completion);
                return;
            }
            var canHint = !unlockableUnlocked && !string.IsNullOrEmpty(unlockableHintName) && !HintCache.HasHint(unlockableHintName);
            SetHintButton(unlocksFooterComponent, canHint, unlockableHintName, unlocksFooterComponent.lastSelected?.gameObject);
        }

        private static void SetFooterWidth(UnlocksFooter footer, bool reserveButton)
        {
            var content = footer.t_unlockName.transform.parent.GetComponent<RectTransform>();
            var buy = footer.buyContainer.GetComponent<RectTransform>();
            var right = buy.anchoredPosition.x - (reserveButton ? buy.rect.width + 20 : 0);
            content.offsetMax = new Vector2(right, content.offsetMax.y);
        }

        static void SetFooterButton(UnlocksFooter footer, bool showButton, bool interactable = true, string progress = null)
        {
            var show = showButton || progress != null;
            SetFooterWidth(footer, show);
            footer.t_buyPrice.margin = Vector4.zero;
            footer.buyButton.GetComponent<Button>().interactable = interactable;
            footer.buyContainer.SetActive(show);
            footer.buyButton.gameObject.SetActive(showButton);
            footer.t_buyPrice.gameObject.SetActive(show);
            if (progress == null) return;
            footer.t_buyPrice.margin = showButton
                ? new Vector4(0, progress.Contains('\n') ? -24f : 0f, 0, -6f)
                : new Vector4(0, -24f, 0, -24f);
            Utils.SetTextAndDisableLocalization(footer.t_buyPrice.transform, $"<size=75%>{progress}</size>");
        }

        static void SetFinishButton(UnlocksFooter footer, string name, CharacterCompletion completion)
        {
            if (RoomRules.AutomaticRelease)
            {
                var status = completion.CanFinish ? "Finishing..." : $"Auto-finish\n{completion.Progress}";
                SetFooterButton(footer, false, false, status);
                return;
            }
            SetFooterButton(footer, true, completion.CanFinish, completion.Progress);
            var selected = selectedUnlockable;
            var green = new Color(0.25f, 0.8f, 0.42f, 1f);
            Utils.SetCustomButton(footer.buyButton.gameObject, "FinishCharacter", "Finish", completion.CanFinish ? green : Color.gray, () =>
            {
                if (!completion.CanFinish || RoomRules.AutomaticRelease || !MenuVisibility.IsUnlocksVisible() || selected != selectedUnlockable) return;
                Utils.ShowChoiceWindow($"Finish {name}?",
                    $"This will complete all remaining character quests and chests for {name}.",
                    "Finish", green, () =>
                    {
                        if (MenuVisibility.IsUnlocksVisible() && selected == selectedUnlockable)
                            completion.Finish();
                    }, "Cancel", Color.gray, null);
            });
        }

        internal static void SetHintButton(UnlocksFooter footer, bool canHint, string itemName, GameObject card)
        {
            var show = canHint && (Network.RoomConnected || OfflineQueue.HasRoom());
            SetFooterButton(footer, show);
            if (!show) return;

            MenuButtons.ConfigureHint(footer.buyButton.gameObject, footer.t_buyPrice.transform, itemName, card);
        }
    }

    [HarmonyPatch(typeof(UnlocksUi), "OnEnable")]
    internal static class UnlocksUiOnEnablePatch
    {
        public static void Postfix(UnlocksUi __instance)
        {
            Cache.InvalidateObjects<UnlocksUi>();
            UnlocksTab.Opened(__instance);
        }
    }

    [HarmonyPatch(typeof(MainMenu), "GoToUnlocks")]
    internal static class MainMenuGoToUnlocksPatch
    {
        public static bool Prefix()
        {
            UnlocksTab.selectedUnlockable = null;
            return true;
        }
        public static void Postfix()
        {
            UnlocksTab.Initialize();
            foreach (var ui in Cache.FindObjects<UnlocksUi>())
                UnlocksTab.Opened(ui);
        }
    }

    [HarmonyPatch(typeof(UnlocksFooter), "OnUnlockSelected")]
    internal static class UnlocksFooterOnUnlockSelectedPatch
    {
        public static bool Prefix(UnlocksFooter __instance)
        {
            return __instance.isActiveAndEnabled;
        }

        public static void Postfix(UnlockContainer container)
        {
            UnlocksTab.Select(container);
        }
    }

    [HarmonyPatch(typeof(UnlocksFooter), "OnUnlockClicked")]
    internal static class UnlocksFooterOnUnlockClickedPatch
    {
        public static bool Prefix(UnlocksFooter __instance)
        {
            return __instance.isActiveAndEnabled;
        }

        public static void Postfix(UnlockContainer container)
        {
            UnlocksTab.Select(container);
        }
    }

    [HarmonyPatch(typeof(UnlocksExtraInformation), "SetInfoWeapon")]
    internal static class WeaponStatPanelPatch
    {
        public static void Prefix(UnlocksExtraInformation __instance, WeaponData weaponData)
        {
            _ = __instance.dummyInventory;
            var upgrades = weaponData.upgradeData;
            if (upgrades == null)
                return;
            var mods = upgrades.upgradeModifiers;
            if (mods != null)
                _ = mods.Count;
        }
    }

    [HarmonyPatch(typeof(UnlocksUi), "Refresh")]
    internal static class UnlocksUiRefreshPatch
    {
        public static bool Prefix(UnlocksUi __instance) => !UnlocksOther.IsShowing(__instance);

        public static void Postfix()
        {
            UnlocksTab.RefreshItems();
        }
    }

    [HarmonyPatch(typeof(UnlocksFooter), "OnTabChanged")]
    internal static class UnlocksFooterOnTabChangedPatch
    {
        public static bool Prefix(int index)
        {
            UnlocksTab.selectedUnlockable = null;
            return true;
        }
        public static void Postfix(int index)
        {
            UnlocksTab.RefreshItems();
        }
    }

    [HarmonyPatch(typeof(UnlockContainer), "OnSelect")]
    internal static class UnlockContainerOnSelectPatch
    {
        public static bool Prefix(UnlockContainer __instance)
        {
            if (UnlocksOther.SelectCard(__instance)) return false;
            if (__instance.unlockable != null)
                UnlocksTab.selectedUnlockable = __instance.unlockable;
            return true;
        }
        public static void Postfix(UnlockContainer __instance)
        {
            UnlocksTab.Select(__instance);
        }
    }

    [HarmonyPatch(typeof(UnlockContainer), "Set")]
    internal static class UnlockContainerSetPatch
    {
        public static void Postfix(UnlockContainer __instance)
        {
            UnlocksTab.RefreshItem(__instance);
        }
    }
}
