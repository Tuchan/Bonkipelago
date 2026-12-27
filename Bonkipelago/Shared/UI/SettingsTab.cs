#if MELONLOADER
using Il2Cpp;
using Il2CppTMPro;
using static Il2Cpp.Settings;
using Il2CppAssets.Scripts.Settings___Saves.SaveFiles;
#else
using TMPro;
using static global::Settings;
using Assets.Scripts.Settings___Saves.SaveFiles;
#endif
using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEngine.UI;
using HarmonyLib;
using UnityEngine.Events;

namespace Bonkipelago.UI
{
    internal static class SettingsTab
    {
        public static void SetupInMainMenu()
        {
            if (!Cache.IsGameObjectActive("UI/Tabs/W_Settings")) return;
            SetupBonkipelagoSettingsTab(Cache.GetGameObject("UI/Tabs/W_Settings"));
        }

        public static void SetupInGame()
        {
            if (!Cache.IsGameObjectActive("GameUI/PauseUI/W_Settings")) return;
            SetupBonkipelagoSettingsTab(Cache.GetGameObject("GameUI/PauseUI/W_Settings"));
        }

        public static void ApplyForcedGameSettings(SaveManager manager)
        {
            var game = manager.config.cfGameSettings;
            game.enable_silver_pots = 1;
            game.super_quick_resets = 0;
            game.upload_score_to_leaderboard = 0;
        }

        public static void LockForcedRows(Settings settings)
        {
            var rows = settings.settings;
            for (var i = 0; i < rows.Count; i++)
            {
                var row = rows[i];
                if (row != null)
                    LockForcedRow(row);
            }
        }

        public static bool IsForcedGameSetting(string settingName)
        {
            return settingName == "enable_silver_pots" || settingName == "super_quick_resets"
                || settingName == "upload_score_to_leaderboard";
        }

        public static void LockForcedRow(BetterSetting setting)
        {
            if (setting == null || _lockingRow)
                return;
            var name = setting._settingName;
            if (name == "enable_silver_pots")
                LockForcedRow(setting, 1, "This option has been forcefully set to On by Bonkipelago.");
            else if (name == "super_quick_resets" || name == "upload_score_to_leaderboard")
                LockForcedRow(setting, 0, "This option has been forcefully set to Off by Bonkipelago.");
        }

        static bool _lockingRow;

        private static void LockForcedRow(BetterSetting setting, int value, string tooltip)
        {
            _lockingRow = true;
            try
            {
                setting.value = value;
                setting.description = tooltip;
                var enumSetting = setting.TryCast<EnumSetting>();
                if (enumSetting != null)
                    enumSetting.ShowValue();
                setting.Disable("Locked");
                AddHitboxToolTip(setting.gameObject, tooltip);
                if (setting.disabledOverlay != null)
                {
                    EnsureToolTip(setting.disabledOverlay, tooltip);
                    AddHitboxToolTip(setting.disabledOverlay, tooltip);
                }
                if (setting.t_disabledText != null)
                    EnsureToolTip(setting.t_disabledText.gameObject, tooltip);
            }
            finally
            {
                _lockingRow = false;
            }
        }

        public static void PrepareInMainMenu()
        {
            var menu = Cache.FindObject<MainMenu>(true);
            if (menu != null) PrepareButton(menu.settings);
        }

        public static void PrepareInGame()
        {
            var pause = Cache.FindObject<PauseUi>(true);
            if (pause != null) PrepareButton(pause.options);
        }

        private static MyButtonTabs PrepareButton(GameObject window)
        {
            if (window == null) return null;
            var group = Cache.FindChild(window.transform, "WindowLayers/TabButtons/ButtonGroups");
            var existing = Cache.FindChild(group, "B_Archipelago");
            if (existing != null) return existing.GetComponent<MyButtonTabs>();

            var effects = Cache.FindChild(group, "B_Effects");
            if (effects == null) return null;
            var button = UnityEngine.Object.Instantiate(effects.gameObject, group, false);
            button.name = "B_Archipelago";
            var tab = button.GetComponent<MyButtonTabs>();
            tab.associatedContent = null;
            Utils.SetTextAndDisableLocalization(tab.text.transform, "Archipelago");

            var resize = button.GetComponent<ResizeOnLocalization>();
            resize.enabled = false;
            var host = group;
            while (host.parent != null && !host.gameObject.activeInHierarchy)
                host = host.parent;
            try
            {
                button.transform.SetParent(host, false);
                resize.DelayedRefresh();
                resize.textSizer.Refresh();
                resize.textSizer.Recalculate();
                LayoutRebuilder.ForceRebuildLayoutImmediate(button.GetComponent<RectTransform>());
            }
            finally
            {
                button.transform.SetParent(group, false);
            }
            return tab;
        }

        public static void SetupBonkipelagoSettingsTab(GameObject w_settings)
        {
            if (w_settings == null) return;

            ApplyForcedGameSettings(SaveManager.Instance);
            LockForcedRows(w_settings.GetComponent<Settings>());

            // Other stuff
            var syncProgressButton = Utils.FindAndCheckIfObjectExists(w_settings, "WindowLayers/Content/Settings/SettingsMask/Other/Other_Content/B_SyncProgress").GetComponent<UnityEngine.UI.Button>();
            if (syncProgressButton != null)
                syncProgressButton.enabled = false;

            var tab = PrepareButton(w_settings);
            if (tab == null) return;
            var group = tab.transform.parent;
            foreach (var sizer in group.GetComponentsInChildren<TextSizer>())
                sizer.Recalculate();
            LayoutRebuilder.ForceRebuildLayoutImmediate(group.GetComponent<RectTransform>());

            if (tab.associatedContent != null) return;
            var contentParent = Utils.FindAndCheckIfObjectExists(w_settings, "WindowLayers/Content/Settings/SettingsMask");
            var visuals = Utils.FindAndCheckIfObjectExists(contentParent, "Visuals");

            var apContent = UnityEngine.Object.Instantiate(visuals.gameObject, contentParent.transform);
            apContent.name = "Archipelago";
            apContent.SetActive(false);

            var sourceContent = Utils.FindAndCheckIfObjectExists(visuals, "Visual_Content");
            var targetContent = Utils.FindAndCheckIfObjectExists(apContent, "Visual_Content");

            tab.associatedContent = apContent;

            Utils.RunNextFrame(() =>
            {
                CreateSectionHeader(sourceContent, targetContent, "Archipelago");

                CreateButton(w_settings, targetContent, name: "Update", label: "Check for updates!", onClick: Update.CheckForUpdatesManually);

                CreateEnum(
                    w_settings,
                    targetContent,
                    label: "Beta Updates",
                    tooltip: "Opts in to beta versions. Off only offers stable releases.",
                    options: new string[] { "Off", "On" },
                    initialIndex: BonkipelagoSettings.BetaUpdatesEnabled ? 1 : 0,
                    onValueChanged: v =>
                    {
                        BonkipelagoSettings.SetBetaUpdatesEnabled(v == 1, true);
                        Update.RecheckForUpdates();
                    });

                CreateSectionHeader(sourceContent, targetContent, "UI");

                var savedAlpha = LogWindow.GetBackgroundAlpha();
                LogWindow.SetBackgroundAlpha(savedAlpha, true);

                CreateFloatSliderWithInput(
                    w_settings,
                    targetContent,
                    label: "Log Window Opacity",
                    tooltip: "Adjust the opacity of the Bonkipelago Log Window background.",
                    min: 0f,
                    max: 1f,
                    wholeNumbers: false,
                    initialValue: savedAlpha,
                    decimalPlaces: 2,
                    onValueChanged: v => LogWindow.SetBackgroundAlpha(v, false),
                    onInputCommit: v => LogWindow.SetBackgroundAlpha(v, true));

                CreateButton(w_settings, targetContent, name: "EditLogLayout", label: "Edit Log Layout", onClick: () => LogWindow.BeginEdit(w_settings));
                CreateButton(w_settings, targetContent, "EditLogColors", "Edit Log Colors", () => LogColorWindow.Open(w_settings));

                CreateEnum(
                    w_settings,
                    targetContent,
                    label: "Item Received/Sent Sound",
                    tooltip: "Turns the sound off and on. Helps if you're getting received/sent popups too often.",
                    options: new string[] { "Off", "On" },
                    initialIndex: BonkipelagoSettings.ItemPopupSoundEnabled ? 1 : 0,
                    onValueChanged: v => BonkipelagoSettings.SetItemPopupSoundEnabled(v == 1, true));

                CreateEnum(
                    w_settings,
                    targetContent,
                    label: "Item Popup Corner",
                    tooltip: "Which corner the item banner slides in from.",
                    options: new string[] { "Top Left", "Top Right", "Bottom Left", "Bottom Right" },
                    initialIndex: (int)BonkipelagoSettings.ItemPopupCorner,
                    onValueChanged: v => BonkipelagoSettings.SetItemPopupCorner((PopupCorner)v, true));

                CreateFloatSliderWithInput(
                    w_settings,
                    targetContent,
                    label: "Item Popup Fade",
                    tooltip: "Seconds the banner takes to slide in. Sliding out uses the same time.",
                    min: 0f,
                    max: 2f,
                    wholeNumbers: false,
                    initialValue: BonkipelagoSettings.ItemPopupFade,
                    decimalPlaces: 2,
                    onValueChanged: v => BonkipelagoSettings.SetItemPopupFade(v, false),
                    onInputCommit: v => BonkipelagoSettings.SetItemPopupFade(v, true));

                CreateFloatSliderWithInput(
                    w_settings,
                    targetContent,
                    label: "Item Popup Stay",
                    tooltip: "Seconds the banner stays on screen.",
                    min: 0f,
                    max: 10f,
                    wholeNumbers: false,
                    initialValue: BonkipelagoSettings.ItemPopupStay,
                    decimalPlaces: 2,
                    onValueChanged: v => BonkipelagoSettings.SetItemPopupStay(v, false),
                    onInputCommit: v => BonkipelagoSettings.SetItemPopupStay(v, true));

                CreateEnum(
                    w_settings,
                    targetContent,
                    label: "Item Descriptions",
                    tooltip: "Off replaces an unlock's description with who found it. On keeps the description and adds that line underneath.",
                    options: new string[] { "Off", "On" },
                    initialIndex: BonkipelagoSettings.ShowItemDescriptions ? 1 : 0,
                    onValueChanged: v =>
                    {
                        BonkipelagoSettings.SetShowItemDescriptions(v == 1, true);
                        UnlocksTab.RefreshFooter();
                    });

                CreateEnum(
                    w_settings,
                    targetContent,
                    label: "Shop Item Names",
                    tooltip: "Shows known item names under shop check icons.",
                    options: new string[] { "Off", "On" },
                    initialIndex: BonkipelagoSettings.ShowShopItemNames ? 1 : 0,
                    onValueChanged: v =>
                    {
                        BonkipelagoSettings.SetShowShopItemNames(v == 1);
                        ShopTab.RefreshOpen();
                    });

                CreateSectionHeader(sourceContent, targetContent, "Unlocks");

                CreateEnum(
                    w_settings,
                    targetContent,
                    label: "Show Skins in Unlocks",
                    tooltip: "Show skin status and request skin hints in the Unlocks menu. Off by default to save space.",
                    options: new string[] { "Off", "On" },
                    initialIndex: BonkipelagoSettings.ShowSkinsInUnlocks ? 1 : 0,
                    onValueChanged: v =>
                    {
                        BonkipelagoSettings.SetShowSkinsInUnlocks(v == 1);
                        UnlocksTab.RefreshItems();
                    });

                CreateSectionHeader(sourceContent, targetContent, "Streamer");

                CreateEnum(
                    w_settings,
                    targetContent,
                    label: "Streamer Mode",
                    tooltip: "Turns off sensitive data such as server ip, port and slot name.",
                    options: new string[] { "Off", "On" },
                    initialIndex: BonkipelagoSettings.StreamerModeEnabled ? 1 : 0,
                    onValueChanged: v =>
                    {
                        BonkipelagoSettings.SetStreamerModeEnabled(v == 1, true);
                        ArchipelagoWindow.RefreshStreamerFieldPrivacy();
                    });

                var crowdControl = CreateEnum(w_settings, targetContent, "Crowd Control",
                    "Let Twitch viewers vote on rewards and traps. Request host approval in Crowd Control Configuration.",
                    new[] { "Off", "On" }, TwitchAuth.Current.Enabled ? 1 : 0,
                    value => TwitchAuth.SetEnabled(value == 1), RoomRules.CanUseCrowdControl,
                    () => TwitchAuth.Current.Enabled ? 1 : 0);
                CrowdControlWindow.TrackToggle(crowdControl);

                CreateButton(w_settings, targetContent, "CrowdControl", "Crowd Control Configuration", () => CrowdControlWindow.Open(w_settings));

                CreateSectionHeader(sourceContent, targetContent, "Other");

                CreateEnum(
                    w_settings,
                    targetContent,
                    label: "Debug Logging",
                    tooltip: "Turns on extensive logging for debugging purposes. Turn on only if you're experiencing issues and trying to report them to the mod developer.",
                    options: new string[] { "Off", "On" },
                    initialIndex: BonkipelagoSettings.DebugLoggingEnabled ? 1 : 0,
                    onValueChanged: v => BonkipelagoSettings.SetDebugLoggingEnabled(v == 1, true));

                CreateEnum(
                    w_settings,
                    targetContent,
                    label: "Steam Achievements",
                    tooltip: "Block stops Steam achievements. Allow lets you earn them by meeting the game's normal requirements, without unlocking the reward that achievement gives.",
                    options: new string[] { "Block", "Allow" },
                    initialIndex: BonkipelagoSettings.AllowSteamAchievements ? 1 : 0,
                    onValueChanged: v => BonkipelagoSettings.SetAllowSteamAchievements(v == 1, true));

                CreateButton(w_settings, targetContent, name: "ExportLogs", label: "Export Logs", onClick: LogExport.Start);
            });
        }

        #region Helper methods

        internal static GameObject CreateButton(GameObject w_settings, Transform parent, string name, string label, Action onClick)
        {
            var buttonTemplate = Utils.FindAndCheckIfObjectExists(w_settings, "WindowLayers/Content/Settings/SettingsMask/Other/Other_Content/B_SyncProgress");
            var button = UnityEngine.Object.Instantiate(buttonTemplate.gameObject, parent);
            button.name = "B_" + name;
            var textPath = Cache.FindChild(button.transform, "Content/Left/Text (TMP)");
            if (textPath != null)
                Utils.SetTextAndDisableLocalization(textPath, label);
            var buttonComponent = Cache.GetComponent<Button>(button);
            if (buttonComponent != null)
            {
                buttonComponent.enabled = true;
                buttonComponent.onClick = new Button.ButtonClickedEvent();
                buttonComponent.onClick.AddListener(new Action(() =>
                {
                    Cache.GetComponent<MyButtonNormal>(button).PlaySfx();
                    onClick?.Invoke();
                }));
            }
            return button;
        }
        private static GameObject CreateSectionHeader(Transform sourceContent, Transform parent, string title)
        {
            var headerTemplate = Utils.FindAndCheckIfObjectExists(sourceContent, "=HEADER=(Clone)");
            var header = UnityEngine.Object.Instantiate(headerTemplate.gameObject, parent);
            header.name = "=HEADER=" + title;
            var textPath = Cache.FindChild(header.transform, "Content/Text (TMP)");
            if (textPath != null)
                Utils.SetTextAndDisableLocalization(textPath, title);
            return header;
        }

        internal static GameObject CreateFloatSliderWithInput(
            GameObject w_settings,
            Transform parent,
            string label,
            string tooltip,
            float min,
            float max,
            bool wholeNumbers,
            float initialValue,
            int decimalPlaces,
            Action<float> onValueChanged,
            Action<float> onInputCommit,
            Action<Slider, TMP_InputField> onCreated = null)
        {
            var settings = w_settings.GetComponent<Settings>();
            if (settings == null) return null;

            var sliderPrefab = settings.GetSettingPrefab(SettingType.Slider);
            var sliderRoot = UnityEngine.Object.Instantiate(sliderPrefab, parent);

            var labelTransform = Cache.FindChild(sliderRoot.transform, "Content/Left/Text (TMP)");
            if (labelTransform != null)
                Utils.SetTextAndDisableLocalization(labelTransform, label);

            if (!string.IsNullOrEmpty(tooltip))
            {
                var content = Cache.GetChild(sliderRoot, "Content/Left");
                AddHitboxToolTip(content, tooltip);
            }

            var sliderSetting = sliderRoot.GetComponent<SliderSetting>();
            if (sliderSetting != null)
                UnityEngine.Object.Destroy(sliderSetting);

            var sliderGo = Utils.FindAndCheckIfObjectExists(sliderRoot, "Content/Right/InteractSetting/Center/Slider");
            var slider = sliderGo.GetComponent<Slider>();
            var inputFieldObj = Cache.FindChild(sliderRoot.transform, "Content/Right/InteractSetting/InputField");
            var inputField = inputFieldObj?.GetComponent<TMP_InputField>() ?? inputFieldObj?.GetComponentInChildren<TMP_InputField>();

            var binding = new FloatSliderInputBinding(
                slider,
                inputField,
                min,
                max,
                wholeNumbers,
                decimalPlaces,
                Mathf.Clamp(initialValue, min, max),
                onValueChanged,
                onInputCommit);

            binding.Attach();
            onCreated?.Invoke(slider, inputField);
            return sliderRoot;
        }

        private sealed class FloatSliderInputBinding
        {
            private readonly Slider _slider;
            private readonly TMP_InputField _input;
            private readonly float _min;
            private readonly float _max;
            private readonly int _decimalPlaces;
            private readonly Action<float> _onValueChanged;
            private readonly Action<float> _onInputCommit;

            private Action<float> _sliderListener;
            private Action<float> _syncInputListener;
            private Action<string> _inputEndListener;

            public FloatSliderInputBinding(
                Slider slider,
                TMP_InputField input,
                float min,
                float max,
                bool wholeNumbers,
                int decimalPlaces,
                float initialValue,
                Action<float> onValueChanged,
                Action<float> onInputCommit)
            {
                _slider = slider;
                _input = input;
                _min = min;
                _max = max;
                _decimalPlaces = Math.Max(0, decimalPlaces);
                _onValueChanged = onValueChanged;
                _onInputCommit = onInputCommit;

                if (_slider != null)
                {
                    _slider.onValueChanged = new Slider.SliderEvent();
                    _slider.m_WholeNumbers = wholeNumbers;
                    _slider.minValue = min;
                    _slider.maxValue = max;
                    _slider.SetValueWithoutNotify(initialValue);
                }

                if (_input != null)
                {
                    _input.contentType = TMP_InputField.ContentType.DecimalNumber;
                    _input.SetTextWithoutNotify(FormatValue(initialValue));
                }
            }

            public void Attach()
            {
                if (_slider == null) return;

                _sliderListener = new Action<float>(OnSliderMoved);
                _slider.onValueChanged.AddListener(_sliderListener);

                if (_input != null)
                {
                    _syncInputListener = new Action<float>(SyncInputFromSlider);
                    _inputEndListener = new Action<string>(OnInputEndEdit);
                    _slider.onValueChanged.AddListener(_syncInputListener);
                    _input.onEndEdit.AddListener(_inputEndListener);
                }
            }

            private void OnSliderMoved(float value)
            {
                _onValueChanged?.Invoke(value);
            }

            private void SyncInputFromSlider(float value)
            {
                if (_input == null) return;
                _input.SetTextWithoutNotify(FormatValue(value));
            }

            private void OnInputEndEdit(string text)
            {
                if (_slider == null || _input == null) return;

                if (!float.TryParse(text?.Replace(",", ".").Trim(), System.Globalization.NumberStyles.Float,
                    System.Globalization.CultureInfo.InvariantCulture, out var value))
                {
                    _input.SetTextWithoutNotify(FormatValue(_slider.value));
                    return;
                }

                value = RoundAndClamp(value);
                _slider.SetValueWithoutNotify(value);
                _input.SetTextWithoutNotify(FormatValue(value));
                _onInputCommit?.Invoke(value);
            }

            private float RoundAndClamp(float value)
            {
                var v = (float)Math.Round(value, _decimalPlaces);
                return Mathf.Clamp(v, _min, _max);
            }

            private string FormatValue(float value)
            {
                var v = (float)Math.Round(value, _decimalPlaces);
                if (_decimalPlaces <= 0) return ((int)Math.Round(v)).ToString();
                return v.ToString("F" + _decimalPlaces);
            }
        }

        internal static GameObject CreateEnum(
            GameObject w_settings,
            Transform parent,
            string label,
            string tooltip,
            string[] options,
            int initialIndex,
            Action<int> onValueChanged,
            Func<bool> canChange = null,
            Func<int> currentValue = null)
        {
            if (options == null || options.Length == 0) return null;

            var settings = Cache.GetComponent<Settings>(w_settings);
            if (settings == null) return null;

            var start = Mathf.Clamp(initialIndex, 0, options.Length - 1);

            var enumPrefab = settings.GetSettingPrefab(SettingType.Enum);
            var root = UnityEngine.Object.Instantiate(enumPrefab, parent);

            var labelTransform = Cache.GetChild(root, "Content/Left/Text (TMP)");
            if (labelTransform != null)
                Utils.SetTextAndDisableLocalization(labelTransform.transform, label);

            if (!string.IsNullOrEmpty(tooltip))
            {
                var content = Cache.GetChild(root, "Content/Left");
                AddHitboxToolTip(content, tooltip);
            }

            var enumSetting = Cache.GetComponent<EnumSetting>(root);
            if (enumSetting != null)
                UnityEngine.Object.Destroy(enumSetting);

            var interact = Cache.GetChild(root, "Content/Right/InteractSetting");
            if (interact == null)
                return root;

            var leftGo = Cache.GetChild(interact, "B_Left")?.gameObject;
            var rightGo = Cache.GetChild(interact, "B_Right")?.gameObject;
            var statusGo = Cache.GetChild(interact, "Center/StatusText");

            var currentIdx = start;

            void RefreshStatus()
            {
                if (statusGo == null) return;
                var dotsLine = "<size=45%>";
                for (var i = 0; i < options.Length; i++)
                {
                    if (i > 0) dotsLine += "  ";
                    dotsLine += i == currentIdx
                        ? "<sprite name=\"CircleFilled\">"
                        : "<sprite name=\"CircleHollow\">";
                }
                var combined = options[currentIdx] + "\n" + dotsLine;
                Utils.SetTextAndDisableLocalization(statusGo.transform, combined);
            }

            RefreshStatus();

            void WireArrow(GameObject arrowGo, int delta)
            {
                if (arrowGo == null) return;
                var buttonComponent = Cache.GetComponent<Button>(arrowGo);
                if (buttonComponent == null) return;
                buttonComponent.enabled = true;
                buttonComponent.onClick = new Button.ButtonClickedEvent();
                buttonComponent.onClick.AddListener(new Action(() =>
                {
                    // Cache.GetComponent<MyButtonSetting>(root).PlaySfx();
                    if (canChange != null && !canChange()) return;
                    if (currentValue != null) currentIdx = Mathf.Clamp(currentValue(), 0, options.Length - 1);
                    currentIdx = (currentIdx + delta + options.Length) % options.Length;
                    RefreshStatus();
                    onValueChanged?.Invoke(currentIdx);
                }));
            }

            WireArrow(leftGo, -1);
            WireArrow(rightGo, 1);

            return root;
        }

        private static void EnsureToolTip(GameObject target, string tooltip)
        {
            var tip = Cache.GetOrAddComponent<ToolTipObject>(target);
            tip.text = tooltip;
            tip.hoverTimeForShow = 0.25f;
        }

        internal static void AddHitboxToolTip(GameObject content, string tooltip)
        {
            GameObject hitbox = null;
            for (var i = 0; i < content.transform.childCount; i++)
            {
                var child = content.transform.GetChild(i);
                if (child.name == "TooltipHitbox")
                {
                    hitbox = child.gameObject;
                    break;
                }
            }

            if (hitbox == null)
            {
                hitbox = new GameObject("TooltipHitbox");
                hitbox.transform.SetParent(content.transform, false);
                var rt = Cache.GetOrAddComponent<RectTransform>(hitbox);
                rt.anchorMin = Vector2.zero;
                rt.anchorMax = Vector2.one;
                rt.offsetMin = Vector2.zero;
                rt.offsetMax = Vector2.zero;
                var img = Cache.GetOrAddComponent<Image>(hitbox);
                img.color = new Color(1f, 1f, 1f, 0f);
                img.raycastTarget = true;
                var le = Cache.GetOrAddComponent<LayoutElement>(hitbox);
                le.ignoreLayout = true;
            }

            hitbox.transform.SetAsLastSibling();
            EnsureToolTip(hitbox, tooltip);
        }
        #endregion
    }

    [HarmonyPatch(typeof(PauseUi), "GoToOptions")]
    internal static class PauseUiGoToOptionsPatch
    {
        public static void Postfix()
        {
            SettingsTab.SetupInGame();
        }
    }

    [HarmonyPatch(typeof(MainMenu), "GoToSettings")]
    internal static class MainMenuGoToSettingsPatch
    {
        public static void Postfix()
        {
            SettingsTab.SetupInMainMenu();
        }
    }

    [HarmonyPatch]
    internal static class SaveManagerForceGameSettingsPatch
    {
        static IEnumerable<MethodBase> TargetMethods()
        {
            foreach (var method in AccessTools.GetDeclaredMethods(typeof(SaveManager)))
            {
                if (method.Name is "Load" or "LoadNoSave" or "NewSaveConfig")
                    yield return method;
            }
        }

        public static void Postfix(SaveManager __instance)
        {
            SettingsTab.ApplyForcedGameSettings(__instance);
        }
    }

    [HarmonyPatch(typeof(SaveManager), nameof(SaveManager.SaveConfig))]
    internal static class SaveManagerSaveConfigForceGameSettingsPatch
    {
        public static void Prefix(SaveManager __instance)
        {
            SettingsTab.ApplyForcedGameSettings(__instance);
        }
    }

    [HarmonyPatch]
    internal static class SettingsLockForcedPatch
    {
        static IEnumerable<MethodBase> TargetMethods()
        {
            yield return AccessTools.Method(typeof(Settings), nameof(Settings.CreateGenericSettings));
            yield return AccessTools.Method(typeof(Settings), nameof(Settings.RefreshSettings));
        }

        public static void Postfix(Settings __instance)
        {
            SettingsTab.ApplyForcedGameSettings(SaveManager.Instance);
            SettingsTab.LockForcedRows(__instance);
        }
    }

    [HarmonyPatch]
    internal static class BetterSettingLockForcedPatch
    {
        static IEnumerable<MethodBase> TargetMethods()
        {
            yield return AccessTools.Method(typeof(BetterSetting), nameof(BetterSetting.SetSetting));
            yield return AccessTools.Method(typeof(BetterSetting), nameof(BetterSetting.Enable));
        }

        public static void Postfix(BetterSetting __instance)
        {
            SettingsTab.LockForcedRow(__instance);
        }
    }

    [HarmonyPatch(typeof(EnumSetting), nameof(EnumSetting.UpdateValue))]
    internal static class EnumSettingBlockForcedUpdatePatch
    {
        public static bool Prefix(EnumSetting __instance)
        {
            return !SettingsTab.IsForcedGameSetting(__instance._settingName);
        }
    }
}