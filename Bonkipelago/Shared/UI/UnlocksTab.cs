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
using UnityEngine.EventSystems;
using UnityEngine.Events;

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

        private static void SetFooterDescription(UnlocksFooter footer, string text)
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
            UnavailableOverlay.EnsureUnavailableOverlay(child.gameObject, !isUnlocked, 0.6f);
            var backgroundTexture = Cache.GetChildWithoutError(child.gameObject, "BackgroundTexture (1)");
            if (backgroundTexture != null)
                backgroundTexture.gameObject.SetActive(isUnlocked);

            var hintIcon = Cache.GetChildWithoutError(child.gameObject, "I_Hint");
            if (hintIcon == null)
            {
                var alert = Cache.GetChildWithoutError(child.gameObject, "Alert (3)");
                if (alert != null)
                {
                    hintIcon = Cache.CacheGameObject(UnityEngine.Object.Instantiate(alert.gameObject, child.gameObject.transform));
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
            var hintName = Utils.GetHintNameFromUnlockable(unlockable);
            if (hintIcon != null)
                hintIcon.gameObject.SetActive(!isUnlocked && !string.IsNullOrEmpty(hintName) && HintCache.HasHint(hintName));
        }

        internal static void Opened(UnlocksUi ui)
        {
            UnlocksRelease.Open(ui);
            selectedUnlockable = null;
            var footerTransform = Cache.FindChild(ui.transform, "Footer");
            var footer = footerTransform != null ? footerTransform.GetComponent<UnlocksFooter>() : null;
            if (footer != null)
            {
                footer.lastSelected = null;
                footer.SetEmpty();
            }
            RefreshItems();
            Utils.RunNextFrame(() =>
            {
                if (ui != null && ui.isActiveAndEnabled)
                    RefreshItems();
            });
        }

        public static void RefreshFooter()
        {
            if (!MenuVisibility.IsUnlocksVisible()) return;
            if (selectedUnlockable == null) return;
            var windows = Cache.FindObjects<UnlocksUi>();
            if (windows.Length == 0) return;
            HintCache.EnsureHintsFetched();
            for (int i = 0; i < windows.Length; i++)
            {
                if (windows[i] == null || !windows[i].isActiveAndEnabled) continue;
                var footerTransform = Cache.FindChild(windows[i].transform, "Footer");
                if (footerTransform == null) continue;
                var unlocksFooterComponent = Cache.GetComponent<UnlocksFooter>(footerTransform);
                if (unlocksFooterComponent == null) continue;
                RefreshFooter(unlocksFooterComponent);
            }
        }

        private static void RefreshFooter(UnlocksFooter unlocksFooterComponent)
        {
            bool unlockableUnlocked = Save.IsUnlocked(selectedUnlockable);
            var unlockableHintName = Utils.GetHintNameFromUnlockable(selectedUnlockable);
            var unlockableName = (selectedUnlockable.localizedName?.GetLocalizedString() ?? selectedUnlockable.GetInternalName()) + $" <color={Utils.TextColors.TextColor}>({unlockableHintName})</color>";

            Utils.SetTextAndDisableLocalization(unlocksFooterComponent.t_unlockName.transform, unlockableName);
            SetFooterDescription(unlocksFooterComponent, FooterDescription(HintCache.GetUnlockDescriptionText(unlockableHintName, unlockableUnlocked)));
            var unlockableHintCost = RoomRules.HintCost;
            var unlockableHintPoints = Network.session?.RoomState.HintPoints ?? 0;
            var showUnlockableHintButton = !unlockableUnlocked && !HintCache.HasHint(unlockableHintName);
            Utils.SetCustomButton(unlocksFooterComponent.buyButton.gameObject, "Hint", "Hint", new Color(1f, 0.2f, 1f, 0.8f), () =>
            {
                var currentPoints = Network.session?.RoomState.HintPoints ?? 0;
                var currentCost = RoomRules.HintCost;
                if (currentCost > 0 && currentPoints < currentCost)
                {
                    Utils.ShowPopup("Not enough points", unlocksFooterComponent.buyButton.transform.position);
                    return;
                }
                var itemName = Utils.GetHintNameFromUnlockable(unlocksFooterComponent.lastSelected.unlockable);
                Network.SendChat($"!hint {itemName}");
                Utils.SelectElement(unlocksFooterComponent.lastSelected.gameObject);
            });
            unlocksFooterComponent.buyContainer.gameObject.SetActive(!unlockableUnlocked);
            unlocksFooterComponent.buyButton.gameObject.SetActive(showUnlockableHintButton);
            if (showUnlockableHintButton)
            {
                Utils.SetTextAndDisableLocalization(unlocksFooterComponent.t_buyPrice.transform, $"{unlockableHintPoints}/{unlockableHintCost} pts");
                unlocksFooterComponent.t_buyPrice.gameObject.SetActive(true);
            }
            else
            {
                unlocksFooterComponent.t_buyPrice.gameObject.SetActive(unlockableUnlocked);
            }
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
        public static bool Prefix(BaseEventData eventData)
        {
            var unlockableData = Cache.GetComponent<UnlockContainer>(eventData.selectedObject).unlockable;
            if (unlockableData != null)
                UnlocksTab.selectedUnlockable = unlockableData;
            return true;
        }
        public static void Postfix(BaseEventData eventData)
        {
            UnlocksTab.Select(Cache.GetComponent<UnlockContainer>(eventData.selectedObject));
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
