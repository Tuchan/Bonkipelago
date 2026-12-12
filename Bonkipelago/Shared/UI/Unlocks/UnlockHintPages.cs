#if MELONLOADER
using Il2Cpp;
using Il2CppTMPro;
#else
using TMPro;
#endif
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace Bonkipelago.UI
{
    internal sealed class UnlockHintPages
    {
        private readonly TextMeshProUGUI _title;
        private readonly TextMeshProUGUI _hint;
        private readonly TextMeshProUGUI _counter;
        private readonly RectTransform _controls;
        private readonly Vector4 _margin;
        private readonly float _titleSize;
        private readonly float _maxSize;
        private readonly bool _autoSize;
        private readonly bool _wrap;
        private int _pages;
        private string _item;

        internal UnlockHintPages(UnlocksFooter footer)
        {
            _title = footer.t_unlockName.GetComponent<TextMeshProUGUI>();
            _margin = _title.margin;
            _titleSize = _title.fontSize;
            _maxSize = _title.fontSizeMax;
            _autoSize = _title.enableAutoSizing;
            _wrap = _title.enableWordWrapping;

            _hint = Label("HintText", _title.transform.parent, 26);
            _hint.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            _hint.rectTransform.offsetMin = new Vector2(0, -6);
            _hint.rectTransform.offsetMax = new Vector2(0, -70);
            _hint.alignment = TextAlignmentOptions.TopLeft;
            _hint.overflowMode = TextOverflowModes.Page;

            _controls = new GameObject("HintPages").AddComponent<RectTransform>();
            _controls.SetParent(_title.transform.parent, false);
            _controls.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            _controls.anchorMin = _controls.anchorMax = new Vector2(1, 1);
            _controls.pivot = new Vector2(1, 0.5f);
            _controls.sizeDelta = new Vector2(172, 36);
            _controls.anchoredPosition = new Vector2(0, -_title.rectTransform.rect.height / 2);
            _counter = Label("Page", _controls, 23);
            _counter.rectTransform.offsetMin = new Vector2(40, 0);
            _counter.rectTransform.offsetMax = new Vector2(-40, 0);
            _counter.enableAutoSizing = true;
            _counter.fontSizeMax = 23;
            _counter.fontSizeMin = 14;
            _counter.enableWordWrapping = false;
            var buttonImage = footer.buyButton.GetComponent<Image>();
            AddArrow(buttonImage, "PreviousHint", "<", -1);
            AddArrow(buttonImage, "NextHint", ">", 1);
        }

        private TextMeshProUGUI Label(string name, Transform parent, float size)
        {
            var label = new GameObject(name).AddComponent<TextMeshProUGUI>();
            label.rectTransform.SetParent(parent, false);
            label.rectTransform.anchorMin = Vector2.zero;
            label.rectTransform.anchorMax = Vector2.one;
            label.rectTransform.offsetMin = label.rectTransform.offsetMax = Vector2.zero;
            label.font = _title.font;
            label.fontSize = size;
            label.alignment = TextAlignmentOptions.Center;
            label.raycastTarget = false;
            return label;
        }

        private void AddArrow(Image source, string name, string text, int direction)
        {
            var image = new GameObject(name).AddComponent<Image>();
            var rect = image.rectTransform;
            rect.SetParent(_controls, false);
            rect.sizeDelta = new Vector2(38, 36);
            rect.anchoredPosition = new Vector2(direction * 67, 0);
            image.sprite = source.sprite;
            image.type = source.type;
            image.pixelsPerUnitMultiplier = source.pixelsPerUnitMultiplier;
            image.color = new Color(0.042f, 0.622f, 1f);
            var button = image.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            button.onClick.AddListener((UnityAction)(() => Display(_hint.pageToDisplay + direction)));
            var label = Label("Arrow", rect, 20);
            label.text = text;
            label.rectTransform.anchoredPosition = new Vector2(0, 4);
        }

        internal void Show(string item, List<string> hints)
        {
            var text = string.Join(hints.Count > 2 ? "<page>" : "\n", hints);
            var separateHints = hints.Count == 2 ? string.Join("<page>", hints) : null;
            Show(item, text, separateHints);
        }

        internal void Show(string item, string text, string separateHints = null)
        {
            var page = _item == item ? _hint.pageToDisplay : 1;
            _item = item;
            _hint.gameObject.SetActive(true);
            _hint.text = text;
            _hint.ForceMeshUpdate();
            if (separateHints != null && _hint.textInfo.pageCount > 1)
            {
                _hint.text = separateHints;
                _hint.ForceMeshUpdate();
            }
            _pages = Math.Max(1, _hint.textInfo.pageCount);
            SetControls(_pages > 1);
            Display(Math.Min(page, _pages));
        }

        private void Display(int page)
        {
            page = (page - 1 + _pages) % _pages + 1;
            _hint.pageToDisplay = page;
            _counter.text = $"{page} / {_pages}";
        }

        private void SetControls(bool visible)
        {
            _controls.gameObject.SetActive(visible);
            _title.margin = visible ? new Vector4(_margin.x, _margin.y, _controls.rect.width + 12, _margin.w) : _margin;
            _title.enableWordWrapping = !visible && _wrap;
            _title.enableAutoSizing = visible || _autoSize;
            _title.fontSizeMax = visible ? _titleSize : _maxSize;
            if (!visible) _title.fontSize = _titleSize;
        }

        internal void Hide()
        {
            if (_item == null) return;
            _item = null;
            _hint.gameObject.SetActive(false);
            SetControls(false);
        }
    }
}
