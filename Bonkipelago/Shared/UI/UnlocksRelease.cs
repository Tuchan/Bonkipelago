#if MELONLOADER
using Il2Cpp;
#endif
using Archipelago.MultiClient.Net;
using UnityEngine;
using UnityEngine.UI;

namespace Bonkipelago.UI
{
    internal static class UnlocksRelease
    {
        const float Gap = 14f;
        const float MinimumWidth = 120f;
        const float PreferredWidth = 194f;
        const float Height = 74f;
        static readonly Color ReleaseColor = new(1f, 0.61f, 0f, 1f);
        static readonly Color ReleaseSpentColor = new(0.28f, 0.28f, 0.28f, 1f);
        static readonly Color CollectColor = new(0.25f, 0.72f, 1f, 1f);
        static UnlocksUi _window;
        static RectTransform _panel;
        static RectTransform _canvas;
        static GameObject _releaseButton;
        static GameObject _collectButton;
        static ArchipelagoSession _lastReleaseSession;
        static ArchipelagoSession _lastCollectSession;
        static float _releaseAfter;
        static float _collectAfter;
        static bool _releaseClickable;
        static bool _releaseStateSet;

        public static void Open(UnlocksUi window)
        {
            if (window == _window || window == null || !window.isActiveAndEnabled)
                return;
            Hide(_releaseButton);
            Hide(_collectButton);
            _window = window;
            _panel = window.GetComponent<RectTransform>();
            _canvas = window.GetComponentInParent<Canvas>()?.rootCanvas?.GetComponent<RectTransform>();
            _releaseButton = window.transform.Find("B_Release")?.gameObject;
            _collectButton = window.transform.Find("B_Collect")?.gameObject;
            _releaseStateSet = false;
        }

        public static void Tick()
        {
            if (_lastReleaseSession != Network.session)
                _lastReleaseSession = null;
            if (_lastCollectSession != Network.session)
                _lastCollectSession = null;
            if (_window == null || !_window.isActiveAndEnabled || _panel == null || _canvas == null)
                return;

            var visible = MenuVisibility.IsUnlocksVisible();
            var releaseReady = visible && RoomRules.AllowsManualRelease;
            var showRelease = releaseReady || (visible && RoomRules.ReleaseSpent);
            var showCollect = visible && RoomRules.AllowsManualCollect;
            if (!showRelease)
                Hide(_releaseButton);
            if (!showCollect)
                Hide(_collectButton);
            if (!showRelease && !showCollect)
                return;

            var panel = _panel.rect;
            var canvas = _canvas.rect;
            var left = _panel.InverseTransformPoint(_canvas.TransformPoint(new Vector3(canvas.xMin, 0f, 0f))).x;
            var right = _panel.InverseTransformPoint(_canvas.TransformPoint(new Vector3(canvas.xMax, 0f, 0f))).x;
            var leftWidth = panel.xMin - left - 2 * Gap;
            var rightWidth = right - panel.xMax - 2 * Gap;
            var placeRight = rightWidth >= PreferredWidth || rightWidth >= leftWidth;
            var width = Mathf.Min(PreferredWidth, placeRight ? rightWidth : leftWidth);
            if (width < MinimumWidth)
            {
                Hide(_releaseButton);
                Hide(_collectButton);
                return;
            }

            if (showRelease && _releaseButton == null)
                _releaseButton = CreateButton(_window, "Release", ReleaseColor, () => ConfirmRelease(_window));
            if (showCollect && _collectButton == null)
                _collectButton = CreateButton(_window, "Collect", CollectColor, () => ConfirmCollect(_window));

            var shown = 0;
            if (showRelease && _releaseButton != null)
                shown++;
            if (showCollect && _collectButton != null)
                shown++;
            if (shown == 0)
                return;

            var span = shown * Height + (shown - 1) * Gap;
            var y = panel.center.y + span / 2f - Height / 2f;
            var x = (placeRight ? panel.xMax : panel.xMin) + (placeRight ? 1f : -1f) * (Gap + width / 2f);
            if (showRelease && _releaseButton != null)
            {
                Place(_releaseButton, width, x, y);
                SetReleaseClickable(releaseReady);
                y -= Height + Gap;
            }
            if (showCollect && _collectButton != null)
                Place(_collectButton, width, x, y);
        }

        static GameObject CreateButton(UnlocksUi window, string name, Color color, Action action)
        {
            var template = LogWindow.FindEditorButtonTemplate();
            if (template == null)
                return null;
            var button = UnityEngine.Object.Instantiate(template, window.transform, false);
            var rect = button.GetComponent<RectTransform>();
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            rect.localScale = Vector3.one;
            var layout = button.GetComponent<LayoutElement>();
            if (layout != null)
                layout.ignoreLayout = true;
            var resize = button.GetComponent<ResizeOnLocalization>();
            if (resize != null)
                resize.enabled = false;
            button.transform.Find("DisabledOverlay")?.gameObject.SetActive(false);
            var selectable = button.GetComponent<Button>();
            selectable.interactable = true;
            var navigation = selectable.navigation;
            navigation.mode = Navigation.Mode.Automatic;
            selectable.navigation = navigation;
            Utils.SetCustomButton(button, name, name, color, action);
            return button;
        }

        static void SetReleaseClickable(bool clickable)
        {
            if (_releaseButton == null || (_releaseStateSet && _releaseClickable == clickable))
                return;
            _releaseStateSet = true;
            _releaseClickable = clickable;
            var button = _releaseButton.GetComponent<Button>();
            var overlay = _releaseButton.transform.Find("DisabledOverlay")?.gameObject;
            if (overlay != null)
                overlay.SetActive(!clickable);
            button.enabled = clickable;
            button.interactable = clickable;
            if (clickable)
            {
                Utils.SetCustomButton(_releaseButton, "Release", "Release", ReleaseColor, () => ConfirmRelease(_window));
                return;
            }
            button.onClick = new Button.ButtonClickedEvent();
            var normal = _releaseButton.GetComponent<MyButtonNormal>();
            normal.defaultColor = ReleaseSpentColor;
            normal.hoverColor = ReleaseSpentColor;
            normal.SetColor(ReleaseSpentColor);
        }

        static void Place(GameObject button, float width, float x, float y)
        {
            var rect = button.GetComponent<RectTransform>();
            var size = new Vector2(width, Height);
            if (rect.sizeDelta != size)
                rect.sizeDelta = size;
            var position = new Vector3(x, y, 0f);
            if (rect.localPosition != position)
                rect.localPosition = position;
            if (!button.activeSelf)
                button.SetActive(true);
        }

        static void Hide(GameObject button)
        {
            if (button != null && button.activeSelf)
                button.SetActive(false);
        }

        static void ConfirmRelease(UnlocksUi window)
        {
            var session = Network.session;
            if (!CanRequest(window, session, RoomRules.AllowsManualRelease, _lastReleaseSession, _releaseAfter))
                return;

            Utils.ShowChoiceWindow("Release remaining items?",
                "Send the remaining items from your world to their recipients?",
                "Release", ReleaseColor, () =>
                {
                    if (!CanRequest(window, session, RoomRules.AllowsManualRelease, _lastReleaseSession, _releaseAfter))
                        return;
                    _lastReleaseSession = session;
                    _releaseAfter = Time.unscaledTime + 3f;
                    Network.SendChat("!release");
                }, "Cancel", Color.gray, null);
        }

        static void ConfirmCollect(UnlocksUi window)
        {
            var session = Network.session;
            if (!CanRequest(window, session, RoomRules.AllowsManualCollect, _lastCollectSession, _collectAfter))
                return;

            Utils.ShowChoiceWindow("Collect remaining items?",
                "Send yourself the remaining items meant for you from other worlds?",
                "Collect", CollectColor, () =>
                {
                    if (!CanRequest(window, session, RoomRules.AllowsManualCollect, _lastCollectSession, _collectAfter))
                        return;
                    _lastCollectSession = session;
                    _collectAfter = Time.unscaledTime + 3f;
                    Network.SendChat("!collect");
                }, "Cancel", Color.gray, null);
        }

        static bool CanRequest(UnlocksUi window, ArchipelagoSession session, bool allowed, ArchipelagoSession lastSession, float requestAfter)
        {
            return window != null && window == _window && window.isActiveAndEnabled
                && MenuVisibility.IsUnlocksVisible() && session == Network.session && allowed
                && (session != lastSession || Time.unscaledTime >= requestAfter);
        }
    }
}
