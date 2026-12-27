#if MELONLOADER
using Il2Cpp;
using Il2CppTMPro;
#else
using TMPro;
#endif
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Archipelago.MultiClient;
using Archipelago.MultiClient.Net.MessageLog.Messages;
using Archipelago.MultiClient.Net.MessageLog.Parts;
using Archipelago.MultiClient.Net.Enums;
using HarmonyLib;

namespace Bonkipelago.UI
{
    internal static class LogWindow
    {
        private static GameObject _logWindowGame;
        private static GameObject _logWindowMenu;
        private static LogPane _gamePane;
        private static LogPane _menuPane;
        private static readonly List<LogLine> _lines = new();
        private static TMP_FontAsset _font;
        private static bool _layoutApplied;
        private static bool _editing;
        private enum EditorTarget { Game, Menu, Votes }
        private static EditorTarget _target;
        private static RectTransform _votePanel;
        private static GameObject _editorBar;
        private static Image _gameTab;
        private static Image _menuTab;
        private static Image _voteTab;
        private static bool _dragging;
        private static bool _resizeLeft;
        private static bool _resizeRight;
        private static bool _resizeBottom;
        private static bool _resizeTop;
        private static Vector2 _dragStartMouse;
        private static Vector2 _dragStartPos;
        private static Vector2 _dragStartSize;
        private static bool _pointerWasHeld;
        private static int _armedButton = -1;
        internal static bool MapOpen { get; set; }
        private static readonly List<EditorButton> _editorButtons = new();
        private static readonly List<GraphicRaycaster> _blockedRaycasters = new();

        private struct EditorButton
        {
            public RectTransform Rect;
            public Action Click;
        }

        private struct NormRect
        {
            public float X;
            public float Y;
            public float Width;
            public float Height;
        }

        private static NormRect _gameNorm;
        private static NormRect _menuNorm;
        private static NormRect _voteNorm;
        private static Vector2 _layoutCanvasSize;
        private static bool _rebaseDrag;
        private const string WaitingText = "<b>Waiting for connection...</b>";
        private const float LogFontSize = 18f;
        private const float LogPad = 12f;
        private const float MinWidth = 200f;
        private const float MinHeight = 80f;
        private const float VoteMinWidth = 320f;
        private const float VoteMinHeight = 156f;
        private const float EditorWidth = 900f;
        private const float EdgeInside = 18f;
        private const float EdgeOutside = 18f;
        private const float GameDefaultX = 20f;
        private const float GameDefaultY = 200f;
        private const float GameDefaultWidth = 400f;
        private const float GameDefaultHeight = 300f;
        private const float MenuDefaultY = 20f;
        private const float MenuDefaultWidth = 700f;
        private const float MenuDefaultHeight = 100f;
        private const float ReferenceWidth = 1920f;
        private const float ReferenceHeight = 1080f;
        private static PauseUi _pause;
        private static int _pauseSceneHandle = int.MinValue;
        private static bool _pauseSearched;

        public static bool IsEditing()
        {
            return _editing;
        }

        public static float GetBackgroundAlpha()
        {
            return BonkipelagoSettings.LogOpacity;
        }

        public static void UpdatePlacement()
        {
            if (_logWindowGame == null || _logWindowMenu == null)
                return;

            EnsureLayouts();
            if (_editing)
            {
                TickEdit();
                return;
            }

            if (!IsInRun())
                MapOpen = false;

            if ((MapOpen && !IsPauseMenuOpen()) || MenuVisibility.IsQuestsVisible())
            {
                if (_logWindowGame.activeSelf)
                    _logWindowGame.SetActive(false);
                if (_logWindowMenu.activeSelf)
                    _logWindowMenu.SetActive(false);
                return;
            }

            var showOnLeft = IsInRun() && !IsPauseMenuOpen();
            var showing = showOnLeft ? _logWindowGame : _logWindowMenu;
            var hidden = showOnLeft ? _logWindowMenu : _logWindowGame;
            if (showing.activeSelf && !hidden.activeSelf)
                return;
            SetGameLogVisible(showOnLeft);
        }

        internal static bool IsInRun()
        {
            var scene = SceneManager.GetActiveScene().name;
            return scene == "GeneratedMap" || scene == "FinalBossMap";
        }

        private static bool IsPauseMenuOpen()
        {
            var handle = SceneManager.GetActiveScene().handle;
            if (_pauseSceneHandle != handle)
            {
                _pauseSceneHandle = handle;
                _pause = null;
                _pauseSearched = false;
            }

            if (!_pauseSearched)
            {
                _pauseSearched = true;
                var found = Cache.FindObjects<PauseUi>(true);
                if (found.Length > 0)
                    _pause = found[0];
            }

            return _pause != null && _pause.gameObject.activeInHierarchy;
        }

        public static void BeginEdit(GameObject settingsWindow, bool votes = false)
        {
            if (_logWindowGame == null || _logWindowMenu == null)
                return;
            if (votes && !ChatVoteOverlay.EnsureCreated())
                return;

            EnsureLayouts();
            CloseSettings(settingsWindow);
            EnsureEditorBar();
            if (_dragging)
                FinishDrag();
            _editing = true;
            _target = votes ? EditorTarget.Votes : EditorTarget.Game;
            if (_menuPane != null && _menuPane.Scroll != null)
                _menuPane.Scroll.enabled = false;
            ShowEditingWindow();
            _editorBar.SetActive(true);
            BlockOtherCanvases();
            if (IsInRun() && IsPauseMenuOpen())
                Utils.RunNextFrame(RefreshCollapsedInventory);
        }

        private static void RefreshCollapsedInventory()
        {
            if (!_editing || _pause == null) return;
            var inventory = _pause.inventory;
            if (inventory == null || !inventory.isActiveAndEnabled || inventory.weaponParent == null) return;
            var panel = inventory.GetComponent<RectTransform>();
            var grid = inventory.weaponParent.GetComponent<RectTransform>();
            if (panel != null && grid != null && panel.rect.width < grid.rect.width)
                inventory.Refresh();
        }

        private static void CloseSettings(GameObject settings)
        {
            if (settings == null)
                return;

            Button best = null;
            var bestDepth = int.MaxValue;
            var buttons = settings.GetComponentsInChildren<Button>(true);
            for (int i = 0; i < buttons.Length; i++)
            {
                if (buttons[i].name != "B_Back")
                    continue;
                var depth = 0;
                var t = buttons[i].transform;
                while (t != null && t.gameObject != settings)
                {
                    depth++;
                    t = t.parent;
                }
                if (depth < bestDepth)
                {
                    bestDepth = depth;
                    best = buttons[i];
                }
            }
            if (best != null)
                best.onClick.Invoke();
        }

        internal static void EndEdit()
        {
            if (_dragging)
                FinishDrag();
            else
                SaveCurrent();
            _editing = false;
            _armedButton = -1;
            _rebaseDrag = false;
            ChatVoteOverlay.SetEditing(false);
            if (_editorBar != null)
                _editorBar.SetActive(false);
            if (_menuPane != null && _menuPane.Scroll != null)
                _menuPane.Scroll.enabled = true;
            var gameImage = _logWindowGame.GetComponent<Image>();
            if (gameImage != null)
                gameImage.raycastTarget = false;
            RestoreOtherCanvases();
            ResizeCursor.Clear();
            UpdatePlacement();
        }

        private static void SelectLayout(EditorTarget target)
        {
            if (_target == target || (target == EditorTarget.Votes && !ChatVoteOverlay.EnsureCreated()))
                return;
            if (_dragging)
                FinishDrag();
            else
                SaveCurrent();
            _target = target;
            ShowEditingWindow();
        }

        private static void ShowEditingWindow()
        {
            _logWindowGame.SetActive(_target == EditorTarget.Game);
            _logWindowMenu.SetActive(_target == EditorTarget.Menu);
            ChatVoteOverlay.SetEditing(_target == EditorTarget.Votes);
            _editorBar.transform.SetAsLastSibling();
            var gameImage = _logWindowGame.GetComponent<Image>();
            if (gameImage != null)
                gameImage.raycastTarget = _target == EditorTarget.Game;
            SetTabColor(_gameTab, EditorTarget.Game, new Color(0.39f, 0.74f, 0.28f));
            SetTabColor(_menuTab, EditorTarget.Menu, new Color(0.76f, 0.21f, 0.64f));
            SetTabColor(_voteTab, EditorTarget.Votes, new Color(0.55f, 0.36f, 0.85f));
        }

        private static void SetTabColor(Image tab, EditorTarget target, Color color)
        {
            if (tab != null)
                tab.color = _target == target ? color : Color.Lerp(Color.black, color, 0.45f);
        }

        private static void ResetCurrent()
        {
            _dragging = false;
            if (_target == EditorTarget.Votes)
            {
                _voteNorm = default;
                ChatVoteOverlay.ResetPosition();
                BonkipelagoSettings.SetVoteRect(0f, 0f, 0f, 0f);
                return;
            }
            var rect = CurrentRect();
            var canvasSize = CanvasSize(rect);
            var norm = DefaultNorm(_target == EditorTarget.Game);
            if (_target == EditorTarget.Game)
                _gameNorm = norm;
            else
                _menuNorm = norm;
            ApplyNorm(rect, norm, canvasSize);
            SaveCurrent();
        }

        private static void TickEdit()
        {
            var rect = CurrentRect();
            var canvas = ParentRect(rect);
            var cam = UiCamera(canvas);
            if (!ReadPointer(out var screen, out var held))
                return;

            try
            {
                TickEditInput(rect, canvas, screen, cam, held);
            }
            finally
            {
                if (_editing)
                    UpdateResizeCursor(rect, screen, cam);
                else
                    ResizeCursor.Clear();
            }
        }

        private static void TickEditInput(RectTransform rect, RectTransform canvas, Vector2 screen, Camera cam, bool held)
        {
            var pressed = held && !_pointerWasHeld;
            var released = !held && _pointerWasHeld;
            _pointerWasHeld = held;

            if (pressed)
            {
                var button = EditorButtonAt(screen, cam);
                if (button >= 0)
                {
                    _armedButton = button;
                    return;
                }

                _armedButton = -1;
                if (!EdgesAt(rect, screen, cam, out _resizeLeft, out _resizeRight, out _resizeBottom, out _resizeTop))
                    return;

                _dragging = true;
                RectTransformUtility.ScreenPointToLocalPointInRectangle(canvas, screen, cam, out _dragStartMouse);
                ReadPixels(rect, canvas.rect.size, out _dragStartPos, out _dragStartSize);
                _layoutCanvasSize = canvas.rect.size;
                return;
            }

            if (_armedButton >= 0)
            {
                if (released)
                {
                    var button = EditorButtonAt(screen, cam);
                    var click = button == _armedButton ? _editorButtons[button].Click : null;
                    _armedButton = -1;
                    click?.Invoke();
                }
                return;
            }

            if (!_dragging)
                return;

            if (released)
            {
                FinishDrag();
                return;
            }

            RectTransformUtility.ScreenPointToLocalPointInRectangle(canvas, screen, cam, out var mouse);
            if (_rebaseDrag)
            {
                _dragStartMouse = mouse;
                _rebaseDrag = false;
            }
            var delta = mouse - _dragStartMouse;
            if (delta.sqrMagnitude < 0.25f)
                return;
            var pos = _dragStartPos;
            var next = _dragStartSize;
            var resizing = _resizeLeft || _resizeRight || _resizeBottom || _resizeTop;
            if (!resizing)
            {
                pos += delta;
            }
            else
            {
                if (_resizeRight)
                    next.x = _dragStartSize.x + delta.x;
                if (_resizeLeft)
                {
                    next.x = _dragStartSize.x - delta.x;
                    pos.x = _dragStartPos.x + delta.x;
                }
                if (_resizeTop)
                    next.y = _dragStartSize.y + delta.y;
                if (_resizeBottom)
                {
                    next.y = _dragStartSize.y - delta.y;
                    pos.y = _dragStartPos.y + delta.y;
                }

                var canvasSize = canvas.rect.size;
                var minW = Mathf.Min(rect == _votePanel ? VoteMinWidth : MinWidth, canvasSize.x);
                var minH = Mathf.Min(rect == _votePanel ? VoteMinHeight : MinHeight, canvasSize.y);
                if (next.x < minW)
                {
                    if (_resizeLeft)
                        pos.x -= minW - next.x;
                    next.x = minW;
                }
                if (next.y < minH)
                {
                    if (_resizeBottom)
                        pos.y -= minH - next.y;
                    next.y = minH;
                }
            }

            Place(rect, pos, next, canvas.rect.size, true);
        }

        public static void KeepResizeCursor()
        {
            if (_editing)
                ResizeCursor.Keep();
        }

        private static bool EdgesAt(RectTransform rect, Vector2 screen, Camera cam, out bool left, out bool right, out bool bottom, out bool top)
        {
            left = right = bottom = top = false;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(rect, screen, cam, out var local))
                return false;
            var area = rect.rect;
            var size = area.size;
            var x = local.x - area.x;
            var y = local.y - area.y;
            if (x < -EdgeOutside || y < -EdgeOutside || x > size.x + EdgeOutside || y > size.y + EdgeOutside)
                return false;
            left = x <= EdgeInside;
            right = x >= size.x - EdgeInside;
            bottom = y <= EdgeInside;
            top = y >= size.y - EdgeInside;
            return true;
        }

        private static void UpdateResizeCursor(RectTransform rect, Vector2 screen, Camera cam)
        {
            bool left, right, bottom, top;
            if (_dragging)
            {
                left = _resizeLeft;
                right = _resizeRight;
                bottom = _resizeBottom;
                top = _resizeTop;
            }
            else if (_armedButton >= 0 || EditorButtonAt(screen, cam) >= 0 || !EdgesAt(rect, screen, cam, out left, out right, out bottom, out top))
            {
                left = right = bottom = top = false;
            }
            ResizeCursor.Apply(left, right, bottom, top);
        }

        private static bool ReadPointer(out Vector2 position, out bool held)
        {
            if (Il2CppRewired.ReInput.isReady)
            {
                var mouse = Il2CppRewired.ReInput.controllers.Mouse;
                if (mouse != null)
                {
                    position = mouse.screenPosition;
                    held = mouse.GetButton(0);
                    return true;
                }
            }

            position = Input.mousePosition;
            held = Input.GetMouseButton(0);
            return true;
        }

        private static int EditorButtonAt(Vector2 screen, Camera cam)
        {
            for (int i = 0; i < _editorButtons.Count; i++)
            {
                if (RectTransformUtility.RectangleContainsScreenPoint(_editorButtons[i].Rect, screen, cam))
                    return i;
            }
            return -1;
        }

        private static void FinishDrag()
        {
            _dragging = false;
            SaveCurrent();
        }

        private static void EnsureEditorBar()
        {
            if (_editorBar != null)
                return;

            var parent = _logWindowGame.transform.parent;
            var bar = new GameObject("BonkipelagoLogEditor");
            bar.transform.SetParent(parent, false);
            var rect = bar.AddComponent<RectTransform>();
            rect.anchorMin = new Vector2(0.5f, 1f);
            rect.anchorMax = new Vector2(0.5f, 1f);
            rect.pivot = new Vector2(0.5f, 1f);
            rect.anchoredPosition = new Vector2(0f, -16f);
            rect.sizeDelta = new Vector2(EditorWidth, 118f);

            var background = bar.AddComponent<Image>();
            background.color = new Color(0.09f, 0.11f, 0.09f, 1f);
            background.raycastTarget = true;

            var template = FindEditorButtonTemplate();

            var panelBackground = FindPanelPiece(template, "Background");
            var panelBorder = FindPanelPiece(template, "Border");
            if (panelBackground != null)
            {
                background.sprite = panelBackground.sprite;
                background.type = panelBackground.type;
                background.color = panelBackground.color;
                background.pixelsPerUnitMultiplier = panelBackground.pixelsPerUnitMultiplier;
            }
            if (panelBorder != null)
            {
                var frameGo = new GameObject("Border");
                frameGo.transform.SetParent(bar.transform, false);
                var frameRect = frameGo.AddComponent<RectTransform>();
                frameRect.anchorMin = Vector2.zero;
                frameRect.anchorMax = Vector2.one;
                frameRect.offsetMin = Vector2.zero;
                frameRect.offsetMax = Vector2.zero;
                var frame = frameGo.AddComponent<Image>();
                frame.sprite = panelBorder.sprite;
                frame.type = panelBorder.type;
                frame.color = panelBorder.color;
                frame.pixelsPerUnitMultiplier = panelBorder.pixelsPerUnitMultiplier;
                frame.raycastTarget = false;
            }

            var content = new GameObject("Content");
            content.transform.SetParent(bar.transform, false);
            var contentRect = content.AddComponent<RectTransform>();
            contentRect.anchorMin = Vector2.zero;
            contentRect.anchorMax = Vector2.one;
            contentRect.offsetMin = new Vector2(18f, 16f);
            contentRect.offsetMax = new Vector2(-18f, -16f);
            var layout = content.AddComponent<HorizontalLayoutGroup>();
            layout.spacing = 8f;
            layout.childAlignment = TextAnchor.MiddleCenter;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = false;
            layout.childForceExpandHeight = true;

            _editorButtons.Clear();
            _gameTab = MakeEditorButton(content.transform, template, "In-game", () => SelectLayout(EditorTarget.Game));
            _menuTab = MakeEditorButton(content.transform, template, "Menu", () => SelectLayout(EditorTarget.Menu));
            _voteTab = MakeEditorButton(content.transform, template, "Votes", () => SelectLayout(EditorTarget.Votes));
            var spacer = new GameObject("Spacer");
            spacer.transform.SetParent(content.transform, false);
            var gap = spacer.AddComponent<LayoutElement>();
            gap.minWidth = 36f;
            gap.preferredWidth = 36f;
            gap.flexibleWidth = 0f;
            MakeEditorButton(content.transform, template, "Reset", ResetCurrent).color = new Color(1f, 0.61f, 0f, 1f);
            MakeEditorButton(content.transform, template, "Done", EndEdit).color = new Color(0.24f, 0.65f, 0.98f, 1f);
            _editorBar = bar;
            bar.SetActive(false);
            var canvasSize = parent.GetComponent<RectTransform>().rect.size;
            if (canvasSize.x >= 1f)
                FitEditorBar(canvasSize);
        }

        internal static GameObject FindEditorButtonTemplate()
        {
            var template = Cache.GetGameObjectWithoutError("UI/Tabs/Character/W_Character/W_Stats (1)/Content/Footer/B_Confirm");
            if (template != null)
                return template;

            foreach (var button in Cache.FindObjects<MyButtonNormal>(true))
            {
                if (button != null && button.name == "B_Confirm" && button.GetComponent<Image>()?.sprite != null)
                    return button.gameObject;
            }
            return null;
        }

        private static Image FindPanelPiece(GameObject button, string piece)
        {
            var node = button != null ? button.transform.parent : null;
            while (node != null)
            {
                var found = node.Find("Header/Header/" + piece);
                if (found == null)
                    found = node.Find(piece);
                if (found != null)
                {
                    var image = found.GetComponent<Image>();
                    if (image != null && image.sprite != null)
                        return image;
                }
                node = node.parent;
            }

            var settings = Cache.GetGameObject("UI/Tabs/W_Settings/Header/Header/" + piece);
            if (settings == null)
                return null;
            var settingsImage = settings.GetComponent<Image>();
            if (settingsImage != null && settingsImage.sprite != null)
                return settingsImage;
            return null;
        }

        private static Image MakeEditorButton(Transform parent, GameObject template, string label, Action onClick)
        {
            GameObject go;
            Image image;
            if (template != null)
            {
                go = UnityEngine.Object.Instantiate(template, parent);
                go.name = label;
                go.SetActive(true);
                go.transform.localScale = Vector3.one;
                image = go.GetComponent<Image>();
                var behaviours = go.GetComponents<Behaviour>();
                for (int i = 0; i < behaviours.Length; i++)
                {
                    if (behaviours[i] is Graphic || behaviours[i] is LayoutElement)
                        continue;
                    behaviours[i].enabled = false;
                }
                var overlay = Cache.GetChildWithoutError(go, "DisabledOverlay");
                if (overlay != null)
                    overlay.SetActive(false);
                var labelText = go.GetComponentInChildren<TextMeshProUGUI>(true);
                if (labelText != null)
                {
                    labelText.raycastTarget = false;
                    Utils.SetTextAndDisableLocalization(labelText.transform, label);
                }
            }
            else
            {
                go = new GameObject(label);
                go.transform.SetParent(parent, false);
                image = go.AddComponent<Image>();
                image.color = new Color(0.16f, 0.16f, 0.16f, 1f);
                var textGo = new GameObject("Text");
                textGo.transform.SetParent(go.transform, false);
                var textRect = textGo.AddComponent<RectTransform>();
                textRect.anchorMin = Vector2.zero;
                textRect.anchorMax = Vector2.one;
                textRect.offsetMin = Vector2.zero;
                textRect.offsetMax = Vector2.zero;
                var text = textGo.AddComponent<TextMeshProUGUI>();
                if (_font != null)
                    text.font = _font;
                text.text = label;
                text.fontSize = 18f;
                text.alignment = TextAlignmentOptions.Center;
                text.color = Color.white;
                text.raycastTarget = false;
            }

            image.raycastTarget = true;
            var element = go.GetComponent<LayoutElement>();
            if (element == null)
                element = go.AddComponent<LayoutElement>();
            element.minWidth = 120f;
            element.flexibleWidth = 1f;
            element.preferredHeight = 74f;
            _editorButtons.Add(new EditorButton
            {
                Rect = go.GetComponent<RectTransform>(),
                Click = onClick,
            });
            return image;
        }

        internal static bool VoteFollowsObjective => _voteNorm.Width <= 0f;

        internal static void AttachVotePanel(RectTransform panel)
        {
            _votePanel = panel;
            var saved = BonkipelagoSettings.VoteRect;
            _voteNorm = saved != null && saved.Width > 0f && saved.Height > 0f
                ? new NormRect { X = saved.X, Y = saved.Y, Width = saved.Width, Height = saved.Height }
                : default;
            ApplyVoteLayout(CanvasSize(panel));
        }

        private static void ApplyVoteLayout(Vector2 canvasSize)
        {
            if (_votePanel == null || VoteFollowsObjective || canvasSize.x < 1f || canvasSize.y < 1f)
                return;
            var pos = new Vector2(_voteNorm.X * canvasSize.x, _voteNorm.Y * canvasSize.y);
            var size = new Vector2(_voteNorm.Width * canvasSize.x, _voteNorm.Height * canvasSize.y);
            Place(_votePanel, pos, size, canvasSize, false);
        }

        private static void EnsureLayouts()
        {
            if (_logWindowGame == null || _logWindowMenu == null)
                return;
            var canvas = _logWindowGame.transform.parent.GetComponent<RectTransform>();
            if (canvas == null)
                return;
            var canvasSize = canvas.rect.size;
            if (canvasSize.x < 1f || canvasSize.y < 1f)
                return;

            if (!_layoutApplied)
            {
                _gameNorm = LoadNorm(true, canvasSize);
                _menuNorm = LoadNorm(false, canvasSize);
                _layoutApplied = true;
            }
            else if (Mathf.Abs(canvasSize.x - _layoutCanvasSize.x) < 0.5f && Mathf.Abs(canvasSize.y - _layoutCanvasSize.y) < 0.5f)
                return;

            _layoutCanvasSize = canvasSize;
            ApplyNorm(_logWindowGame.GetComponent<RectTransform>(), _gameNorm, canvasSize);
            ApplyNorm(_logWindowMenu.GetComponent<RectTransform>(), _menuNorm, canvasSize);
            ApplyVoteLayout(canvasSize);
            if (_dragging)
            {
                ReadPixels(CurrentRect(), canvasSize, out _dragStartPos, out _dragStartSize);
                _rebaseDrag = true;
            }
            FitEditorBar(canvasSize);
        }

        private static NormRect LoadNorm(bool game, Vector2 canvasSize)
        {
            var saved = game ? BonkipelagoSettings.GameLogRect : BonkipelagoSettings.MenuLogRect;
            if (saved != null && saved.Width > 0f && saved.Height > 0f)
            {
                if (saved.X <= 1f && saved.Y <= 1f && saved.Width <= 1f && saved.Height <= 1f)
                    return new NormRect { X = saved.X, Y = saved.Y, Width = saved.Width, Height = saved.Height };
                return FractionOf(saved.X, saved.Y, saved.Width, saved.Height, canvasSize);
            }
            return DefaultNorm(game);
        }

        private static NormRect DefaultNorm(bool game)
        {
            if (game)
            {
                return new NormRect
                {
                    X = GameDefaultX / ReferenceWidth,
                    Y = GameDefaultY / ReferenceHeight,
                    Width = GameDefaultWidth / ReferenceWidth,
                    Height = GameDefaultHeight / ReferenceHeight,
                };
            }

            var width = MenuDefaultWidth / ReferenceWidth;
            return new NormRect
            {
                X = (1f - width) * 0.5f,
                Y = MenuDefaultY / ReferenceHeight,
                Width = width,
                Height = MenuDefaultHeight / ReferenceHeight,
            };
        }

        private static NormRect FractionOf(float x, float y, float width, float height, Vector2 canvasSize)
        {
            var pos = new Vector2(x, y);
            var size = new Vector2(width, height);
            ClampLayout(ref pos, ref size, canvasSize);
            return new NormRect
            {
                X = pos.x / canvasSize.x,
                Y = pos.y / canvasSize.y,
                Width = size.x / canvasSize.x,
                Height = size.y / canvasSize.y,
            };
        }

        private static void SaveCurrent()
        {
            var norm = _target == EditorTarget.Votes ? _voteNorm : _target == EditorTarget.Game ? _gameNorm : _menuNorm;
            if (norm.Width <= 0f || norm.Height <= 0f)
                return;
            if (_target == EditorTarget.Votes)
                BonkipelagoSettings.SetVoteRect(norm.X, norm.Y, norm.Width, norm.Height);
            else if (_target == EditorTarget.Game)
                BonkipelagoSettings.SetGameLogRect(norm.X, norm.Y, norm.Width, norm.Height);
            else
                BonkipelagoSettings.SetMenuLogRect(norm.X, norm.Y, norm.Width, norm.Height);
        }

        private static void ReadPixels(RectTransform rect, Vector2 canvasSize, out Vector2 pos, out Vector2 size)
        {
            var min = rect.anchorMin;
            var max = rect.anchorMax;
            pos = new Vector2(min.x * canvasSize.x + rect.offsetMin.x, min.y * canvasSize.y + rect.offsetMin.y);
            size = new Vector2(
                (max.x - min.x) * canvasSize.x + rect.offsetMax.x - rect.offsetMin.x,
                (max.y - min.y) * canvasSize.y + rect.offsetMax.y - rect.offsetMin.y);
        }

        private static void FitEditorBar(Vector2 canvasSize)
        {
            if (_editorBar == null)
                return;
            var bar = _editorBar.GetComponent<RectTransform>();
            var width = canvasSize.x - 32f;
            if (width > EditorWidth)
                width = EditorWidth;
            if (width < 1f)
                width = canvasSize.x;
            bar.sizeDelta = new Vector2(width, 118f);
        }

        private static RectTransform CurrentRect()
        {
            if (_target == EditorTarget.Votes)
                return _votePanel;
            var window = _target == EditorTarget.Game ? _logWindowGame : _logWindowMenu;
            return window.GetComponent<RectTransform>();
        }

        private static Vector2 CanvasSize(RectTransform rect)
        {
            return ParentRect(rect).rect.size;
        }

        private static RectTransform ParentRect(RectTransform rect)
        {
            return rect.parent.GetComponent<RectTransform>();
        }

        private static void BlockOtherCanvases()
        {
            _blockedRaycasters.Clear();
            var canvases = Cache.FindObjects<Canvas>(true);
            for (int i = 0; i < canvases.Length; i++)
            {
                var canvas = canvases[i];
                var parent = canvas.transform.parent;
                if (parent != null && parent.name == "AlwaysUI")
                    continue;
                var raycaster = canvas.GetComponent<GraphicRaycaster>();
                if (raycaster == null || !raycaster.enabled)
                    continue;
                raycaster.enabled = false;
                _blockedRaycasters.Add(raycaster);
            }
        }

        private static void RestoreOtherCanvases()
        {
            for (int i = 0; i < _blockedRaycasters.Count; i++)
            {
                if (_blockedRaycasters[i] != null)
                    _blockedRaycasters[i].enabled = true;
            }
            _blockedRaycasters.Clear();
        }

        private static Camera UiCamera(RectTransform rect)
        {
            var canvas = rect.GetComponentInParent<Canvas>();
            if (canvas == null || canvas.renderMode == RenderMode.ScreenSpaceOverlay)
                return null;
            return canvas.worldCamera;
        }

        private static void ApplyNorm(RectTransform rect, NormRect norm, Vector2 canvasSize)
        {
            if (canvasSize.x < 1f || canvasSize.y < 1f)
                return;
            ApplyAnchors(rect, norm.X, norm.Y, norm.Width, norm.Height);
        }

        private static void Place(RectTransform rect, Vector2 pos, Vector2 size, Vector2 canvasSize, bool remember)
        {
            ClampLayout(ref pos, ref size, canvasSize, rect == _votePanel);
            var norm = new NormRect
            {
                X = pos.x / canvasSize.x,
                Y = pos.y / canvasSize.y,
                Width = size.x / canvasSize.x,
                Height = size.y / canvasSize.y,
            };
            if (remember)
            {
                if (rect == _votePanel)
                    _voteNorm = norm;
                else if (rect.gameObject == _logWindowGame)
                    _gameNorm = norm;
                else
                    _menuNorm = norm;
            }
            ApplyAnchors(rect, norm.X, norm.Y, norm.Width, norm.Height);
        }

        private static void ClampLayout(ref Vector2 pos, ref Vector2 size, Vector2 canvasSize, bool votes = false)
        {
            var minW = Mathf.Min(votes ? VoteMinWidth : MinWidth, canvasSize.x);
            var minH = Mathf.Min(votes ? VoteMinHeight : MinHeight, canvasSize.y);
            size.x = Mathf.Clamp(size.x, minW, canvasSize.x);
            size.y = Mathf.Clamp(size.y, minH, canvasSize.y);
            pos.x = Mathf.Clamp(pos.x, 0f, Mathf.Max(0f, canvasSize.x - size.x));
            pos.y = Mathf.Clamp(pos.y, 0f, Mathf.Max(0f, canvasSize.y - size.y));
        }

        private static void ApplyAnchors(RectTransform rect, float x, float y, float w, float h)
        {
            x = Mathf.Clamp01(x);
            y = Mathf.Clamp01(y);
            w = Mathf.Clamp(w, 0f, 1f - x);
            h = Mathf.Clamp(h, 0f, 1f - y);
            rect.anchorMin = new Vector2(x, y);
            rect.anchorMax = new Vector2(x + w, y + h);
            rect.pivot = Vector2.zero;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }

        public static void Initialize()
        {
            try
            {
                var canvas = Cache.GetGameObject("AlwaysManagers/AlwaysUI/Canvas");
                if (canvas == null) return;

                var versionObj = Cache.GetGameObject("AlwaysManagers/AlwaysUI/Canvas/Version");
                if (versionObj == null) return;

                var versionTmp = versionObj.GetComponentInChildren<TextMeshProUGUI>();
                _font = versionTmp?.font;

                var existingTop = Cache.GetChildWithoutError(canvas, "BonkipelagoLogWindowGame");
                if (existingTop != null)
                    _logWindowGame = existingTop.gameObject;
                else
                    _logWindowGame = CreateLogWindow(canvas.transform, "BonkipelagoLogWindowGame",
                        new Vector2(0f, 0f), new Vector2(20f, 200f), new Vector2(400f, 300f));
                _gamePane = PreparePane(_logWindowGame, false);

                var existingBottom = Cache.GetChildWithoutError(canvas, "BonkipelagoLogWindowMenu");
                if (existingBottom != null)
                    _logWindowMenu = existingBottom.gameObject;
                else
                    _logWindowMenu = CreateLogWindowMenuScrollable(canvas.transform, "BonkipelagoLogWindowMenu",
                        new Vector2(0.5f, 0f), new Vector2(0f, 20f), new Vector2(700f, 100f), new Vector2(0.5f, 0f));
                _menuPane = PreparePane(_logWindowMenu, true);

                _layoutApplied = false;
                EnsureLayouts();
            }
            catch (Exception ex)
            {
                Log.Warning($"(LogWindow): Failed to initialize: {ex.Message}");
            }
        }

        public static void ClearLogs()
        {
            _lines.Clear();
            _gamePane?.ForgetHeights();
            _menuPane?.ForgetHeights();
        }

        private static LogColorRole PlayerRole(int slot)
        {
            var login = Network.currentLogin;
            return slot > 0 && login != null && Network.session != null &&
                HintCache.IsReceivingSlot(Network.session, login.Slot, slot)
                ? LogColorRole.Self : LogColorRole.Other;
        }

        public static void AppendItemReceived(string playerName, int slot, string itemName, ItemFlags flags)
        {
            _lines.Add(new LogLine((PlayerRole(slot), playerName), (LogColorRole.Text, " unlocked "),
                (LogPalette.ItemRole(flags), itemName)));
        }

        public static void AppendLocation(string name, string prefix = "")
        {
            _lines.Add(new LogLine((LogColorRole.Text, prefix), (LogColorRole.Location, name)));
        }

        public static void AppendAwayHeader(int count)
        {
            var noun = count == 1 ? "item" : "items";
            AppendLine($"While you were away, you received {count} {noun}:");
        }

        public static void ShowCatchUpSummary(int count)
        {
            AchievementPopup.ShowAchievement("You have received " + count + " items", "Details are in the console.", Items.LogoSmallOutlineColorTexture);
        }

        public static void ShowAwaySummary(int count)
        {
            AchievementPopup.ShowAchievement("You received " + count + " items while you were away", "Check the console.", Items.LogoSmallOutlineColorTexture);
        }

        public static void ShowCatchUpItem(string player, string itemName, bool fromServer)
        {
            const string trapPrefix = "Trap - ";
            var source = fromServer ? "unlocked by the server" : "from " + player;
            if (itemName != null && itemName.StartsWith(trapPrefix, StringComparison.Ordinal))
            {
                var trapName = itemName.Substring(trapPrefix.Length);
                var description = fromServer ? source : Traps.BannerText(trapName, player);
                AchievementPopup.ShowAchievement(trapName, description, Items.LogoSmallOutlineColorTexture, false);
                return;
            }

            AchievementPopup.ShowAchievement(itemName, source, Items.LogoSmallOutlineColorTexture);
        }

        public static void HandleMessageLog(string plainText)
        {
            if (string.IsNullOrEmpty(plainText)) return;
            Network.NoteLoginFeed();
            AppendLine(plainText);
        }

        public static void HandleMessageLog(LogMessage message)
        {
            Network.NoteLoginFeed();
            if (message is ItemSendLogMessage send)
            {
                var item = send.Item;
                var from = PlayerRole(send.Sender.Slot);
                var to = PlayerRole(send.Receiver.Slot);
                if (send is HintItemSendLogMessage hint)
                {
                    _lines.Add(new LogLine((to, $"{send.Receiver}'s"), (LogColorRole.Text, " "),
                        (LogPalette.ItemRole(item.Flags), item.ItemDisplayName),
                        (LogColorRole.Text, hint.IsFound ? " was already found! It was in " : " is in "),
                        (from, $"{send.Sender}'s"), (LogColorRole.Text, " "),
                        (LogColorRole.Location, item.LocationDisplayName)));
                }
                else
                {
                    _lines.Add(LogLine.Send(send.Sender.ToString(), from, item.ItemDisplayName, item.Flags,
                        send.Receiver.ToString(), to, item.LocationDisplayName));
                    ShowSentQuestPopup(send);
                }
                return;
            }

            _lines.Add(new LogLine(message.Parts.Select(part => (part switch
            {
                PlayerMessagePart player => PlayerRole(player.SlotId),
                ItemMessagePart item => LogPalette.ItemRole(item.Flags),
                LocationMessagePart => LogColorRole.Location,
                _ => LogColorRole.Text
            }, part.Text)).ToArray()));
            if (message is ReleaseLogMessage release)
                ShowReleasePopup(release);
        }

        internal static void RefreshColors()
        {
            if (_gamePane != null) _gamePane.Bound = false;
            if (_menuPane != null) _menuPane.Bound = false;
        }

        private static void ShowReleasePopup(ReleaseLogMessage release)
        {
            var name = release.Player.Alias;
            if (string.IsNullOrEmpty(name))
                name = release.Player.Name;
            AchievementPopup.ShowAchievement(name, "released all of their items.", Items.LogoSmallOutlineColorTexture);
        }

        private static void ShowSentQuestPopup(ItemSendLogMessage message)
        {
            if (message.GetType() != typeof(ItemSendLogMessage) || !message.IsSenderTheActivePlayer
                || message.IsReceiverTheActivePlayer || Network.IsReleaseBurstActive()
                || Network.IsGroupedCharacterCheck(message.Item.LocationId))
                return;

            var locationName = message.Item.LocationName;
            if (string.IsNullOrEmpty(locationName) || locationName.IndexOf("Quest - ", StringComparison.Ordinal) < 0)
                return;

            var title = QuestTitle(locationName);
            AchievementPopup.ShowAchievement(title, "Sent " + message.Item.ItemDisplayName + " to " + message.Receiver, QuestIcon(locationName));
        }

        private static string QuestTitle(string locationName)
        {
            foreach (var quest in GameData.Quests)
            {
                if (quest.MatchesLocation(locationName) && !string.IsNullOrEmpty(quest.Description))
                    return quest.Description;
            }
            return locationName;
        }

        private static Texture QuestIcon(string locationName)
        {
            foreach (var quest in GameData.Quests)
            {
                if (quest.MatchesLocation(locationName))
                    return QuestIcons.QuestIcon(quest);
            }
            return QuestIcons.KillQuestIcon();
        }

        #region Log Window Creation

        private sealed class LogPane
        {
            public RectTransform Viewport;
            public RectTransform Content;
            public ScrollRect Scroll;
            public TextMeshProUGUI Measurer;
            public readonly List<TextMeshProUGUI> Rows = new();
            public readonly List<float> Heights = new();
            public float Total;
            public float Width = -1f;
            public float AppliedY;
            public float BoundView = -1f;
            public int BoundCount = -1;
            public bool Bound;
            public bool FollowBottom = true;

            public void ForgetHeights()
            {
                Heights.Clear();
                Total = 0f;
                Bound = false;
            }
        }

        private static GameObject CreateLogWindow(Transform parent, string name,
            Vector2 anchor, Vector2 position, Vector2 sizeDelta, Vector2? pivot = null)
        {
            var container = new GameObject(name);
            container.transform.SetParent(parent, false);
            var containerRect = container.AddComponent<RectTransform>();
            containerRect.anchorMin = anchor;
            containerRect.anchorMax = anchor;
            containerRect.pivot = pivot ?? new Vector2(0f, 0f);
            containerRect.anchoredPosition = position;
            containerRect.sizeDelta = sizeDelta;

            var bgImage = container.AddComponent<Image>();
            bgImage.color = new Color(0f, 0f, 0f, BonkipelagoSettings.LogOpacity);
            bgImage.raycastTarget = false;

            container.AddComponent<RectMask2D>();
            return container;
        }

        private static GameObject CreateLogWindowMenuScrollable(Transform parent, string name,
            Vector2 anchor, Vector2 position, Vector2 sizeDelta, Vector2? pivot = null)
        {
            var container = new GameObject(name);
            container.transform.SetParent(parent, false);
            var containerRect = container.AddComponent<RectTransform>();
            containerRect.anchorMin = anchor;
            containerRect.anchorMax = anchor;
            containerRect.pivot = pivot ?? new Vector2(0f, 0f);
            containerRect.anchoredPosition = position;
            containerRect.sizeDelta = sizeDelta;

            var bgImage = container.AddComponent<Image>();
            bgImage.color = new Color(0f, 0f, 0f, BonkipelagoSettings.LogOpacity);
            bgImage.raycastTarget = false;

            var scroll = container.AddComponent<ScrollRect>();
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 24f;
            scroll.inertia = true;

            var viewport = new GameObject("Viewport");
            viewport.transform.SetParent(container.transform, false);
            var vpRt = viewport.AddComponent<RectTransform>();
            vpRt.anchorMin = Vector2.zero;
            vpRt.anchorMax = Vector2.one;
            vpRt.offsetMin = Vector2.zero;
            vpRt.offsetMax = Vector2.zero;
            var vpImg = viewport.AddComponent<Image>();
            vpImg.color = new Color(0f, 0f, 0f, 0.001f);
            vpImg.raycastTarget = true;
            viewport.AddComponent<RectMask2D>();

            var content = new GameObject("Content");
            content.transform.SetParent(viewport.transform, false);
            var cRt = content.AddComponent<RectTransform>();
            cRt.anchorMin = new Vector2(0f, 1f);
            cRt.anchorMax = new Vector2(1f, 1f);
            cRt.pivot = new Vector2(0.5f, 1f);
            cRt.anchoredPosition = Vector2.zero;
            cRt.sizeDelta = Vector2.zero;

            scroll.viewport = vpRt;
            scroll.content = cRt;
            return container;
        }

        private static LogPane PreparePane(GameObject window, bool scrollable)
        {
            var pane = new LogPane();
            RectTransform content;
            if (scrollable)
            {
                pane.Scroll = window.GetComponent<ScrollRect>();
                var viewport = Cache.FindChild(window.transform, "Viewport");
                pane.Viewport = viewport.GetComponent<RectTransform>();
                content = Cache.FindChild(viewport, "Content").GetComponent<RectTransform>();
                var tmp = content.GetComponent<TextMeshProUGUI>();
                if (tmp != null)
                    UnityEngine.Object.DestroyImmediate(tmp);
                var fitter = content.GetComponent<ContentSizeFitter>();
                if (fitter != null)
                    UnityEngine.Object.DestroyImmediate(fitter);
            }
            else
            {
                pane.Viewport = window.GetComponent<RectTransform>();
                var old = Cache.FindChild(window.transform, "Text");
                if (old != null)
                    UnityEngine.Object.DestroyImmediate(old.gameObject);
                var found = Cache.FindChild(window.transform, "Content");
                if (found != null)
                {
                    content = found.GetComponent<RectTransform>();
                }
                else
                {
                    var contentGo = new GameObject("Content");
                    contentGo.transform.SetParent(window.transform, false);
                    content = contentGo.AddComponent<RectTransform>();
                    content.anchorMin = new Vector2(0f, 1f);
                    content.anchorMax = new Vector2(1f, 1f);
                    content.pivot = new Vector2(0.5f, 1f);
                    content.anchoredPosition = Vector2.zero;
                    content.sizeDelta = Vector2.zero;
                }
            }

            pane.Content = content;
            var measurerT = Cache.FindChild(content, "Measurer");
            pane.Measurer = measurerT != null
                ? measurerT.GetComponent<TextMeshProUGUI>()
                : CreateLogText(content, "Measurer");
            pane.Measurer.rectTransform.anchoredPosition = new Vector2(0f, 100000f);
            var existing = content.GetComponentsInChildren<TextMeshProUGUI>(true);
            for (int i = 0; i < existing.Length; i++)
            {
                if (existing[i].gameObject.name == "Row")
                    pane.Rows.Add(existing[i]);
            }
            return pane;
        }

        private static TextMeshProUGUI CreateLogText(Transform parent, string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rect = go.AddComponent<RectTransform>();
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(1f, 1f);
            rect.pivot = new Vector2(0.5f, 1f);
            rect.offsetMin = new Vector2(LogPad, 0f);
            rect.offsetMax = new Vector2(-LogPad, 0f);
            var text = go.AddComponent<TextMeshProUGUI>();
            if (_font != null)
                text.font = _font;
            text.fontSize = LogFontSize;
            text.alignment = TextAlignmentOptions.TopLeft;
            text.raycastTarget = false;
            text.maskable = true;
            text.overflowMode = TextOverflowModes.Overflow;
            text.enableWordWrapping = true;
            text.richText = true;
            text.margin = Vector4.zero;
            return text;
        }

        private static float MeasureLine(TextMeshProUGUI measurer, string line, float width)
        {
            measurer.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, width);
            measurer.text = line;
            var height = measurer.GetPreferredValues(width, 0f).y;
            if (height < LogFontSize)
                height = LogFontSize;
            return height;
        }

        private static void EnsureHeights(LogPane pane, float width)
        {
            if (_dragging && pane.Width > 0f)
            {
                for (int i = pane.Heights.Count; i < _lines.Count; i++)
                {
                    var height = MeasureLine(pane.Measurer, _lines[i].Render(BonkipelagoSettings.LogColors), width);
                    pane.Heights.Add(height);
                    pane.Total += height;
                }
                return;
            }

            if (Mathf.Abs(width - pane.Width) > 0.5f)
            {
                pane.Heights.Clear();
                pane.Total = 0f;
                pane.Width = width;
            }

            for (int i = pane.Heights.Count; i < _lines.Count; i++)
            {
                var height = MeasureLine(pane.Measurer, _lines[i].Render(BonkipelagoSettings.LogColors), width);
                pane.Heights.Add(height);
                pane.Total += height;
            }
        }

        private static void EnsureRows(LogPane pane, float viewHeight)
        {
            var need = Mathf.Max(1, Mathf.CeilToInt(viewHeight / LogFontSize) + 2);
            while (pane.Rows.Count < need)
                pane.Rows.Add(CreateLogText(pane.Content, "Row"));
        }

        private static void ShowWaiting(LogPane pane, float width)
        {
            EnsureRows(pane, pane.Viewport.rect.height);
            var height = MeasureLine(pane.Measurer, WaitingText, width);
            pane.Content.sizeDelta = new Vector2(pane.Content.sizeDelta.x, height + LogPad * 2f);
            pane.Content.anchoredPosition = Vector2.zero;
            pane.AppliedY = 0f;
            var row = pane.Rows[0];
            var slack = pane.Scroll == null
                ? Mathf.Max(0f, pane.Viewport.rect.height - (height + LogPad * 2f))
                : 0f;
            row.rectTransform.anchoredPosition = new Vector2(0f, -(slack + LogPad));
            row.rectTransform.sizeDelta = new Vector2(row.rectTransform.sizeDelta.x, height);
            if (row.text != WaitingText)
                row.text = WaitingText;
            if (!row.gameObject.activeSelf)
                row.gameObject.SetActive(true);
            for (int i = 1; i < pane.Rows.Count; i++)
            {
                if (pane.Rows[i].gameObject.activeSelf)
                    pane.Rows[i].gameObject.SetActive(false);
            }

            pane.Width = width;
            pane.BoundView = pane.Viewport.rect.height;
            pane.BoundCount = 0;
            pane.Bound = true;
        }

        private static void BindRows(LogPane pane, float viewTop, float viewHeight)
        {
            var heights = pane.Heights;
            var contentHeight = pane.Total + LogPad * 2f;
            var slack = pane.Scroll == null ? Mathf.Max(0f, viewHeight - contentHeight) : 0f;
            float y = 0f;
            int index = 0;
            while (index < heights.Count && slack + LogPad + y + heights[index] <= viewTop)
            {
                y += heights[index];
                index++;
            }

            int row = 0;
            float viewBottom = viewTop + viewHeight;
            for (; index < heights.Count && slack + LogPad + y < viewBottom && row < pane.Rows.Count; index++)
            {
                var text = pane.Rows[row];
                var rect = text.rectTransform;
                var height = heights[index];
                rect.anchoredPosition = new Vector2(0f, -(slack + LogPad + y));
                rect.sizeDelta = new Vector2(rect.sizeDelta.x, height);
                var line = _lines[index].Render(BonkipelagoSettings.LogColors);
                if (text.text != line)
                    text.text = line;
                if (!text.gameObject.activeSelf)
                    text.gameObject.SetActive(true);
                y += height;
                row++;
            }

            for (; row < pane.Rows.Count; row++)
            {
                if (pane.Rows[row].gameObject.activeSelf)
                    pane.Rows[row].gameObject.SetActive(false);
            }
        }

        private static void RefreshPane(LogPane pane)
        {
            if (pane.Viewport == null || pane.Content == null)
                return;

            var width = pane.Viewport.rect.width - LogPad * 2f;
            var viewHeight = pane.Viewport.rect.height;
            if (width < 1f || viewHeight < 1f)
                return;

            var scrollY = pane.Content.anchoredPosition.y;
            var widthStable = _dragging || Mathf.Abs(width - pane.Width) <= 0.5f;
            if (pane.Bound
                && pane.BoundCount == _lines.Count
                && widthStable
                && Mathf.Abs(viewHeight - pane.BoundView) <= 0.5f
                && (pane.Scroll == null || Mathf.Abs(scrollY - pane.AppliedY) <= 2f))
                return;

            if (_lines.Count == 0)
            {
                ShowWaiting(pane, width);
                return;
            }

            EnsureHeights(pane, width);
            EnsureRows(pane, viewHeight);
            var contentHeight = pane.Total + LogPad * 2f;
            pane.Content.sizeDelta = new Vector2(pane.Content.sizeDelta.x, contentHeight);
            var max = Mathf.Max(0f, contentHeight - viewHeight);
            var y = pane.Content.anchoredPosition.y;

            if (pane.Scroll == null)
            {
                y = max;
            }
            else if (Mathf.Abs(y - pane.AppliedY) > 2f)
            {
                pane.FollowBottom = y >= max - 2f;
                y = Mathf.Clamp(y, 0f, max);
            }
            else if (pane.FollowBottom)
            {
                y = max;
            }
            else
            {
                y = Mathf.Clamp(y, 0f, max);
                if (y >= max - 2f)
                    pane.FollowBottom = true;
            }

            if (pane.Scroll != null && pane.FollowBottom)
            {
                pane.Scroll.velocity = Vector2.zero;
                pane.Scroll.verticalNormalizedPosition = 0f;
                pane.Content.anchoredPosition = new Vector2(pane.Content.anchoredPosition.x, max);
                y = max;
            }
            else if (pane.Scroll == null)
            {
                pane.Content.anchoredPosition = new Vector2(0f, y);
                y = pane.Content.anchoredPosition.y;
            }
            else
            {
                var clamped = Mathf.Clamp(y, 0f, max);
                if (Mathf.Abs(clamped - y) > 0.5f)
                    pane.Content.anchoredPosition = new Vector2(pane.Content.anchoredPosition.x, clamped);
                y = pane.Content.anchoredPosition.y;
            }

            pane.AppliedY = y;
            pane.BoundView = viewHeight;
            pane.BoundCount = _lines.Count;
            pane.Bound = true;
            BindRows(pane, y, viewHeight);
        }

        public static void Refresh()
        {
            if (_gamePane != null)
                RefreshPane(_gamePane);
            if (_menuPane != null)
                RefreshPane(_menuPane);
        }

        public static void SetGameLogVisible(bool visible)
        {
            _logWindowGame.SetActive(visible);
            _logWindowMenu.SetActive(!visible);
            if (!visible && _menuPane != null)
            {
                _menuPane.FollowBottom = true;
                _menuPane.Bound = false;
            }
        }

        public static void SetBackgroundAlpha(float alpha, bool saveImmediately = false)
        {
            alpha = Mathf.Clamp01(alpha);
            BonkipelagoSettings.SetLogOpacity(alpha, saveImmediately);

            if (_logWindowGame != null)
            {
                var img = _logWindowGame.GetComponent<Image>();
                if (img != null)
                {
                    var c = img.color;
                    c.a = alpha;
                    img.color = c;
                }
            }

            if (_logWindowMenu != null)
            {
                var img = _logWindowMenu.GetComponent<Image>();
                if (img != null)
                {
                    var c = img.color;
                    c.a = alpha;
                    img.color = c;
                }
            }
        }

        public static void AppendLine(string line)
        {
            _lines.Add(new LogLine((LogColorRole.Text, line)));
        }
        #endregion

        private static class ResizeCursor
        {
            private const int SizeWe = 32644;
            private const int SizeNs = 32645;
            private const int SizeNwse = 32642;
            private const int SizeNesw = 32643;

            private static int _kind = -1;
            private static Texture2D[] _textures;
            private static Vector2[] _hotspots;

            public static void Clear()
            {
                Apply(false, false, false, false);
            }

            public static void Apply(bool left, bool right, bool bottom, bool top)
            {
                var horizontal = left || right;
                var vertical = bottom || top;
                int kind;
                if (!horizontal && !vertical)
                    kind = 0;
                else if (horizontal && vertical)
                    kind = (left && top) || (right && bottom) ? 3 : 4;
                else
                    kind = horizontal ? 1 : 2;
                if (kind == _kind)
                    return;
                _kind = kind;
                Show();
            }

            public static void Keep()
            {
                if (_kind > 0)
                    Show();
            }

            private static void Show()
            {
                if (_kind <= 0)
                {
                    Cursor.SetCursor(null, Vector2.zero, CursorMode.Auto);
                    return;
                }
                Ensure();
                Cursor.SetCursor(_textures[_kind], _hotspots[_kind], CursorMode.Auto);
            }

            private static void Ensure()
            {
                if (_textures != null)
                    return;
                _textures = new Texture2D[5];
                _hotspots = new Vector2[5];
                try
                {
                    Load(1, SizeWe);
                    Load(2, SizeNs);
                    Load(3, SizeNwse);
                    Load(4, SizeNesw);
                }
                catch (Exception ex)
                {
                    Bonkipelago.Log.Warning("Could not load system resize cursors: " + ex.Message);
                }
                for (int kind = 1; kind <= 4; kind++)
                {
                    if (_textures[kind] != null)
                        continue;
                    _textures[kind] = Draw(kind);
                    _hotspots[kind] = new Vector2(16f, 16f);
                }
            }

            private static void Load(int kind, int cursorId)
            {
                var handle = LoadCursor(IntPtr.Zero, new IntPtr(cursorId));
                if (handle == IntPtr.Zero || !GetIconInfo(handle, out var info))
                    return;
                try
                {
                    Texture2D texture = null;
                    var hotspot = new Vector2(info.xHotspot, info.yHotspot);
                    if (info.hbmColor != IntPtr.Zero && SizeOf(info.hbmColor, out var width, out var height))
                    {
                        var bits = ReadBits(info.hbmColor, width, height);
                        if (bits != null && HasAlpha(bits))
                            texture = FromColor(bits, width, height);
                    }
                    if (texture == null && info.hbmMask != IntPtr.Zero && SizeOf(info.hbmMask, out var maskWidth, out var maskHeight) && maskHeight >= 2)
                    {
                        var bits = ReadBits(info.hbmMask, maskWidth, maskHeight);
                        if (bits != null)
                        {
                            texture = FromMask(bits, maskWidth, maskHeight / 2);
                            ClampHotspot(ref hotspot, maskWidth, maskHeight / 2);
                        }
                    }
                    if (texture == null)
                        return;
                    if (info.hbmColor != IntPtr.Zero)
                        ClampHotspot(ref hotspot, texture.width, texture.height);
                    _textures[kind] = texture;
                    _hotspots[kind] = hotspot;
                }
                finally
                {
                    if (info.hbmColor != IntPtr.Zero)
                        DeleteObject(info.hbmColor);
                    if (info.hbmMask != IntPtr.Zero)
                        DeleteObject(info.hbmMask);
                }
            }

            private static void ClampHotspot(ref Vector2 hotspot, int width, int height)
            {
                hotspot.x = Mathf.Clamp(hotspot.x, 0f, width - 1);
                hotspot.y = Mathf.Clamp(hotspot.y, 0f, height - 1);
            }

            private static bool HasAlpha(byte[] bits)
            {
                for (int i = 3; i < bits.Length; i += 4)
                {
                    if (bits[i] != 0)
                        return true;
                }
                return false;
            }

            private static Texture2D FromColor(byte[] bits, int width, int height)
            {
                var tex = NewTexture(width, height);
                for (int y = 0; y < height; y++)
                {
                    for (int x = 0; x < width; x++)
                    {
                        int i = (y * width + x) * 4;
                        tex.SetPixel(x, height - 1 - y, new Color32(bits[i + 2], bits[i + 1], bits[i], bits[i + 3]));
                    }
                }
                tex.Apply();
                return tex;
            }

            private static Texture2D FromMask(byte[] bits, int width, int height)
            {
                var tex = NewTexture(width, height);
                for (int y = 0; y < height; y++)
                {
                    for (int x = 0; x < width; x++)
                    {
                        int and = bits[(y * width + x) * 4];
                        int xor = bits[((y + height) * width + x) * 4];
                        byte alpha = and < 128 ? (byte)255 : (byte)0;
                        byte color = xor > 128 ? (byte)255 : (byte)0;
                        if (and >= 128 && xor > 128)
                        {
                            alpha = 255;
                            color = 0;
                        }
                        tex.SetPixel(x, height - 1 - y, new Color32(color, color, color, alpha));
                    }
                }
                tex.Apply();
                return tex;
            }

            private static Texture2D Draw(int kind)
            {
                var tex = NewTexture(32, 32);
                if (kind == 1)
                    DoubleArrow(tex, new Vector2(4f, 16f), new Vector2(27f, 16f));
                else if (kind == 2)
                    DoubleArrow(tex, new Vector2(16f, 4f), new Vector2(16f, 27f));
                else if (kind == 3)
                    DoubleArrow(tex, new Vector2(6f, 6f), new Vector2(25f, 25f));
                else
                    DoubleArrow(tex, new Vector2(25f, 6f), new Vector2(6f, 25f));
                tex.Apply();
                return tex;
            }

            private static void DoubleArrow(Texture2D tex, Vector2 a, Vector2 b)
            {
                var dir = (b - a).normalized;
                var side = new Vector2(-dir.y, dir.x);
                Stroke(tex, a, b, 2, Color.black);
                Head(tex, a, dir, side, 2, Color.black);
                Head(tex, b, -dir, side, 2, Color.black);
                Stroke(tex, a, b, 0, Color.white);
                Head(tex, a, dir, side, 0, Color.white);
                Head(tex, b, -dir, side, 0, Color.white);
            }

            private static void Head(Texture2D tex, Vector2 tip, Vector2 dir, Vector2 side, int radius, Color color)
            {
                var neck = tip + dir * 8f;
                Stroke(tex, tip, neck + side * 5f, radius, color);
                Stroke(tex, tip, neck - side * 5f, radius, color);
            }

            private static void Stroke(Texture2D tex, Vector2 a, Vector2 b, int radius, Color color)
            {
                int x0 = Mathf.RoundToInt(a.x);
                int y0 = Mathf.RoundToInt(a.y);
                int x1 = Mathf.RoundToInt(b.x);
                int y1 = Mathf.RoundToInt(b.y);
                int dx = Math.Abs(x1 - x0);
                int sx = x0 < x1 ? 1 : -1;
                int dy = -Math.Abs(y1 - y0);
                int sy = y0 < y1 ? 1 : -1;
                int err = dx + dy;
                while (true)
                {
                    for (int oy = -radius; oy <= radius; oy++)
                    {
                        for (int ox = -radius; ox <= radius; ox++)
                        {
                            if (ox * ox + oy * oy <= radius * radius)
                                Plot(tex, x0 + ox, y0 + oy, color);
                        }
                    }
                    if (x0 == x1 && y0 == y1)
                        break;
                    int e2 = 2 * err;
                    if (e2 >= dy)
                    {
                        err += dy;
                        x0 += sx;
                    }
                    if (e2 <= dx)
                    {
                        err += dx;
                        y0 += sy;
                    }
                }
            }

            private static void Plot(Texture2D tex, int x, int yTop, Color color)
            {
                if ((uint)x >= (uint)tex.width || (uint)yTop >= (uint)tex.height)
                    return;
                tex.SetPixel(x, tex.height - 1 - yTop, color);
            }

            private static Texture2D NewTexture(int width, int height)
            {
                var tex = new Texture2D(width, height, TextureFormat.RGBA32, false);
                tex.filterMode = FilterMode.Point;
                tex.wrapMode = TextureWrapMode.Clamp;
                tex.hideFlags = HideFlags.HideAndDontSave;
                return tex;
            }

            private static bool SizeOf(IntPtr bitmap, out int width, out int height)
            {
                width = 0;
                height = 0;
                if (GetObject(bitmap, Marshal.SizeOf<BITMAP>(), out var bmp) == 0)
                    return false;
                width = bmp.bmWidth;
                height = bmp.bmHeight;
                return width > 0 && height > 0 && width <= 256 && height <= 512;
            }

            private static byte[] ReadBits(IntPtr bitmap, int width, int height)
            {
                var info = new BITMAPINFO
                {
                    bmiHeader = new BITMAPINFOHEADER
                    {
                        biSize = Marshal.SizeOf<BITMAPINFOHEADER>(),
                        biWidth = width,
                        biHeight = -height,
                        biPlanes = 1,
                        biBitCount = 32,
                    }
                };
                var bits = new byte[width * height * 4];
                var dc = CreateCompatibleDC(IntPtr.Zero);
                try
                {
                    if (GetDIBits(dc, bitmap, 0, (uint)height, bits, ref info, 0) == 0)
                        return null;
                }
                finally
                {
                    DeleteDC(dc);
                }
                return bits;
            }

            [StructLayout(LayoutKind.Sequential)]
            private struct ICONINFO
            {
                public int fIcon;
                public int xHotspot;
                public int yHotspot;
                public IntPtr hbmMask;
                public IntPtr hbmColor;
            }

            [StructLayout(LayoutKind.Sequential)]
            private struct BITMAP
            {
                public int bmType;
                public int bmWidth;
                public int bmHeight;
                public int bmWidthBytes;
                public ushort bmPlanes;
                public ushort bmBitsPixel;
                public IntPtr bmBits;
            }

            [StructLayout(LayoutKind.Sequential)]
            private struct BITMAPINFOHEADER
            {
                public int biSize;
                public int biWidth;
                public int biHeight;
                public short biPlanes;
                public short biBitCount;
                public int biCompression;
                public int biSizeImage;
                public int biXPelsPerMeter;
                public int biYPelsPerMeter;
                public int biClrUsed;
                public int biClrImportant;
            }

            [StructLayout(LayoutKind.Sequential)]
            private struct BITMAPINFO
            {
                public BITMAPINFOHEADER bmiHeader;
                public uint bmiColors;
            }

            [DllImport("user32.dll", EntryPoint = "LoadCursorW")]
            private static extern IntPtr LoadCursor(IntPtr hInstance, IntPtr lpCursorName);

            [DllImport("user32.dll")]
            private static extern bool GetIconInfo(IntPtr hIcon, out ICONINFO piconinfo);

            [DllImport("gdi32.dll")]
            private static extern int GetObject(IntPtr h, int c, out BITMAP pv);

            [DllImport("gdi32.dll")]
            private static extern IntPtr CreateCompatibleDC(IntPtr hdc);

            [DllImport("gdi32.dll")]
            private static extern bool DeleteDC(IntPtr hdc);

            [DllImport("gdi32.dll")]
            private static extern int GetDIBits(IntPtr hdc, IntPtr hbm, uint start, uint cLines, byte[] lpvBits, ref BITMAPINFO lpbmi, uint usage);

            [DllImport("gdi32.dll")]
            private static extern bool DeleteObject(IntPtr ho);
        }
    }

    [HarmonyPatch(typeof(Il2CppAssets.Scripts.UI.InGame.FullMap.FullMapUi), "OnEnable")]
    internal static class FullMapUiEnableLogPatch
    {
        public static void Postfix()
        {
            LogWindow.MapOpen = true;
        }
    }

    [HarmonyPatch(typeof(Il2CppAssets.Scripts.UI.InGame.FullMap.FullMapUi), "OnDisable")]
    internal static class FullMapUiDisableLogPatch
    {
        public static void Postfix()
        {
            LogWindow.MapOpen = false;
        }
    }

    [HarmonyPatch(typeof(MyButton), "Update")]
    internal static class LogEditorButtonBlockPatch
    {
        public static bool Prefix()
        {
            return !LogWindow.IsEditing();
        }
    }
}