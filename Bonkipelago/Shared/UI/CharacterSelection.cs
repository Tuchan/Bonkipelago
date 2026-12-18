#if MELONLOADER
using Il2Cpp;
using Il2CppTMPro;
using Il2CppAssets.Scripts.Saves___Serialization.Progression.Achievements;
#else
using TMPro;
using Assets.Scripts.Saves___Serialization.Progression.Achievements;
#endif
using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;

namespace Bonkipelago.UI
{
    internal static class CharacterSelection
    {
        private static float _lastSetupTime = -999f;
        static string _selectedCharacterInternalName = "";

        internal static string SelectedCharacterInternalName
        {
            get => _selectedCharacterInternalName;
            set => _selectedCharacterInternalName = value ?? "";
        }

        internal static GameObject SelectedCharacterGameObject { get; set; }

        internal static void ApplyRoster(CharacterMenu menu)
        {
            var buttons = menu.characterButtons;
            var grid = menu.characterGridParent;
            if (buttons == null || grid == null)
                return;

            var visible = new List<MyButtonCharacter>();
            for (int i = 0; i < grid.childCount; i++)
            {
                var button = grid.GetChild(i).GetComponent<MyButtonCharacter>();
                if (button == null || button.characterData == null)
                    continue;
                var enabled = CharacterRoster.Includes(button.characterData.GetInternalName());
                if (button.gameObject.activeSelf != enabled)
                    button.gameObject.SetActive(enabled);
                if (enabled)
                    visible.Add(button);
            }
            if (visible.Count == 0)
                return;

            buttons.Clear();
            foreach (var button in visible)
                buttons.Add(button);
            menu.SetupButtonNavigation();
            if (menu.startBtn == null || !menu.startBtn.gameObject.activeSelf)
                menu.startBtn = visible[0];
            if (menu.savedBtn != null && !menu.savedBtn.gameObject.activeSelf)
                menu.savedBtn = null;
            if (menu.selectedButton != null && !menu.selectedButton.gameObject.activeSelf)
            {
                menu.selectedButton = null;
                SelectedCharacterGameObject = null;
                SelectedCharacterInternalName = "";
            }
            if (!CharacterRoster.Includes(CharacterMenu.selectedCharacter.ToString()))
                CharacterMenu.selectedCharacter = visible[0].characterData.eCharacter;
        }

        public static void Refresh()
        {
            if (Time.time - _lastSetupTime < 0.05f)
                return;
            _lastSetupTime = Time.time;

            if (!MenuVisibility.IsCharacterVisible()) return;

            var characterSelection = Cache.GetGameObject("UI/Tabs/Character/W_Character/WindowLayers/Content/ScrollRect/CharacterGrid");
            if (characterSelection == null) return;

            HintCache.EnsureHintsFetched();
            ApplyCharacterGridHintIcons(characterSelection);

            var hatButton = Cache.GetGameObject("UI/Tabs/Character/W_Character/W_Stats (1)/W_Hats/B_Hat");
            if (hatButton == null) return;

            var hatButtonScript = Cache.GetComponent<Button>(hatButton);
            hatButtonScript.onClick.AddListener(new Action(() =>
            {
                RefreshHats();
            }));

            // UI/Tabs/Character/W_Character/W_Stats (1)/Content/Footer/

            // Right side
            var rightSide = Cache.GetGameObject("UI/Tabs/Character/W_Character/W_Stats (1)");
            if (rightSide == null) return;

            var footer = Cache.GetChild(rightSide, "Content/Footer");
            var purchaseButton = Cache.GetChild(footer, "B_Purchase");
            if (purchaseButton != null && Cache.GetChildWithoutError(footer, "B_Hint") == null)
            {
                var hintButton = Cache.CacheGameObject(UnityEngine.Object.Instantiate(purchaseButton.gameObject, footer.transform));
                Utils.SetCustomButton(hintButton, "Hint", "Hint", new Color(1f, 0.2f, 1f, 0.8f), () =>
                {
                    var itemName = ItemNames.Character(SelectedCharacterInternalName);
                    var currentPoints = Network.session?.RoomState.HintPoints ?? 0;
                    var currentCost = RoomRules.HintCost;
                    if (currentCost > 0 && currentPoints < currentCost)
                    {
                        Utils.ShowPopup("Not enough points", hintButton.transform.position);
                        return;
                    }
                    Network.SendChat($"!hint {itemName}");
                    Utils.RunLater(() =>
                    {
                        RefreshCharacterGridHintIcons();
                        RefreshSelectedCharacter();
                    });
                });
            }

            EnsureFooterUnlockMessage(footer);

            RefreshSelectedCharacter();
        }

        internal static void RefreshCharacterGridHintIcons()
        {
            if (!MenuVisibility.IsCharacterVisible()) return;
            var characterSelection = Cache.GetGameObject("UI/Tabs/Character/W_Character/WindowLayers/Content/ScrollRect/CharacterGrid");
            if (characterSelection == null)
                return;
            HintCache.EnsureHintsFetched();
            ApplyCharacterGridHintIcons(characterSelection);
        }

        private static void ApplyCharacterGridHintIcons(GameObject characterSelection)
        {
            if (!MenuVisibility.IsCharacterVisible()) return;
            for (int i = 0; i < characterSelection.transform.childCount; i++)
            {
                var characterPrefab = characterSelection.transform.GetChild(i).gameObject;
                if (!characterPrefab.activeSelf || characterPrefab.name == "UnlockContainer") continue; //skip the random leftover

                var internalName = "";
                var myButtonCharacter = Cache.GetComponent<MyButtonCharacter>(characterPrefab);
                if (myButtonCharacter != null && myButtonCharacter.characterData != null)
                    internalName = myButtonCharacter.characterData.GetInternalName();

                var isUnlocked = Save.IsCharacterUnlocked(internalName);
                UnavailableOverlay.EnsureUnavailableOverlay(characterPrefab, !isUnlocked, 0.6f);

                var hintIcon = Cache.GetChildWithoutError(characterPrefab, "I_Hint");
                if (hintIcon == null)
                {
                    var star = Cache.GetChildWithoutError(characterPrefab, "Star");
                    if (star != null)
                    {
                        hintIcon = Cache.CacheGameObject(UnityEngine.Object.Instantiate(star.gameObject, characterPrefab.transform));
                        hintIcon.name = "I_Hint";
                        var rawImage = Cache.GetComponent<RawImage>(hintIcon);
                        rawImage.texture = Items.LogoSmallOutlineColorTexture;
                        rawImage.color = new Color(1f, 1f, 1f, 1f);
                        rawImage.rectTransform.sizeDelta = new Vector2(45, 45);
                    }
                }

                if (hintIcon != null)
                {
                    hintIcon.transform.SetAsLastSibling();
                    hintIcon.gameObject.SetActive(
                        !isUnlocked
                        && HintCache.HasHint(ItemNames.Character(internalName)));
                }
            }
        }

        private static void EnsureFooterUnlockMessage(GameObject footer)
        {
            if (Cache.GetChildWithoutError(footer, "T_UnlockMessage") != null)
                return;

            var textSource = Cache.GetGameObject("UI/Tabs/Character/W_Character/W_Stats (1)/Content/Content/T_Description")
                ?? Cache.GetChildWithoutError(footer, "B_Hint/T_Text")
                ?? Cache.GetChildWithoutError(footer, "B_Purchase/T_Text");
            if (textSource == null)
                return;

            var messageGo = Cache.CacheGameObject(UnityEngine.Object.Instantiate(textSource.gameObject, footer.transform));
            messageGo.name = "T_UnlockMessage";
            messageGo.SetActive(false);
            messageGo.transform.SetAsLastSibling();

            var tmp = Cache.GetComponent<TextMeshProUGUI>(messageGo) ?? messageGo.GetComponentInChildren<TextMeshProUGUI>();
            if (tmp != null)
            {
                tmp.fontStyle = FontStyles.Normal;
                tmp.color = new Color(0.533f, 0.533f, 0.533f, 1f);
                tmp.alignment = TextAlignmentOptions.Center;
            }

            Utils.SetTextAndDisableLocalization(messageGo.transform, "You need to unlock this first!");
        }

        internal static void SetFooterUnlockMessageActive(bool active)
        {
            var messageGo = Cache.GetGameObject("UI/Tabs/Character/W_Character/W_Stats (1)/Content/Footer/T_UnlockMessage");
            if (messageGo != null)
                messageGo.SetActive(active);
        }

        internal static void SetHintButtonActive(bool active)
        {
            var hintButton = Cache.GetGameObject("UI/Tabs/Character/W_Character/W_Stats (1)/Content/Footer/B_Hint");
            if (hintButton == null) return;
            hintButton.SetActive(active);
            if (!active)
                Utils.UnselectElement();
        }

        internal static void RefreshStarterWeapon()
        {
            if (!MenuVisibility.IsCharacterVisible()) return;
            if (SelectedCharacterGameObject == null)
                return;
            var btn = Cache.GetComponent<MyButtonCharacter>(SelectedCharacterGameObject);
            if (btn != null)
                StartingWeapons.Show(btn);
        }

        internal static void RefreshSelectedCharacter()
        {
            if (!MenuVisibility.IsCharacterVisible()) return;
            if (string.IsNullOrEmpty(SelectedCharacterInternalName))
                return;

            var skins = Cache.GetGameObject("UI/Tabs/Character/W_Character/W_Stats (1)/Content/Content/Skins (1)/Skins (1)");
            if (skins != null)
            {
                for (int i = 0; i < skins.transform.childCount; i++)
                {
                    var child = skins.transform.GetChild(i).gameObject;
                    var container = Cache.GetComponent<SkinContainer>(child);
                    if (container?.skin != null)
                        Cache.GetChild(child, "Locked")?.gameObject.SetActive(!Save.IsSkinUnlocked(container.skin.name));
                }
            }

            var descGo = Cache.GetGameObject("UI/Tabs/Character/W_Character/W_Stats (1)/Content/Content/T_Description");
            if (descGo == null)
                return;

            var internalName = SelectedCharacterInternalName;
            if (Save.IsCharacterUnlocked(internalName))
            {
                SetFooterUnlockMessageActive(false);
                return;
            }

            var apItemName = ItemNames.Character(internalName);
            var hintText = HintCache.GetHintText(apItemName);
            Utils.SetTextAndDisableLocalization(descGo.transform, hintText);

            var hintIcon = Cache.GetChild(SelectedCharacterGameObject, "I_Hint");
            if (hintIcon != null)
            {
                var show = HintCache.HasHint(apItemName) && !Save.IsCharacterUnlocked(internalName);
                hintIcon.transform.SetAsLastSibling();
                hintIcon.gameObject.SetActive(show);
            }

            SetHintButtonActive(!HintCache.HasHint(apItemName));
            SetFooterUnlockMessageActive(HintCache.HasHint(apItemName));
        }

        public static void RefreshHats()
        {
            if (!MenuVisibility.IsCharacterVisible()) return;
            var hatSelection = Cache.GetGameObject("UI/Tabs/Character/W_Character/W_Stats (1)/W_HatsSelection/WindowLayers/Content");
            if (hatSelection == null) return;

            for (int i = 0; i < hatSelection.transform.childCount; i++)
            {
                if (i == 0) continue; //no hat

                var hatButton = hatSelection.transform.GetChild(i).gameObject;
                var hatButtonScript = Cache.GetComponent<MyButtonHat>(hatButton);
                if (hatButtonScript?.hatData == null)
                    continue;

                var hatId = hatButtonScript.hatData.eHat.ToString();
                var isUnlocked = ModHats.IsAlwaysUnlocked(hatButtonScript.hatData) || Save.IsHatUnlocked(hatId);

                var uiButton = Cache.GetComponent<Button>(hatButton);
                if (uiButton != null)
                    uiButton.interactable = isUnlocked;

                var lockTexture = UnavailableOverlay.TryGetMapLockTexture();
                if (lockTexture == null)
                    continue;

                var overlayGo = Cache.GetChildWithoutError(hatButton, "UnavailableOverlay");
                if (overlayGo == null)
                    overlayGo = UnavailableOverlay.CreateUnavailableOverlayChild(hatButton);

                overlayGo.SetActive(!isUnlocked);

                GameObject existingLock = Cache.GetChildWithoutError(overlayGo, "Lock");
                if (existingLock == null)
                {
                    var rootLockTf = Cache.FindChild(hatButton.transform, "Lock");
                    if (rootLockTf != null && rootLockTf.parent == hatButton.transform)
                    {
                        rootLockTf.SetParent(overlayGo.transform, false);
                        rootLockTf.localPosition = Vector3.zero;
                        rootLockTf.localScale = new Vector3(0.4f, 0.4f, 0.4f);
                        existingLock = rootLockTf.gameObject;
                    }
                }

                if (existingLock != null)
                {
                    var existingRaw = Cache.GetComponent<RawImage>(existingLock);
                    if (existingRaw != null)
                        existingRaw.texture = lockTexture;
                    continue;
                }

                UnavailableOverlay.EnsureUnavailableOverlay(hatButton, !isUnlocked, 0.4f);
            }
        }
        // private static bool TryHintLocationForSkin(string skinInternalName, out string line)
        // {
        //     line = null;
        //     var apItemName = ItemNames.Skin(skinInternalName);
        //     var login = Network.currentLogin;
        //     if (login == null)
        //         return false;

        //     var session = Network.session;
        //     var hints = session.Hints.GetHints(login.Slot, login.Team);
        //     if (hints == null)
        //         return false;

        //     foreach (var h in hints)
        //     {
        //         if (h.ReceivingPlayer != login.Slot)
        //             continue;
        //         var hintedItemName = session.Items.GetItemName(h.ItemId);
        //         if (hintedItemName != apItemName)
        //             continue;

        //         var finderInfo = session.Players.GetPlayerInfo(h.FindingPlayer);
        //         var finderGame = finderInfo?.Game;
        //         var locName = finderGame != null
        //             ? session.Locations.GetLocationNameFromId(h.LocationId, finderGame)
        //             : session.Locations.GetLocationNameFromId(h.LocationId);
        //         if (string.IsNullOrEmpty(locName))
        //             continue;

        //         var who = session.Players.GetPlayerAlias(h.FindingPlayer)
        //             ?? session.Players.GetPlayerName(h.FindingPlayer)
        //             ?? "?";
        //         line = $"{who}: {locName}";
        //         return true;
        //     }

        //     return false;
        // }
        // public static string ResolveSkinText(string skinInternalName)
        // {
        //     if (string.IsNullOrEmpty(skinInternalName))
        //         return "";

        //     if (Save.IsSkinUnlocked(skinInternalName))
        //         return skinInternalName;

        //     if (Network.session != null && TryHintLocationForSkin(skinInternalName, out var hintLine))
        //         return hintLine;

        //     return "???";
        // }
    }

    [HarmonyPatch]
    internal static class DestroyedCharacterListenerPatch
    {
        static IEnumerable<MethodBase> TargetMethods()
        {
            yield return AccessTools.Method(typeof(CharacterMenu), "OnSelectCharacter");
            yield return AccessTools.Method(typeof(CharacterMenu), "OnConfirmCharacter");
            yield return AccessTools.Method(typeof(CharacterDisplay), "OnCharacterSelected", new[] { typeof(MyButtonCharacter) });
            yield return AccessTools.Method(typeof(HatSelection), "OnSelectCharacter");
            yield return AccessTools.Method(typeof(CharacterInfoUI), "OnCharacterSelected");
        }

        public static bool Prefix(UnityEngine.Object __instance)
        {
            return __instance != null;
        }
    }

    [HarmonyPatch(typeof(CharacterMenu), "TryInit")]
    internal static class CharacterMenuInitPatch
    {
        public static void Postfix(CharacterMenu __instance)
        {
            CharacterSelection.ApplyRoster(__instance);
        }
    }

    [HarmonyPatch(typeof(CharacterMenu), "OnEnable")]
    internal static class CharacterMenuEnablePatch
    {
        public static void Prefix(CharacterMenu __instance)
        {
            CharacterSelection.ApplyRoster(__instance);
        }
    }

    [HarmonyPatch(typeof(CharacterMenu), "OnConfirmCharacter")]
    internal static class CharacterMenuConfirmPatch
    {
        public static bool Prefix(MyButtonCharacter __0)
        {
            return __0 != null && __0.characterData != null && CharacterRoster.Includes(__0.characterData.GetInternalName());
        }
    }

    [HarmonyPatch(typeof(MainMenu), "GoToCharacterSelection")]
    internal static class MainMenuGoToCharacterSelectionPatch
    {
        public static void Postfix()
        {
            CharacterSelection.Refresh();
        }
    }

    [HarmonyPatch(typeof(CharacterInfoUI), "OnCharacterSelected")]
    internal static class CharacterInfoUIOnCharacterSelectedPatch
    {
        public static void Postfix(MyButtonCharacter btn)
        {
            var internalName = btn.characterData.GetInternalName();
            CharacterSelection.SelectedCharacterInternalName = internalName;
            CharacterSelection.SelectedCharacterGameObject = btn.gameObject;
            StartingWeapons.Show(btn);
            CharacterSelection.RefreshCharacterGridHintIcons();
            CharacterSelection.RefreshSelectedCharacter();
            var confirmButton = Cache.GetGameObject("UI/Tabs/Character/W_Character/W_Stats (1)/Content/Footer/B_Confirm");
            var hintButton = Cache.GetGameObject("UI/Tabs/Character/W_Character/W_Stats (1)/Content/Footer/B_Hint");

            if (confirmButton == null || hintButton == null) return;

            bool unlocked = Save.IsCharacterUnlocked(internalName);
            var apItemName = ItemNames.Character(internalName);
            confirmButton.SetActive(unlocked);
            CharacterSelection.SetHintButtonActive(!unlocked && !HintCache.HasHint(apItemName));
            CharacterSelection.SetFooterUnlockMessageActive(!unlocked && HintCache.HasHint(apItemName));
        }
    }

    [HarmonyPatch(typeof(SkinContainer), "TooltipHoverEnter")]
    internal static class SkinContainerTooltipHoverEnterPatch
    {
        public static bool Prefix(SkinContainer __instance)
        {
            return false;
        }
        // public static void Postfix(SkinContainer __instance)
        // {
        //     if (__instance?.skin == null)
        //         return;
        //     Tooltip.SetTip(CharacterSelection.ResolveSkinText(__instance.skin.name));
        // }
    }

    [HarmonyPatch(typeof(UnlockableBase), nameof(UnlockableBase.GetName))]
    internal static class HatDisplayNamePatch
    {
        public static bool Prefix(UnlockableBase __instance, ref string __result)
        {
            var hat = __instance?.TryCast<HatData>();
            if (ModHats.TryGetDisplayName(hat, out var name))
            {
                __result = name;
                return false;
            }
            if (hat == null || hat.eHat.ToString() != "Pot")
                return true;
            __result = "Head Pot";
            return false;
        }
    }
}
