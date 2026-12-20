#if MELONLOADER
using Il2CppTMPro;
#else
using TMPro;
#endif
using System;
using UnityEngine;
using UnityEngine.UI;

namespace Bonkipelago.UI
{
    internal static class ChatVoteOverlay
    {
        const float DefaultWidth = 460f;
        const float DefaultHeight = 222f;
        static GameObject _root;
        static RectTransform _panel;
        static Image _background;
        static CanvasGroup _canvasGroup;
        static bool _editing;
        static Vector2 _lastSize;
        internal static RectTransform Objective { get; set; }
        static TextMeshProUGUI _heading;
        static TextMeshProUGUI _timer;
        static readonly TextMeshProUGUI[] Labels = new TextMeshProUGUI[3];
        static readonly int[] DisplayedVotes = new int[3];
        static readonly TextMeshProUGUI[] Counts = new TextMeshProUGUI[3];
        static readonly RectTransform[] Bars = new RectTransform[3];
        static readonly Image[] Fills = new Image[3];
        static float _hideAt;
        static bool _showingResult;
        static bool _twitchPoll;
        static float _tieStart;
        static int _tieSteps;
        static int _highlighted;
        static int[] _leaders;
        static int _winner;
        static bool _trapWinner;
        static string[] _titles;
        static Action<int> _onResult;
        internal static bool Visible { get; private set; }

        internal static void Show(string[] choices, float secondsRemaining, bool twitchPoll = false)
        {
            if (choices == null || choices.Length != 3 || !EnsureCreated()) return;
            Visible = true;
            _showingResult = false;
            _twitchPoll = twitchPoll;
            SetBallot(choices, twitchPoll ? "TWITCH POLL" : "CHAT VOTE");
            VoteEffects.Open(_panel);
            UpdateVote(new int[3], secondsRemaining);
        }

        static void SetBallot(string[] choices, string heading)
        {
            _root.SetActive(true);
            UpdateLayout();
            _heading.color = Color.white;
            _heading.text = heading;
            _titles = choices;
            for (var i = 0; i < 3; i++)
                SetChoiceLabel(i, "#BF94FF");
            Array.Fill(DisplayedVotes, -1);
        }

        internal static void SetEditing(bool editing)
        {
            if (_editing == editing) return;
            _editing = editing;
            if (Visible || _root == null) return;
            VoteEffects.Clear();
            if (editing) ShowLayoutSample();
            else
            {
                _canvasGroup.alpha = 0f;
                _root.SetActive(false);
            }
        }

        static void ShowLayoutSample()
        {
            SetBallot(new[]
            {
                "Enemy Swarm " + CrowdFeedback.Penalty("(40s)"),
                "Heal " + CrowdFeedback.BenefitLabel("35%", "Max HP", CrowdVotes.Estimate(49)),
                CrowdFeedback.Penalty("3x") + " Tornado Storm"
            }, "VOTE PREVIEW");
            _canvasGroup.alpha = 1f;
            _timer.text = "24s";
            ShowCounts(new[] { 8, 3, 5 });
        }

        internal static void UpdateVote(int[] votes, float secondsRemaining)
        {
            if (_root == null || !Visible || _showingResult) return;
            var seconds = Math.Max(0, (int)Math.Ceiling(secondsRemaining));
            _timer.text = seconds + "s";
            VoteEffects.UpdateTotal(ShowCounts(votes));
        }

        internal static void ShowResult(int[] votes, int[] leaders, int winner, bool isTrap, Action<int> onResult)
        {
            if (_root == null || !Visible)
            {
                onResult?.Invoke(winner);
                return;
            }
            _showingResult = true;
            VoteEffects.Clear();
            _timer.text = "";
            ShowCounts(votes);
            _winner = winner;
            _trapWinner = isTrap;
            _onResult = onResult;
            if (leaders.Length < 2)
            {
                Reveal();
                return;
            }
            _leaders = leaders;
            _tieStart = Time.unscaledTime;
            _heading.text = "TIEBREAKER!";
            _tieSteps = 12 + Array.IndexOf(leaders, winner);
            Highlight(leaders[0]);
            VoteEffects.Highlight(first: true);
        }

        static void Reveal()
        {
            _leaders = null;
            _hideAt = Time.unscaledTime + 5f;
            if (_root != null)
            {
                _heading.color = Color.white;
                _heading.text = _winner < 0 ? "NO VOTES" : _twitchPoll ? "POLL WINNER" : "CHAT CHOSE";
                Highlight(_winner, confirmed: true);
            }
            else Visible = false;
            var callback = _onResult;
            _onResult = null;
            callback?.Invoke(_winner);
            if (Visible && _winner >= 0) VoteEffects.Winner(_panel, Bars[_winner], Counts[_winner].color, _trapWinner);
        }

        internal static void Tick()
        {
            if (_leaders != null)
            {
                var progress = (Time.unscaledTime - _tieStart) / 2.4f;
                if (progress >= 1f || _root == null) Reveal();
                else
                {
                    var step = (int)(_tieSteps * progress * (2f - progress));
                    var leader = _leaders[step % _leaders.Length];
                    if (leader != _highlighted)
                    {
                        Highlight(leader);
                        VoteEffects.Highlight(first: false);
                    }
                }
            }
            else if (_showingResult && Time.unscaledTime >= _hideAt) Hide();
            if (_root == null || !_root.activeSelf) return;

            VoteEffects.Tick();
            var showing = Visible || _editing;
            var fade = BonkipelagoSettings.VoteParticles ? (showing ? 0.075f : 0.12f) : 0.25f;
            var alpha = Mathf.MoveTowards(_canvasGroup.alpha, showing ? 1f : 0f, Time.unscaledDeltaTime / fade);
            _canvasGroup.alpha = alpha;
            if (alpha == 0f && !showing && !VoteEffects.Active) _root.SetActive(false);
        }

        internal static void Hide()
        {
            if (!Visible) return;
            _showingResult = false;
            Visible = false;
            VoteEffects.Clear();
            _leaders = null;
            _onResult = null;
            if (_root == null) return;
            if (_editing) ShowLayoutSample();
            else VoteEffects.PanelBurst(_panel);
        }

        internal static void SetBackgroundAlpha(float value, bool saveImmediately)
        {
            BonkipelagoSettings.SetVoteOpacity(value, saveImmediately);
            if (_background != null) _background.color = new Color(0f, 0f, 0f, BonkipelagoSettings.VoteOpacity);
        }

        internal static void ResetPosition()
        {
            _panel.anchorMin = _panel.anchorMax = _panel.pivot = Vector2.up;
            _panel.sizeDelta = new Vector2(DefaultWidth, DefaultHeight);
            _panel.anchoredPosition = new Vector2(25f, -210f);
        }

        internal static float Scale(Vector2 size) => Mathf.Min(size.x / DefaultWidth, size.y / DefaultHeight);

        internal static void UpdateLayout()
        {
            if (_root == null || !_root.activeInHierarchy) return;
            var size = _panel.rect.size;
            if (size != _lastSize)
            {
                _lastSize = size;
                var scale = Scale(size);
                _heading.fontSize = 25f * scale;
                _timer.fontSize = 23f * scale;
                for (int i = 0; i < 3; i++)
                {
                    Labels[i].fontSizeMin = Counts[i].fontSizeMin = 12f * scale;
                    Labels[i].fontSizeMax = Counts[i].fontSizeMax = 21f * scale;
                }
            }
            if (!LogWindow.VoteFollowsObjective) return;
            if (Objective == null && LogWindow.IsInRun())
            {
                var inventory = Cache.GetGameObjectWithoutError("GameUI/GameUI/HUD/Top/Inventory");
                var target = inventory == null ? null : inventory.transform.Find("ObjectiveUi/Content/ObjectivePrefabUi(Clone)/Content");
                Objective = target == null ? null : target.GetComponent<RectTransform>();
            }
            if (Objective == null)
            {
                _panel.anchoredPosition = new Vector2(25f, -210f);
                return;
            }
            var parent = _root.transform.parent?.GetComponent<RectTransform>();
            if (parent == null) return;
            var targetCanvas = Objective.GetComponentInParent<Canvas>();
            var overlayCanvas = parent.GetComponentInParent<Canvas>();
            var targetCamera = targetCanvas == null || targetCanvas.renderMode == RenderMode.ScreenSpaceOverlay
                ? null : targetCanvas.worldCamera;
            var overlayCamera = overlayCanvas == null || overlayCanvas.renderMode == RenderMode.ScreenSpaceOverlay
                ? null : overlayCanvas.worldCamera;
            var bounds = Objective.rect;
            var corner = Objective.TransformPoint(new Vector3(bounds.xMin, bounds.yMax, 0f));
            var screen = RectTransformUtility.WorldToScreenPoint(targetCamera, corner);
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, screen, overlayCamera, out var local))
                _root.transform.localPosition = new Vector3(local.x, local.y, 0f);
        }

        static int ShowCounts(int[] votes)
        {
            Highlight(-1);
            var total = votes[0] + votes[1] + votes[2];
            if (votes[0] == DisplayedVotes[0] && votes[1] == DisplayedVotes[1] && votes[2] == DisplayedVotes[2])
                return total;
            for (var i = 0; i < 3; i++)
            {
                var share = total > 0 ? (double)votes[i] / total : 0d;
                var percent = (int)Math.Round(share * 100d, MidpointRounding.AwayFromZero);
                Counts[i].text = $"{votes[i]} ({percent}%)";
                DisplayedVotes[i] = votes[i];
                Bars[i].anchorMax = new Vector2((float)share, 1f);
            }
            return total;
        }

        static void SetChoiceLabel(int index, string numberColor)
        {
            Labels[index].text = CrowdFeedback.Tint((index + 1) + ".", numberColor) + " " + _titles[index];
        }

        static void Highlight(int index, bool confirmed = false)
        {
            _highlighted = index;
            if (confirmed && index >= 0)
                SetChoiceLabel(index, "#FFD14D");
            var gold = new Color(1f, 0.82f, 0.3f);
            for (var i = 0; i < 3; i++)
            {
                Counts[i].color = confirmed && i == index ? gold : Color.white;
                Fills[i].color = i == index ? gold : new Color(0.55f, 0.36f, 0.85f, 0.95f);
            }
        }

        internal static bool EnsureCreated()
        {
            if (_root != null) return true;
            var canvas = Cache.GetGameObjectWithoutError("AlwaysManagers/AlwaysUI/Canvas");
            if (canvas == null) return false;
            _root = new GameObject("ChatVoteOverlay");
            _root.transform.SetParent(canvas.transform, false);
            _panel = _root.AddComponent<RectTransform>();
            _lastSize = Vector2.zero;
            ResetPosition();
            LogWindow.AttachVotePanel(_panel);
            var rect = Rect(_panel, "Ballot", 0f, 0f, DefaultWidth, DefaultHeight);
            _canvasGroup = rect.gameObject.AddComponent<CanvasGroup>();
            _canvasGroup.alpha = 0f;
            _canvasGroup.interactable = false;
            _canvasGroup.blocksRaycasts = false;
            _background = rect.gameObject.AddComponent<Image>();
            _background.color = new Color(0f, 0f, 0f, BonkipelagoSettings.VoteOpacity);
            _background.raycastTarget = false;
            _heading = Text(rect, "Heading", "CHAT VOTE", 15, -12, 290, 30, 25);
            _timer = Text(rect, "Timer", "", 375, -12, 70, 30, 23);
            _timer.alignment = TextAlignmentOptions.Right;
            for (var i = 0; i < 3; i++)
            {
                var top = -50 - i * 54;
                var track = Rect(rect, "VoteTrack" + i, 15, top - 31, 430, 12);
                var trackImage = track.gameObject.AddComponent<Image>();
                trackImage.color = new Color(0.22f, 0.25f, 0.24f, 0.9f);
                trackImage.raycastTarget = false;
                var bar = new GameObject("Fill");
                bar.transform.SetParent(track, false);
                Bars[i] = bar.AddComponent<RectTransform>();
                Bars[i].anchorMin = Vector2.zero;
                Bars[i].anchorMax = new Vector2(0f, 1f);
                Bars[i].offsetMin = Bars[i].offsetMax = Vector2.zero;
                Fills[i] = bar.AddComponent<Image>();
                Fills[i].raycastTarget = false;
                Labels[i] = Text(rect, "Choice" + i, "", 15, top, 300, 30, 21);
                Labels[i].richText = true;
                Labels[i].enableAutoSizing = true;
                Labels[i].fontSizeMin = 12;
                Labels[i].fontSizeMax = 21;
                Counts[i] = Text(rect, "Count" + i, "", 320, top, 125, 30, 21);
                Counts[i].enableAutoSizing = true;
                Counts[i].fontSizeMin = 12;
                Counts[i].fontSizeMax = 21;
                Counts[i].alignment = TextAlignmentOptions.Right;
            }
            _root.SetActive(false);
            return true;
        }

        static RectTransform Rect(Transform parent, string name, float x, float y, float width, float height)
        {
            var child = new GameObject(name);
            child.transform.SetParent(parent, false);
            var rect = child.AddComponent<RectTransform>();
            rect.anchorMin = new Vector2(x / DefaultWidth, 1f + (y - height) / DefaultHeight);
            rect.anchorMax = new Vector2((x + width) / DefaultWidth, 1f + y / DefaultHeight);
            rect.pivot = Vector2.up;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            return rect;
        }

        static TextMeshProUGUI Text(Transform parent, string name, string text, float x, float y, float width, float height, float size)
        {
            var rect = Rect(parent, name, x, y, width, height);
            var label = rect.gameObject.AddComponent<TextMeshProUGUI>();
            label.text = text;
            label.fontSize = size;
            label.color = Color.white;
            label.alignment = TextAlignmentOptions.MidlineLeft;
            label.enableWordWrapping = false;
            label.overflowMode = TextOverflowModes.Ellipsis;
            label.raycastTarget = false;
            return label;
        }
    }
}