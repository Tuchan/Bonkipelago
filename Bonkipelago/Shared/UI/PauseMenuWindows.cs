#if MELONLOADER
using Il2Cpp;
using Il2CppTMPro;
#else
using TMPro;
#endif
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Events;
using UnityEngine.Localization.Components;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Bonkipelago.UI
{
    internal static class PauseMenuWindows
    {
        private static GameObject _root;
        private static GameObject _template;
        private static PauseUi _pause;
        private static float _nextRepair;
        private static bool _templateHasShop;
        private static Transform _tabs;
        private static GameObject _unlocks;
        private static GameObject _quests;
        private static GameObject _shop;
        private static GameObject _character;
        private const float ButtonHeight = 64f;

        public static void Capture()
        {
            if (_root != null) return;

            var menus = Cache.FindObjects<MainMenu>(true);
            if (menus.Length == 0) return;
            var menu = menus[0];
            if (menu.tabUnlocks == null || menu.quests == null) return;

            var tabs = menu.tabUnlocks.transform.parent;
            var quests = menu.quests;
            if (quests.name != "W_Quests2NEW")
            {
                var newer = Cache.FindChild(tabs, "W_Quests2NEW");
                if (newer != null)
                    quests = newer.gameObject;
            }
            var character = Cache.FindChild(tabs, "Character");
            if (character == null) return;

            _root = new GameObject("BonkipelagoPauseMenus");
            _root.AddComponent<RectTransform>();
            _root.transform.SetParent(null, false);
            UnityEngine.Object.DontDestroyOnLoad(_root);

            var tabsGo = new GameObject("Tabs");
            _tabs = tabsGo.AddComponent<RectTransform>();
            _tabs.SetParent(_root.transform, false);

            _unlocks = UnityEngine.Object.Instantiate(menu.tabUnlocks, _tabs, false);
            _unlocks.name = "W_Unlocks";
            _quests = UnityEngine.Object.Instantiate(quests, _tabs, false);
            _quests.name = "W_Quests2NEW";
            var shop = Cache.FindChild(tabs, "W_Shop");
            if (shop != null)
            {
                _shop = UnityEngine.Object.Instantiate(shop.gameObject, _tabs, false);
                _shop.name = "W_Shop";
            }
            _character = UnityEngine.Object.Instantiate(character.gameObject, _tabs, false);
            _character.name = "Character";

            _unlocks.SetActive(false);
            _quests.SetActive(false);
            if (_shop != null)
                _shop.SetActive(false);
            _character.SetActive(false);
            KeepLockTexture(tabs);
            Stretch(_root.GetComponent<RectTransform>());
            Stretch(_tabs.GetComponent<RectTransform>());
            _root.SetActive(false);
            _templateHasShop = _shop != null;
            _template = UnityEngine.Object.Instantiate(_root);
            _template.name = "BonkipelagoPauseMenuTemplate";
            UnityEngine.Object.DontDestroyOnLoad(_template);
            Cache.ClearReferences();
            Log.Msg("Captured unlocks, quests, and shop windows for the pause menu");
        }

        private static bool RestoreWindows()
        {
            if (IsWindowsAlive())
                return true;
            if (_template == null) return false;
            if (_root != null) UnityEngine.Object.Destroy(_root);
            _root = UnityEngine.Object.Instantiate(_template);
            _root.name = "BonkipelagoPauseMenus";
            UnityEngine.Object.DontDestroyOnLoad(_root);
            _tabs = _root.transform.Find("Tabs");
            _unlocks = _tabs.Find("W_Unlocks").gameObject;
            _quests = _tabs.Find("W_Quests2NEW").gameObject;
            _shop = _tabs.Find("W_Shop")?.gameObject;
            _character = _tabs.Find("Character").gameObject;
            Cache.ClearReferences();
            return true;
        }

        public static void Tick()
        {
            if (Time.unscaledTime < _nextRepair) return;
            _nextRepair = Time.unscaledTime + 0.25f;
            var scene = SceneManager.GetActiveScene().name;
            if (scene != "GeneratedMap" && scene != "FinalBossMap") return;
            if (_pause == null || !_pause.isActiveAndEnabled)
            {
                _pause = null;
                foreach (var candidate in Cache.FindObjects<PauseUi>(true))
                    if (candidate != null && candidate.isActiveAndEnabled)
                    {
                        _pause = candidate;
                        break;
                    }
            }
            if (_pause == null || _pause.main == null || !_pause.main.activeInHierarchy) return;
            RefreshRestartButton();
            var buttons = Cache.FindChild(_pause.main.transform, "Pause and Buttons/Buttons");
            if (buttons == null) return;
            CollapseHeader(buttons);
            if (!IsWindowsAlive() || _root.transform.parent != _pause.transform
                || buttons.Find("B_Unlocks") == null || buttons.Find("B_Quests") == null
                || (_shop != null && buttons.Find("B_Shop") == null))
                Ensure(_pause);
        }

        public static void Prepare()
        {
            var pauses = Cache.FindObjects<PauseUi>(true);
            if (pauses.Length == 0) return;
            Ensure(pauses[0]);
        }

        public static void Ensure(PauseUi pause)
        {
            if (pause == null || pause.main == null || !RestoreWindows()) return;
            _pause = pause;
            var buttons = Cache.FindChild(pause.main.transform, "Pause and Buttons/Buttons");
            if (buttons == null || Cache.FindChild(buttons, "B_Map") == null) return;

            Attach(pause);
            EnsureButton(buttons, "B_Unlocks", "Unlocks", _unlocks, pause, "B_Map");
            EnsureButton(buttons, "B_Quests", "Quests", _quests, pause, "B_Unlocks");
            if (_shop != null)
                EnsureButton(buttons, "B_Shop", "Shop", _shop, pause, "B_Quests");
            var force = Cache.FindChild(buttons, "B_ForceDrop");
            if (force != null)
                UnityEngine.Object.Destroy(force.gameObject);
            Refit(buttons);
            RefreshRestartButton();
        }

        static int _restartId;
        static bool _asReconnect;
        static Color _restartColor;
        static Color _restartHover;
        static string _restartLabel = "Restart";
        static Button.ButtonClickedEvent _restartClicks;
        static LocalizeStringEvent _restartLocalize;
        static bool _restartLocalizeWasOn;
        static readonly Color ReconnectRed = new Color(0.8862745f, 0.29386157f, 0.23921566f, 1f);

        public static void RefreshRestartButton()
        {
            if (_pause == null || _pause.main == null) return;
            var buttons = Cache.FindChild(_pause.main.transform, "Pause and Buttons/Buttons");
            if (buttons == null) return;
            var restart = Cache.FindChild(buttons, "B_Restart");
            if (restart == null) return;

            var go = restart.gameObject;
            var id = go.GetInstanceID();
            if (id != _restartId)
            {
                _restartId = id;
                _asReconnect = false;
                var normal = go.GetComponent<MyButtonNormal>();
                if (normal != null)
                {
                    _restartColor = normal.defaultColor;
                    _restartHover = normal.hoverColor;
                }
                var text = Cache.FindChild(restart, "T_Text");
                var label = text != null ? text.GetComponent<TextMeshProUGUI>() : null;
                if (label != null && !string.IsNullOrEmpty(label.text))
                    _restartLabel = label.text;
                _restartLocalize = text != null
                    ? text.GetComponent<LocalizeStringEvent>() ?? text.GetComponentInParent<LocalizeStringEvent>()
                    : null;
                _restartLocalizeWasOn = _restartLocalize != null && _restartLocalize.enabled;
                _restartClicks = go.GetComponent<Button>().onClick;
            }

            var want = Network.currentLogin == null;
            var button = go.GetComponent<Button>();
            var look = go.GetComponent<MyButtonNormal>();
            var textTransform = Cache.FindChild(restart, "T_Text");
            if (want)
            {
                if (want == _asReconnect) return;
                _asReconnect = true;
                if (look != null)
                    PaintReconnect(look);
                if (textTransform != null)
                    Utils.SetTextAndDisableLocalization(textTransform, "Reconnect");
                Resize(go.transform);
                WatchPress(go);
                button.onClick = new Button.ButtonClickedEvent();
                button.onClick.AddListener((UnityAction)(() =>
                {
                    if (look != null)
                        look.PlaySfx();
                    Network.Reconnect();
                }));
                return;
            }

            if (want == _asReconnect) return;
            _asReconnect = false;

            if (look != null)
            {
                look.defaultColor = _restartColor;
                look.hoverColor = _restartHover;
                look.SetColor(_restartColor);
            }
            if (textTransform != null)
                Utils.SetTextAndDisableLocalization(textTransform, _restartLabel);
            if (_restartLocalize != null)
                _restartLocalize.enabled = _restartLocalizeWasOn;
            if (_restartClicks != null)
                button.onClick = _restartClicks;
            var press = go.GetComponent<EventTrigger>();
            if (press != null)
                UnityEngine.Object.Destroy(press);
            Resize(go.transform);
        }

        static void WatchPress(GameObject go)
        {
            var trigger = go.GetComponent<EventTrigger>();
            if (trigger == null)
                trigger = go.AddComponent<EventTrigger>();
            trigger.triggers.Clear();

            var down = new EventTrigger.Entry();
            down.eventID = EventTriggerType.PointerDown;
            down.callback.AddListener((UnityAction<BaseEventData>)(_ =>
            {
                var look = go.GetComponent<MyButtonNormal>();
                if (look != null)
                    PaintReconnectPressed(look);
            }));
            trigger.triggers.Add(down);

            var up = new EventTrigger.Entry();
            up.eventID = EventTriggerType.PointerUp;
            up.callback.AddListener((UnityAction<BaseEventData>)(_ =>
            {
                var look = go.GetComponent<MyButtonNormal>();
                if (look != null)
                    PaintReconnect(look);
            }));
            trigger.triggers.Add(up);
        }

        static void Resize(Transform button)
        {
            button.GetComponent<ResizeOnLocalization>().DelayedRefresh();
            Utils.RunNextFrame(() =>
            {
                if (button != null)
                    button.GetComponent<ResizeOnLocalization>().DelayedRefresh();
            });
        }

        internal static void PaintReconnect(MyButtonNormal button)
        {
            button.defaultColor = ReconnectRed;
            button.hoverColor = ReconnectRed;
            button.SetColor(ReconnectRed);
        }

        internal static void PaintReconnectPressed(MyButtonNormal button)
        {
            button.SetColor(new Color(ReconnectRed.r * 0.75f, ReconnectRed.g * 0.75f, ReconnectRed.b * 0.75f, 1f));
        }

        private static void Refit(Transform buttons)
        {
            FitButtons(buttons);
            Rebuild(buttons);
            FitButtons(buttons);
            Rebuild(buttons);
        }

        private static void Rebuild(Transform buttons)
        {
            LayoutRebuilder.ForceRebuildLayoutImmediate(buttons.GetComponent<RectTransform>());
            LayoutRebuilder.ForceRebuildLayoutImmediate(buttons.parent.GetComponent<RectTransform>());
        }

        public static void KeepButtonHeight(Transform button)
        {
            var rect = button.GetComponent<RectTransform>();
            var size = rect.sizeDelta;
            size.y = ButtonHeight;
            rect.sizeDelta = size;
            var layout = button.GetComponent<LayoutElement>();
            if (layout == null)
                layout = button.gameObject.AddComponent<LayoutElement>();
            layout.minHeight = ButtonHeight;
            layout.preferredHeight = ButtonHeight;
        }

        private static void CollapseHeader(Transform buttons)
        {
            var nameAndChallenge = Cache.FindChild(buttons.parent, "NameAndChallenge");
            var content = Cache.FindChild(nameAndChallenge, "Content").GetComponent<RectTransform>();
            var preferred = LayoutUtility.GetPreferredHeight(content);
            if (preferred <= 0f) return;
            var layout = nameAndChallenge.GetComponent<LayoutElement>();
            if (Mathf.Approximately(layout.minHeight, preferred)) return;
            layout.minHeight = preferred;
            Rebuild(buttons);
        }

        private static void FitButtons(Transform buttons)
        {
            var nameAndChallenge = Cache.FindChild(buttons.parent, "NameAndChallenge");
            var content = Cache.FindChild(nameAndChallenge, "Content").GetComponent<RectTransform>();
            var preferred = LayoutUtility.GetPreferredHeight(content);
            if (preferred > 0f)
                nameAndChallenge.GetComponent<LayoutElement>().minHeight = preferred;

            var group = buttons.GetComponent<VerticalLayoutGroup>();
            group.spacing = 10f;
            group.childControlHeight = true;
            for (int i = 0; i < buttons.childCount; i++)
            {
                var child = buttons.GetChild(i).GetComponent<RectTransform>();
                KeepButtonHeight(child);
            }
        }

        public static void Detach()
        {
            DeathDiagnostics.Write("pause windows detach starting");
            if (_root == null)
            {
                DeathDiagnostics.Write("pause windows detach skipped: no windows");
                return;
            }
            _root.SetActive(false);
            _root.transform.SetParent(null, false);
            UnityEngine.Object.DontDestroyOnLoad(_root);
            DeathDiagnostics.Write("pause windows detach finished");
        }

        public static void CloseIfOpen(PauseUi pause)
        {
            if (pause == null) return;
            var showing = pause.current == _unlocks || pause.current == _quests || pause.current == _shop;
            if (_unlocks != null)
                _unlocks.SetActive(false);
            if (_quests != null)
                _quests.SetActive(false);
            if (_shop != null)
                _shop.SetActive(false);
            if (_character != null)
                _character.SetActive(false);
            if (showing)
                pause.GoToMain();
        }

        private static void Attach(PauseUi pause)
        {
            _root.transform.SetParent(pause.transform, false);
            _root.transform.SetAsLastSibling();
            Stretch(_root.GetComponent<RectTransform>());
            Stretch(_tabs.GetComponent<RectTransform>());
            _root.SetActive(true);
            _unlocks.SetActive(false);
            _quests.SetActive(false);
            if (_shop != null)
                _shop.SetActive(false);
            _character.SetActive(false);
        }

        private static void EnsureButton(Transform buttons, string name, string label, GameObject window, PauseUi pause, string afterName)
        {
            var after = Cache.FindChild(buttons, afterName);
            var existing = Cache.FindChild(buttons, name);
            GameObject buttonGo;
            if (existing != null)
            {
                buttonGo = existing.gameObject;
            }
            else
            {
                buttonGo = UnityEngine.Object.Instantiate(Cache.FindChild(buttons, "B_Map").gameObject, buttons);
                buttonGo.name = name;
                Utils.SetTextAndDisableLocalization(Cache.FindChild(buttonGo.transform, "T_Text"), label);
            }

            buttonGo.transform.SetSiblingIndex(after.GetSiblingIndex() + 1);
            var button = buttonGo.GetComponent<Button>();
            button.onClick = new Button.ButtonClickedEvent();
            button.onClick.AddListener((UnityAction)(() =>
            {
                PlayClick(buttonGo);
                Open(pause, window);
            }));
        }

        private static void Open(PauseUi pause, GameObject window)
        {
            Attach(pause);
            if (window == _unlocks)
                UnlocksTab.selectedUnlockable = null;
            RewireBack(window, pause);
            pause.GoToWindow(window);
            if (window == _shop)
            {
                Cache.InvalidateObjects<ShopWindow>();
                var shopWindow = window.GetComponent<ShopWindow>();
                ShopScroll.Ensure(shopWindow);
                ShopTab.Refresh(shopWindow);
            }
            Network.MenuRefreshPending = true;
            RewireBack(window, pause);
            Utils.RunNextFrame(() => RewireBack(window, pause));
        }

        private static void RewireBack(GameObject window, PauseUi pause)
        {
            if (window == null || pause == null) return;
            var buttons = window.GetComponentsInChildren<Button>(true);
            for (int i = 0; i < buttons.Length; i++)
            {
                if (buttons[i].name != "B_Back") continue;
                var button = buttons[i];
                var back = button.gameObject;
                button.onClick = new Button.ButtonClickedEvent();
                button.onClick.AddListener((UnityAction)(() =>
                {
                    PlayClick(back);
                    pause.GoToMain();
                }));
            }
        }

        private static void PlayClick(GameObject buttonGo)
        {
            var normal = buttonGo.GetComponent<MyButtonNormal>();
            if (normal != null)
            {
                normal.PlaySfx();
                return;
            }
            var basic = buttonGo.GetComponent<MyButton>();
            if (basic != null)
                basic.PlaySfx();
        }

        private static void KeepLockTexture(Transform tabs)
        {
            var maps = Cache.FindChild(tabs, "MapNew2");
            if (maps == null)
                return;
            var lockTransform = Cache.FindChild(maps, "Maps And Stats/W_Maps/WindowLayers/Content/ScrollRect/Maps/MapEntry/MapDisplay/Locked/Lock");
            if (lockTransform == null)
                return;
            var image = lockTransform.GetComponent<RawImage>();
            if (image == null || image.texture == null)
                return;

            var keeper = new GameObject("LockTexture");
            keeper.transform.SetParent(_root.transform, false);
            var copy = keeper.AddComponent<RawImage>();
            copy.texture = image.texture;
            copy.raycastTarget = false;
            copy.enabled = false;
            UnavailableOverlay.KeepMapLock(image.texture);
        }

        private static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.localScale = Vector3.one;
            rect.localPosition = Vector3.zero;
        }

        private static bool IsWindowsAlive()
        {
            return _root != null && _tabs != null && _unlocks != null
                && _quests != null && _character != null && (!_templateHasShop || _shop != null);
        }

        public static bool IsUnlocksVisible()
        {
            return _unlocks != null && _unlocks.activeInHierarchy;
        }

        public static bool IsShopVisible()
        {
            return _shop != null && _shop.activeInHierarchy;
        }

        public static bool IsQuestsVisible()
        {
            return _quests != null && _quests.activeInHierarchy;
        }

        [HarmonyPatch(typeof(UnlocksExtraInformation), nameof(UnlocksExtraInformation.SetCharacterInformation))]
        private static class PauseCharacterPreviewPatch
        {
            public static void Finalizer(UnlocksExtraInformation __instance)
            {
                if (_unlocks == null || __instance == null || !__instance.transform.IsChildOf(_unlocks.transform))
                    return;

                var preview = __instance.dummyInventory;
                if (preview == null)
                    return;

                preview.Cleanup();
                __instance.dummyInventory = null;
            }
        }
    }

    [HarmonyPatch]
    internal static class PauseButtonResizePatch
    {
        static IEnumerable<MethodBase> TargetMethods()
        {
            yield return AccessTools.Method(typeof(ResizeOnLocalization), "OnEnable");
            yield return AccessTools.Method(typeof(ResizeOnLocalization), "Rebuild");
        }

        public static void Postfix(ResizeOnLocalization __instance)
        {
            var button = __instance.transform;
            var buttons = button.parent;
            if (buttons == null || buttons.name != "Buttons") return;
            if (buttons.parent == null || buttons.parent.name != "Pause and Buttons") return;
            PauseMenuWindows.KeepButtonHeight(button);
        }
    }

    [HarmonyPatch(typeof(PauseUi), nameof(PauseUi.Restart))]
    internal static class PauseRestartBecomesReconnect
    {
        public static bool Prefix()
        {
            if (Network.currentLogin != null)
                return true;
            Network.Reconnect();
            return false;
        }
    }

    [HarmonyPatch(typeof(PauseUi), "OnEnable")]
    internal static class PauseUiWindowsOnEnablePatch
    {
        public static void Postfix(PauseUi __instance)
        {
            PauseMenuWindows.Ensure(__instance);
        }
    }

    [HarmonyPatch(typeof(PauseUi), "Resume")]
    internal static class PauseUiWindowsResumePatch
    {
        public static void Prefix(PauseUi __instance)
        {
            PauseMenuWindows.CloseIfOpen(__instance);
        }
    }

    [HarmonyPatch(typeof(LoadingScreen), "LoadSceneAsync")]
    internal static class LoadingScreenDetachWindowsPatch
    {
        public static void Prefix()
        {
            PauseMenuWindows.Detach();
        }
    }

    [HarmonyPatch(typeof(MusicController), "OnSceneTransitionStart")]
    internal static class SceneTransitionDetachWindowsPatch
    {
        public static void Prefix()
        {
            PauseMenuWindows.Detach();
        }
    }
}