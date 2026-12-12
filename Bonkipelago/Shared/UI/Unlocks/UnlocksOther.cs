#if MELONLOADER
using Il2Cpp;
using Il2CppTMPro;
#else
using TMPro;
#endif
using System;
using System.Collections.Generic;
using System.Diagnostics;
using Archipelago.MultiClient.Net;
using HarmonyLib;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace Bonkipelago.UI
{
    internal sealed class UnlocksOther
    {
        private const string CardName = "BonkipelagoUnlock";
        private const int BatchMilliseconds = 3;
        private const float HeaderHeight = 40f;
        private static readonly Dictionary<int, UnlocksOther> Windows = new();
        private static readonly Dictionary<int, (UnlocksOther Window, Card Card)> Cards = new();

        private readonly UnlocksUi _ui;
        private readonly UnlocksFooter _footer;
        private readonly MyButtonTabs _tab;
        private readonly int _index;
        private readonly List<GameObject> _stock = new();
        private readonly List<Card> _cards = new();
        private readonly List<Card> _pending = new();
        private readonly List<(RectTransform Header, int Count)> _sections = new();
        private readonly GridLayoutGroup _grid;
        private readonly LayoutElement _layout;
        private readonly Dictionary<string, RenderTexture> _renders = new();
        private UnlockPreviews _previews;
        private bool _loadCatalog;
        private float _stockMinHeight;
        private LoginSuccessful _login;
        private Card _selected;
        private UnlockHintPages _hintPages;
        private bool _showing;
        private bool _showSkins;

        private sealed class Card
        {
            public readonly string Name;
            public readonly int Total;
            private readonly bool _lockedUntilReceived;
            public RawImage Checkmark;
            public RectTransform Progress;
            public readonly List<Card> Incoming = new();
            public Card Up, Down, Left, Right;
            public int Id;
            public UnlockContainer Container;
            public Button Button;
            public Vector2 Position;

            public Card(string name, int total)
            {
                Name = name;
                Total = total;
                _lockedUntilReceived = name is not ("Progressive - Fog" or ItemNames.WeaponSlot or ItemNames.TomeSlot
                        or ItemNames.LegacyWeaponSlot or ItemNames.LegacyTomeSlot)
                    && !name.StartsWith("Filler - ", StringComparison.Ordinal)
                    && !name.StartsWith("Trap - ", StringComparison.Ordinal);
            }

            public bool Locked(int received) => _lockedUntilReceived && received == 0;

            public bool Complete(int received) => Total > 0 && received >= Total;

            public string Status(int received)
            {
                if (Total <= 0) return $"{received} received";
                if (!_lockedUntilReceived || Total > 1) return $"{received}/{Total} received";
                return Locked(received) ? "Locked" : "Received";
            }

            public GameObject Object => Container.gameObject;
        }

        private UnlocksOther(UnlocksUi ui, UnlocksFooter footer, MyButtonTabs tab, int index)
        {
            _ui = ui;
            _grid = ui.contentParent.GetComponent<GridLayoutGroup>();
            _layout = ui.contentParent.GetComponent<LayoutElement>();
            _footer = footer;
            _tab = tab;
            _index = index;
        }

        internal static void Install(UnlocksUi ui)
        {
            if (Windows.ContainsKey(ui.GetInstanceID())) return;
            var navigation = ui.tabButtons;
            var buttons = navigation?.buttons;
            var footer = UnlocksTab.GetFooter(ui);
            if (buttons == null || buttons.Length == 0 || footer == null || ui.unlockContainerPrefab == null) return;

            var source = buttons[0];
            var tab = UnityEngine.Object.Instantiate(source.gameObject, source.transform.parent, false).GetComponent<MyButtonTabs>();
            tab.name = "B_OtherUnlocks";
            tab.associatedContent = null;
            tab.Deselect(source);
            Utils.SetTextAndDisableLocalization(tab.text.transform, "Other");
            var sizer = tab.text.GetComponent<TextSizer>();
            sizer?.Refresh();
            sizer?.Recalculate();
            LayoutRebuilder.ForceRebuildLayoutImmediate(tab.GetComponent<RectTransform>());
            LayoutRebuilder.ForceRebuildLayoutImmediate(tab.transform.parent.GetComponent<RectTransform>());

            var window = new UnlocksOther(ui, footer, tab, buttons.Length);
            Windows.Add(ui.GetInstanceID(), window);

            var all = new Il2CppReferenceArray<MyButtonTabs>(buttons.Length + 1);
            for (var i = 0; i < buttons.Length; i++)
                all[i] = buttons[i];
            all[window._index] = tab;
            navigation.buttons = all;

            var button = tab.GetButton();
            button.onClick = new Button.ButtonClickedEvent();
            button.onClick.AddListener((UnityAction)(() =>
            {
                tab.PlaySfx();
                navigation.ButtonPressed(window._index);
            }));
        }

        internal static bool ChangeTab(UnlocksUi ui, int index)
        {
            if (!Windows.TryGetValue(ui.GetInstanceID(), out var window)) return false;
            if (window._index == index)
            {
                window.Show();
                return true;
            }
            window.Hide();
            return false;
        }

        internal static void Remove(UnlocksUi ui)
        {
            if (Windows.Remove(ui.GetInstanceID(), out var window))
                window.ClearCards(false);
        }

        internal static bool Refresh(UnlocksUi ui)
        {
            if (!IsShowing(ui, out var window)) return false;
            window.RefreshCards();
            return true;
        }

        internal static void RefreshFogIcons(Texture2D icon)
        {
            foreach (var window in Windows.Values)
            {
                foreach (var card in window._cards)
                {
                    if (card.Container != null && UnlockPreviews.IsFogItem(card.Name))
                        card.Container.icon.texture = icon;
                }
                if (window._selected != null && UnlockPreviews.IsFogItem(window._selected.Name))
                    window._footer.unlockContainer.icon.texture = icon;
            }
        }

        internal static bool RefreshFooter(UnlocksUi ui)
        {
            if (!IsShowing(ui, out var window)) return false;
            window.ShowSelection();
            return true;
        }

        internal static bool IsShowing(UnlocksUi ui) => IsShowing(ui, out _);

        private static bool IsShowing(UnlocksUi ui, out UnlocksOther window)
        {
            return Windows.TryGetValue(ui.GetInstanceID(), out window) && window._showing;
        }

        internal static bool SelectCard(UnlockContainer container)
        {
            if (container.name != CardName || !Cards.TryGetValue(container.GetInstanceID(), out var data))
                return false;
            data.Window.Select(data.Card);
            return true;
        }

        private void Show()
        {
            if (!_showing)
            {
                var content = _ui.contentParent;
                for (var i = 0; i < content.childCount; i++)
                {
                    var child = content.GetChild(i).gameObject;
                    if (!child.activeSelf || child.name == CardName) continue;
                    _stock.Add(child);
                    child.SetActive(false);
                }
                _stockMinHeight = _layout.minHeight;
                _grid.enabled = false;
                _showing = true;
            }
            UnlocksTab.selectedUnlockable = null;
            _selected = null;
            _hintPages?.Hide();
            UnlocksTab.ClearFooter(_footer);
            RefreshCards(true);
            var scroll = Cache.GetComponent<ScrollRect>(_ui.contentParent.parent);
            if (scroll != null) scroll.verticalNormalizedPosition = 1f;
        }

        private void Hide()
        {
            if (!_showing) return;
            _showing = false;
            _selected = null;
            _hintPages?.Hide();
            foreach (var card in _cards)
                if (card.Container != null) card.Object.SetActive(false);
            ReleasePreviews();
            foreach (var section in _sections)
                section.Header.gameObject.SetActive(false);
            _layout.minHeight = _stockMinHeight;
            _grid.enabled = true;
            foreach (var child in _stock)
                if (child != null) child.SetActive(true);
            _stock.Clear();
            UnlocksTab.ClearFooter(_footer);
        }

        private void RefreshCards(bool opening = false)
        {
            var login = Network.currentLogin;
            var showSkins = BonkipelagoSettings.ShowSkinsInUnlocks;
            var changed = !ReferenceEquals(_login, login) || _showSkins != showSkins;
            if (changed)
            {
                ClearCards(true);
                UnlocksTab.ClearFooter(_footer);
                _login = login;
                _showSkins = showSkins;
                _loadCatalog = login != null;
            }

            HintCache.EnsureHintsFetched();
            foreach (var card in _cards)
            {
                if (card.Container == null) continue;
                if (opening) card.Object.SetActive(true);
                RefreshCard(card);
            }
            if (_loadCatalog) return;
            if (opening || changed) LayoutCards();
            if (_selected == null) ShowSelection();
        }

        private static void RefreshCard(Card card)
        {
            var received = SessionCache.ItemCount(card.Name);
            var complete = card.Complete(received);
            var locked = card.Locked(received);
            UnlocksTab.SetLocked(card.Object, locked);
            UnlocksTab.ShowHintIcon(card.Object, !complete && HintCache.PendingHintTexts(card.Name).Count > 0);
            if (complete && card.Checkmark == null)
                card.Checkmark = CreateCheckmark(card.Container);
            if (card.Checkmark != null)
                card.Checkmark.gameObject.SetActive(complete);

            var showProgress = !locked && !complete && card.Total > 0;
            if (showProgress && card.Progress == null)
                card.Progress = CreateProgressBar(card.Container.transform);
            if (card.Progress != null)
            {
                card.Progress.parent.gameObject.SetActive(showProgress);
                if (showProgress)
                    card.Progress.localScale = new Vector3((float)received / card.Total, 1, 1);
            }
        }

        private static RawImage CreateCheckmark(UnlockContainer container)
        {
            var source = Cache.FindChild(container.transform, "ActivationToggle/ToggleIcon").GetComponent<RawImage>();
            var check = UnityEngine.Object.Instantiate(source, container.transform, false);
            check.name = "I_Complete";
            check.raycastTarget = false;
            var rect = check.rectTransform;
            rect.anchorMin = rect.anchorMax = Vector2.one;
            rect.sizeDelta = new Vector2(36, 36);
            rect.anchoredPosition = new Vector2(-21, -21);
            return check;
        }

        private static RectTransform CreateProgressBar(Transform parent)
        {
            var track = new GameObject("UnlockProgress").AddComponent<Image>();
            track.raycastTarget = false;
            track.color = new Color(0.06f, 0.07f, 0.06f, 0.95f);
            var rect = track.rectTransform;
            rect.SetParent(parent, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.right;
            rect.offsetMin = new Vector2(8, 8);
            rect.offsetMax = new Vector2(-8, 18);

            var fill = new GameObject("Progress").AddComponent<Image>();
            fill.raycastTarget = false;
            fill.color = new Color(0.796f, 1f, 0f);
            var bar = fill.rectTransform;
            bar.SetParent(rect, false);
            bar.pivot = new Vector2(0, 0.5f);
            bar.anchorMin = Vector2.zero;
            bar.anchorMax = Vector2.one;
            bar.offsetMin = new Vector2(2, 2);
            bar.offsetMax = new Vector2(-2, -2);
            return bar;
        }

        internal static void Tick()
        {
            foreach (var window in Windows.Values)
            {
                if (!window._showing || (!window._loadCatalog && window._pending.Count == 0)) continue;
                if (window._ui == null || !window._ui.isActiveAndEnabled)
                {
                    window.ReleasePreviews();
                    continue;
                }
                try
                {
                    window.LoadBatch();
                }
                catch (Exception error)
                {
                    window._pending.Clear();
                    window.ReleasePreviews();
                    Log.Error("Could not load Other unlocks: " + error);
                }
            }
        }

        private void LoadBatch()
        {
            var timer = Stopwatch.StartNew();
            if (_loadCatalog)
            {
                _loadCatalog = false;
                foreach (var section in UnlockItemCatalog.Read(_login.SlotData, Network.UsesLegacyItemNames, _showSkins))
                {
                    _sections.Add((CreateHeader(section.Title), section.Items.Count));
                    foreach (var item in section.Items)
                        _cards.Add(new Card(item.Key, item.Value));
                }
                _pending.AddRange(_cards);
                LayoutCards();
                if (_cards.Count == 0) ShowSelection();
                if (_pending.Count == 0 || timer.ElapsedMilliseconds >= BatchMilliseconds) return;
            }

            _previews ??= new UnlockPreviews(_showSkins, _renders);
            var content = _ui.contentParent.GetComponent<RectTransform>();
            var top = content.anchoredPosition.y - _grid.cellSize.y;
            var bottom = content.anchoredPosition.y + content.parent.GetComponent<RectTransform>().rect.height;
            while (_pending.Count > 0 && timer.ElapsedMilliseconds < BatchMilliseconds)
            {
                int index = _pending.FindIndex(c => c.Position.y >= top && c.Position.y < bottom);
                if (index < 0) index = 0;
                var card = _pending[index];
                _pending.RemoveAt(index);
                CreateCard(card, _previews.Get(card.Name));
            }
            if (_pending.Count == 0)
            {
                ReleasePreviews();
                Cache.GetComponent<Window>(_ui.gameObject)?.FindAllButtonsInWindow();
            }
        }

        private void ReleasePreviews()
        {
            _previews?.Dispose();
            _previews = null;
        }

        private RectTransform CreateHeader(string title)
        {
            var label = new GameObject("OtherHeader - " + title).AddComponent<TextMeshProUGUI>();
            var rect = label.rectTransform;
            rect.SetParent(_ui.contentParent, false);
            label.font = _footer.t_unlockName.font;
            label.fontSize = 24;
            label.fontStyle = FontStyles.UpperCase;
            label.alignment = TextAlignmentOptions.Left;
            label.color = new Color(0.269f, 0.889f, 1f);
            label.raycastTarget = false;
            label.text = title;
            return rect;
        }

        private void CreateCard(Card card, Texture texture)
        {
            var go = UnityEngine.Object.Instantiate(_ui.unlockContainerPrefab, _ui.contentParent, false);
            go.name = CardName;
            var container = go.GetComponent<UnlockContainer>();
            container.unlockable = null;
            container.activationToggle?.SetActive(false);
            container.unactivatedOverlay?.SetActive(false);
            container.notPurchasedOverlay?.SetActive(false);
            container.alert?.SetActive(false);
            if (container.fullReleaseOnly != null) container.fullReleaseOnly.gameObject.SetActive(false);

            var icon = container.icon;
            icon.enabled = true;
            icon.texture = texture;
            icon.color = Color.white;
            if (texture != null && texture.TryCast<RenderTexture>() != null)
            {
                icon.rectTransform.offsetMin = Vector2.zero;
                icon.rectTransform.offsetMax = Vector2.zero;
            }

            var button = go.GetComponent<Button>();
            card.Container = container;
            card.Button = button;
            card.Id = container.GetInstanceID();
            Cards.Add(card.Id, (this, card));

            button.onClick = new Button.ButtonClickedEvent();
            button.onClick.AddListener((UnityAction)(() =>
            {
                go.GetComponent<MyButton>()?.PlaySfx();
                Select(card);
            }));
            PositionCard(card);
            LinkCard(card);
            if (card == _cards[0]) LinkTab();
            foreach (var neighbor in card.Incoming)
                if (neighbor.Button != null) LinkCard(neighbor);
            RefreshCard(card);
            Cache.FindChild(go.transform, "UnavailableOverlay").GetComponent<Image>().raycastTarget = false;
            go.SetActive(true);
        }

        private void ClearCards(bool destroy)
        {
            _selected = null;
            if (destroy) _hintPages?.Hide();
            ReleasePreviews();
            _pending.Clear();
            foreach (var card in _cards)
            {
                if (card.Id != 0) Cards.Remove(card.Id);
                if (!destroy || card.Container == null) continue;
                card.Object.SetActive(false);
                UnityEngine.Object.Destroy(card.Object);
            }
            _cards.Clear();
            if (destroy)
            {
                foreach (var section in _sections)
                {
                    section.Header.gameObject.SetActive(false);
                    UnityEngine.Object.Destroy(section.Header.gameObject);
                }
            }
            _sections.Clear();
            foreach (var texture in _renders.Values)
                UnityEngine.Object.Destroy(texture);
            _renders.Clear();
        }

        private void LayoutCards()
        {
            var content = _ui.contentParent.GetComponent<RectTransform>();
            var cell = _grid.cellSize;
            var spacing = _grid.spacing;
            var padding = _grid.padding;
            float width = content.rect.width - padding.horizontal;
            int columns = Mathf.Max(1, Mathf.FloorToInt((width + spacing.x) / (cell.x + spacing.x)));
            float y = padding.top;
            int first = 0;
            var rows = new List<(int Start, int Count)>();
            foreach (var (header, count) in _sections)
            {
                header.gameObject.SetActive(true);
                header.SetInsetAndSizeFromParentEdge(RectTransform.Edge.Left, padding.left, width);
                header.SetInsetAndSizeFromParentEdge(RectTransform.Edge.Top, y, HeaderHeight);
                y += HeaderHeight;
                int end = first + count;
                while (first < end)
                {
                    int length = Math.Min(columns, end - first);
                    rows.Add((first, length));
                    for (int col = 0; col < length; col++)
                    {
                        var card = _cards[first + col];
                        card.Position = new Vector2(padding.left + col * (cell.x + spacing.x), y);
                        card.Incoming.Clear();
                        if (card.Container != null) PositionCard(card);
                    }
                    first += length;
                    y += cell.y + spacing.y;
                }
            }
            _layout.minHeight = y + padding.bottom - (rows.Count > 0 ? spacing.y : 0);
            LayoutRebuilder.ForceRebuildLayoutImmediate(content);
            LinkTab();
            Card At(int row, int column)
            {
                if (row < 0 || row >= rows.Count) return null;
                var (start, count) = rows[row];
                return _cards[start + Math.Min(column, count - 1)];
            }

            for (int row = 0; row < rows.Count; row++)
            {
                var (start, count) = rows[row];
                for (int col = 0; col < count; col++)
                {
                    var card = _cards[start + col];
                    card.Up = At(row - 1, col);
                    card.Down = At(row + 1, col);
                    card.Left = col > 0 ? _cards[start + col - 1] : null;
                    card.Right = col + 1 < count ? _cards[start + col + 1] : null;
                    card.Up?.Incoming.Add(card);
                    card.Down?.Incoming.Add(card);
                    card.Left?.Incoming.Add(card);
                    card.Right?.Incoming.Add(card);
                    if (card.Button != null) LinkCard(card);
                }
            }
            if (_pending.Count == 0)
                Cache.GetComponent<Window>(_ui.gameObject)?.FindAllButtonsInWindow();
        }

        private void PositionCard(Card card)
        {
            var rect = card.Container.GetComponent<RectTransform>();
            var cell = _grid.cellSize;
            rect.SetInsetAndSizeFromParentEdge(RectTransform.Edge.Left, card.Position.x, cell.x);
            rect.SetInsetAndSizeFromParentEdge(RectTransform.Edge.Top, card.Position.y, cell.y);
        }

        private void LinkTab()
        {
            var tab = _tab.GetButton();
            var navigation = tab.navigation;
            navigation.selectOnDown = _cards.Count > 0 ? _cards[0].Button : null;
            tab.navigation = navigation;
        }

        private void LinkCard(Card card)
        {
            var nav = card.Button.navigation;
            nav.mode = Navigation.Mode.Explicit;
            nav.selectOnUp = card.Up == null ? _tab.GetButton() : card.Up.Button;
            nav.selectOnDown = card.Down?.Button;
            nav.selectOnLeft = card.Left?.Button;
            nav.selectOnRight = card.Right?.Button;
            card.Button.navigation = nav;
        }

        private void Select(Card card)
        {
            if (!_showing || !card.Object.activeInHierarchy) return;
            _selected = card;
            ShowSelection();
            Utils.SelectElement(card.Object);
        }

        private void ShowSelection()
        {
            if (_selected == null)
            {
                if (_cards.Count == 0 && !_loadCatalog)
                {
                    var message = Network.currentLogin == null ? "Connect to Archipelago to view these unlocks." : "No extra unlocks in this seed.";
                    Utils.SetTextAndDisableLocalization(_footer.t_unlockName.transform, message);
                }
                return;
            }

            var card = _selected;
            var received = SessionCache.ItemCount(card.Name);
            var pending = HintCache.PendingHintTexts(card.Name);
            var complete = card.Complete(received);
            Utils.SetTextAndDisableLocalization(_footer.t_unlockName.transform, card.Name);
            _footer.t_unlockDescription.gameObject.SetActive(true);
            UnlocksTab.SetFooterDescription(_footer, card.Status(received));
            var canHint = HintCache.HintsBulkFetched && (card.Total > 0 ? received + pending.Count < card.Total : pending.Count == 0);
            UnlocksTab.SetHintButton(_footer, canHint, card.Name, card.Object);
            if (!complete && pending.Count > 0)
            {
                _hintPages ??= new UnlockHintPages(_footer);
                _hintPages.Show(card.Name, pending);
            }
            else
            {
                var detail = complete ? HintCache.GetUnlockDescriptionText(card.Name, true) : HintCache.NotHintedText;
                if (string.IsNullOrEmpty(detail))
                    _hintPages?.Hide();
                else
                {
                    _hintPages ??= new UnlockHintPages(_footer);
                    _hintPages.Show(card.Name, detail);
                }
            }

            var icon = _footer.unlockContainer.icon;
            icon.gameObject.SetActive(true);
            icon.enabled = true;
            icon.color = Color.white;
            icon.texture = card.Container.icon.texture;
        }
    }

    [HarmonyPatch(typeof(UnlocksUi), "OnTabSelected")]
    internal static class UnlocksOtherTabPatch
    {
        public static bool Prefix(UnlocksUi __instance, int index) => !UnlocksOther.ChangeTab(__instance, index);
    }

    [HarmonyPatch(typeof(UnlocksUi), "OnDestroy")]
    internal static class UnlocksOtherDestroyPatch
    {
        public static void Prefix(UnlocksUi __instance) => UnlocksOther.Remove(__instance);
    }
}
