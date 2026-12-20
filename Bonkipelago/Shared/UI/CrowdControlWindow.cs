#if MELONLOADER
using Il2Cpp;
using Il2CppTMPro;
#else
using TMPro;
#endif
using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Bonkipelago.UI
{
    internal static class CrowdControlWindow
    {
        static GameObject _settingsWindow;
        static GameObject _window;
        static GameObject _launcher;
        static Button _connect;
        static Button _disconnect;
        static TextMeshProUGUI _connectLabel;
        static TextMeshProUGUI _status;
        static GameObject _modeRow;
        static GameObject _modeOverlay;
        static TextMeshProUGUI _modeDisabledText;
        static int _modeIndex = -1;
        static bool? _modeAvailable;
        static GameObject _toggle;
        static GameObject _toggleOverlay;
        static TextMeshProUGUI _toggleDisabledText;
        static bool? _toggleAllowed;
        static bool? _toggleConnected;

        internal static void TrackToggle(GameObject row)
        {
            _toggle = row;
            var setting = row == null ? null : row.GetComponent<EnumSetting>();
            _toggleOverlay = setting == null ? null : setting.disabledOverlay;
            _toggleDisabledText = setting == null ? null : setting.t_disabledText;
            _toggleAllowed = null;
            _toggleConnected = null;
            RefreshToggle();
        }

        static void RefreshToggle()
        {
            var connected = Network.RoomConnected;
            var allowed = RoomRules.CanUseCrowdControl();
            if (_toggle == null || (_toggleAllowed == allowed && _toggleConnected == connected)) return;
            var controls = Cache.FindChild(_toggle.transform, "Content/Right/InteractSetting");
            if (controls == null) return;
            var status = controls.Find("Center/StatusText");
            if (status == null) return;
            if (!allowed && TwitchAuth.Current.Enabled)
                TwitchAuth.SetEnabled(false);
            var text = TwitchAuth.Current.Enabled ? "On" : "Off";
            Utils.SetTextAndDisableLocalization(status, text + "\n<size=45%>" +
                (TwitchAuth.Current.Enabled
                    ? "<sprite name=\"CircleHollow\">  <sprite name=\"CircleFilled\">"
                    : "<sprite name=\"CircleFilled\">  <sprite name=\"CircleHollow\">"));
            controls.Find("B_Left").GetComponent<Button>().interactable = allowed;
            controls.Find("B_Right").GetComponent<Button>().interactable = allowed;
            var tooltip = !connected
                ? "Connect to an Archipelago server before using Crowd Control."
                : allowed ? "Let Twitch viewers vote on three choices. Each vote includes one to three traps, even those disabled in the seed."
                : "This option has not been enabled by your host. The host needs to enter 'bonkcc approve " + Network.playerName + "' in the server console.";
            var label = Cache.GetChild(_toggle, "Content/Left");
            if (label != null) SettingsTab.AddHitboxToolTip(label, tooltip);
            if (_toggleOverlay != null)
            {
                if (_toggleDisabledText != null)
                    Utils.SetTextAndDisableLocalization(_toggleDisabledText.transform, connected ? "Needs approval" : "Not connected");
                SettingsTab.AddHitboxToolTip(_toggleOverlay, tooltip);
                _toggleOverlay.SetActive(!allowed);
            }
            _toggleAllowed = allowed;
            _toggleConnected = connected;
        }

        internal static void Open(GameObject settingsWindow)
        {
            if (_window != null && _settingsWindow != settingsWindow)
            {
                UnityEngine.Object.Destroy(_window);
                _window = null;
            }
            _settingsWindow = settingsWindow;
            if (_window == null && !Create()) return;
            _launcher = EventSystem.current?.currentSelectedGameObject;
            _window.transform.SetAsLastSibling();
            var mouseUi = Cache.GetGameObjectWithoutError("AlwaysManagers/AlwaysUI/Canvas/MouseUI");
            if (mouseUi != null) mouseUi.transform.SetAsLastSibling();
            _window.SetActive(true);
            Tick();
            var action = _disconnect.gameObject.activeSelf ? _disconnect : _connect;
            if (action.interactable) Utils.SelectElement(action.gameObject);
        }

        internal static void Close()
        {
            if (_window == null || !_window.activeSelf) return;
            _window.SetActive(false);
            RestoreLauncher();
        }

        internal static void Tick()
        {
            RefreshToggle();
            if (_window == null || !_window.activeInHierarchy) return;
            var status = TwitchAuth.Status;
            if (TwitchAuth.Ready && !TwitchAuth.Current.ChatVoting && !string.IsNullOrEmpty(TwitchPolls.Status))
                status += "\n" + TwitchPolls.Status;
            SetText(_status, status);
            if (TwitchAuth.Ready && TwitchAuth.Current.ChatVoting && !TwitchAuth.ChatAllowed)
                SetText(_status, "Reconnect Twitch to allow reading and sending chat messages.");
            else if (TwitchAuth.Ready && TwitchAuth.Current.ChatVoting && !string.IsNullOrEmpty(TwitchChatVote.Status))
                SetText(_status, TwitchChatVote.Status);
            var canUseConnection = TwitchAuth.Ready && (!TwitchAuth.Current.ChatVoting || TwitchAuth.ChatAllowed);
            _connect.gameObject.SetActive(!canUseConnection);
            _disconnect.gameObject.SetActive(canUseConnection);
            _connect.interactable = !TwitchAuth.Busy || TwitchAuth.IsAwaitingAuthorization();
            SetText(_connectLabel, TwitchAuth.IsAwaitingAuthorization() ? "Open Twitch" : "Connect Twitch");

            var available = TwitchAuth.Ready && TwitchAuth.PollsAllowed;
            var index = !available || TwitchAuth.Current.ChatVoting ? 0 : 1;
            if (_modeRow == null || (index == _modeIndex && available == _modeAvailable)) return;
            var modeStatus = Cache.FindChild(_modeRow.transform, "Content/Right/InteractSetting/Center/StatusText");
            if (modeStatus == null) return;
            var text = index == 0
                ? "Chat voting\n<size=45%><sprite name=\"CircleFilled\">  <sprite name=\"CircleHollow\">"
                : "Twitch polls\n<size=45%><sprite name=\"CircleHollow\">  <sprite name=\"CircleFilled\">";
            Utils.SetTextAndDisableLocalization(modeStatus, text);
            var controls = Cache.FindChild(_modeRow.transform, "Content/Right/InteractSetting");
            if (controls != null)
            {
                var left = controls.Find("B_Left")?.GetComponent<Button>();
                var right = controls.Find("B_Right")?.GetComponent<Button>();
                if (left != null) left.interactable = available;
                if (right != null) right.interactable = available;
            }
            if (_modeOverlay != null)
            {
                if (_modeDisabledText != null)
                    Utils.SetTextAndDisableLocalization(_modeDisabledText.transform, "Chat voting");
                _modeOverlay.SetActive(!available);
            }
            _modeIndex = index;
            _modeAvailable = available;
        }

        static bool Create()
        {
            var canvas = Cache.GetGameObject("AlwaysManagers/AlwaysUI/Canvas");
            var prefab = canvas == null ? null : Cache.GetChild(canvas, "W_Languages");
            if (prefab == null) return false;

            var root = UnityEngine.Object.Instantiate(prefab, canvas.transform);
            root.name = "W_CrowdControl";
            root.SetActive(false);
            var language = root.GetComponent<LanguageWindow>();
            if (language != null) UnityEngine.Object.Destroy(language);
            var frame = Cache.GetChild(root, "Window");
            var content = Cache.GetChild(frame, "WindowLayers/Content");
            var back = Cache.GetChild(frame, "Header/Header/B_Back")?.GetComponent<Button>();
            if (content == null || back == null)
            {
                UnityEngine.Object.Destroy(root);
                return false;
            }

            frame.GetComponent<RectTransform>().sizeDelta = new Vector2(860f, 570f);
            var title = Cache.GetChild(frame, "Header/Header/T_Title");
            if (title != null) Utils.SetTextAndDisableLocalization(title.transform, "Crowd Control");
            back.onClick.AddListener(new Action(RestoreLauncher));

            var scroll = Cache.GetChild(content, "ScrollRect");
            if (scroll != null)
            {
                scroll.SetActive(false);
                UnityEngine.Object.Destroy(scroll);
            }

            var body = Place(content.transform, "CrowdContent", 0, 1, 0, 0);
            body.anchorMin = Vector2.zero;
            body.anchorMax = Vector2.one;
            body.offsetMin = Vector2.zero;
            body.offsetMax = Vector2.zero;
            body.gameObject.AddComponent<Image>().color = new Color(0.13f, 0.17f, 0.16f);

            _status = Label(body, "T_TwitchStatus", "", 0.06f, 0.61f, 20, 48, 23, Color.white);
            _status.enableWordWrapping = true;
            _connect = ActionButton(body, "B_ConnectTwitch", "Connect Twitch", 0.64f, 0.94f, 20, new Color(0.33f, 0.22f, 0.55f), TwitchAuth.Connect);
            _connectLabel = _connect.GetComponentInChildren<TextMeshProUGUI>();
            _disconnect = ActionButton(body, "B_DisconnectTwitch", "Disconnect", 0.64f, 0.94f, 20, new Color(0.08f, 0.11f, 0.10f), TwitchAuth.Disconnect);

            var modeParent = Place(body, "VotingModeRow", 0.06f, 0.94f, 85, 50);
            const string modeTooltip = "Viewers vote in chat by sending 1, 2 or 3. Twitch polls require an Affiliate or Partner channel.";
            _modeRow = SettingsTab.CreateEnum(_settingsWindow, modeParent, "Voting mode", modeTooltip,
                new[] { "Chat voting", "Twitch polls" }, TwitchAuth.Current.ChatVoting ? 0 : 1,
                value => TwitchAuth.SetVotingMode(value == 0),
                () => TwitchAuth.Ready && TwitchAuth.PollsAllowed,
                () => TwitchAuth.Current.ChatVoting ? 0 : 1);
            FitRow(_modeRow);
            var modeSetting = _modeRow == null ? null : _modeRow.GetComponent<EnumSetting>();
            _modeOverlay = modeSetting == null ? null : modeSetting.disabledOverlay;
            _modeDisabledText = modeSetting == null ? null : modeSetting.t_disabledText;
            if (_modeOverlay != null) SettingsTab.AddHitboxToolTip(_modeOverlay, modeTooltip);
            _modeIndex = -1;
            _modeAvailable = null;
            var intervalParent = Place(body, "PollIntervalRow", 0.06f, 0.94f, 145, 50);
            FitRow(SettingsTab.CreateFloatSliderWithInput(_settingsWindow, intervalParent, "Poll interval (sec)",
                "Gameplay seconds between vote starts.", 30, 1800, true, TwitchAuth.Current.IntervalSeconds, 0,
                value => TwitchAuth.SetInterval((int)value), value => TwitchAuth.SetInterval((int)value)));
            var durationParent = Place(body, "PollDurationRow", 0.06f, 0.94f, 205, 50);
            FitRow(SettingsTab.CreateFloatSliderWithInput(_settingsWindow, durationParent, "Vote duration (sec)",
                "Real seconds viewers have to vote, including during pause.", 15, 1800, true, TwitchAuth.Current.PollSeconds, 0,
                value => TwitchAuth.SetPollDuration((int)value), value => TwitchAuth.SetPollDuration((int)value)));
            var opacityParent = Place(body, "VoteOpacityRow", 0.06f, 0.94f, 265, 50);
            FitRow(SettingsTab.CreateFloatSliderWithInput(_settingsWindow, opacityParent, "Background opacity",
                "Adjust the background behind chat votes and Twitch polls. Set to 0 for a transparent background.",
                0f, 1f, false, BonkipelagoSettings.VoteOpacity, 2,
                value => ChatVoteOverlay.SetBackgroundAlpha(value, false), value => ChatVoteOverlay.SetBackgroundAlpha(value, true)));
            var particlesParent = Place(body, "VoteParticlesRow", 0.06f, 0.94f, 325, 50);
            FitRow(SettingsTab.CreateEnum(_settingsWindow, particlesParent, "Vote particles",
                "Show sparks when a vote opens, a winner is chosen and the panel closes.",
                new[] { "Off", "On" }, BonkipelagoSettings.VoteParticles ? 1 : 0, value =>
                {
                    BonkipelagoSettings.SetVoteParticles(value == 1);
                    if (value == 0) VoteEffects.Clear();
                }));
            var layoutParent = Place(body, "VoteLayoutRow", 0.06f, 0.94f, 385, 50);
            FitRow(SettingsTab.CreateButton(_settingsWindow, layoutParent, "EditVoteLayout", "Edit Vote Layout", () =>
            {
                Close();
                LogWindow.BeginEdit(_settingsWindow, votes: true);
            }));
            _window = root;
            return true;
        }

        static void FitRow(GameObject row)
        {
            if (row == null) return;
            var rect = row.GetComponent<RectTransform>();
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            rect.localScale = Vector3.one;
        }

        static void RestoreLauncher()
        {
            if (_launcher != null && _launcher.activeInHierarchy)
                Utils.SelectElement(_launcher);
        }

        static Button ActionButton(RectTransform parent, string name, string text, float left, float right, float top, Color color, Action action)
        {
            var rect = Place(parent, name, left, right, top, 48);
            var image = rect.gameObject.AddComponent<Image>();
            image.color = color;
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.onClick.AddListener(action);
            var label = Label(rect, "Text", text, 0.05f, 0.95f, 0, 48, 23, Color.white);
            label.alignment = TextAlignmentOptions.Center;
            return button;
        }

        static TextMeshProUGUI Label(RectTransform parent, string name, string text, float left, float right, float top, float height, float size, Color color)
        {
            var rect = Place(parent, name, left, right, top, height);
            var label = rect.gameObject.AddComponent<TextMeshProUGUI>();
            label.text = text;
            label.fontSize = size;
            label.color = color;
            label.alignment = TextAlignmentOptions.MidlineLeft;
            label.enableWordWrapping = false;
            label.overflowMode = TextOverflowModes.Ellipsis;
            label.raycastTarget = false;
            label.richText = false;
            return label;
        }

        static void SetText(TextMeshProUGUI label, string value)
        {
            if (label.text != value) label.text = value;
        }

        static RectTransform Place(Transform parent, string name, float left, float right, float top, float height)
        {
            var child = new GameObject(name);
            child.transform.SetParent(parent, false);
            var rect = child.AddComponent<RectTransform>();
            rect.anchorMin = new Vector2(left, 1);
            rect.anchorMax = new Vector2(right, 1);
            rect.offsetMin = new Vector2(0, -top - height);
            rect.offsetMax = new Vector2(0, -top);
            return rect;
        }
    }
}