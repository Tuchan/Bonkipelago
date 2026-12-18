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
    internal static class QuestControls
    {
        internal static void BindPages(Transform row, QuestGroup group, Action<int, GameObject> move)
        {
            var requirement = row.Find("Content/Requirement");
            var pages = requirement.Find("QuestPages");
            if (group.Count == 1 && pages == null)
                return;

            var title = requirement.Find("Text (TMP)").GetComponent<TextMeshProUGUI>();
            if (pages == null)
            {
                var rect = new GameObject("QuestPages").AddComponent<RectTransform>();
                rect.SetParent(requirement, false);
                rect.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
                rect.anchorMin = rect.anchorMax = new Vector2(1f, 0.5f);
                rect.pivot = new Vector2(1f, 0.5f);
                rect.sizeDelta = new Vector2(172f, 36f);
                rect.anchoredPosition = Vector2.zero;
                pages = rect;

                var counter = Label(pages, "Page", title, 23);
                counter.rectTransform.offsetMin = new Vector2(40, 0);
                counter.rectTransform.offsetMax = new Vector2(-40, 0);
                var source = row.Find("ClaimOverlay/ButtonNew2 (1)").GetComponent<Image>();
                foreach (int direction in new[] { -1, 1 })
                {
                    var arrow = AddButton(pages, direction < 0 ? "Previous" : "Next", source,
                        new Color(0.042f, 0.622f, 1f), new Vector2(38, 36), new Vector2(direction * 67, 0));
                    var label = Label(arrow.transform, "Arrow", title, 20);
                    label.text = direction < 0 ? "<" : ">";
                    label.rectTransform.anchoredPosition = new Vector2(0, 4);
                }
            }

            pages.gameObject.SetActive(group.Count > 1);
            title.rectTransform.offsetMax = new Vector2(group.Count > 1 ? -184 : 0, title.rectTransform.offsetMax.y);
            if (group.Count == 1)
                return;
            Bind(pages.Find("Previous").GetComponent<Button>(), -1, move);
            Bind(pages.Find("Next").GetComponent<Button>(), 1, move);
        }

        internal static void UpdatePage(Transform row, QuestGroup group)
        {
            if (group.Count > 1)
                row.Find("Content/Requirement/QuestPages/Page").GetComponent<TextMeshProUGUI>().text = $"{group.Index + 1} / {group.Count}";
        }

        private static void Bind(Button button, int direction, Action<int, GameObject> move)
        {
            button.onClick = new Button.ButtonClickedEvent();
            button.onClick.AddListener((UnityAction)(() => move(direction, button.gameObject)));
        }

        private static Button AddButton(Transform parent, string name, Image source, Color color, Vector2 size, Vector2 position)
        {
            var image = new GameObject(name).AddComponent<Image>();
            var rect = image.rectTransform;
            rect.SetParent(parent, false);
            rect.sizeDelta = size;
            rect.anchoredPosition = position;
            image.sprite = source.sprite;
            image.type = source.type;
            image.pixelsPerUnitMultiplier = source.pixelsPerUnitMultiplier;
            image.color = color;
            var button = image.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            var gameButton = image.gameObject.AddComponent<MyButtonNormal>();
            gameButton.button = button;
            gameButton.scaleOnHover = rect;
            gameButton.hoverScale = 1f;
            gameButton.background = image;
            gameButton.SetColor(color);
            return button;
        }

        private static TextMeshProUGUI Label(Transform parent, string name, TextMeshProUGUI source, float size)
        {
            var label = new GameObject(name).AddComponent<TextMeshProUGUI>();
            label.rectTransform.SetParent(parent, false);
            label.rectTransform.anchorMin = Vector2.zero;
            label.rectTransform.anchorMax = Vector2.one;
            label.rectTransform.offsetMin = label.rectTransform.offsetMax = Vector2.zero;
            label.font = source.font;
            label.fontSize = label.fontSizeMax = size;
            label.fontSizeMin = 14;
            label.enableAutoSizing = true;
            label.enableWordWrapping = false;
            label.alignment = TextAlignmentOptions.Center;
            label.raycastTarget = false;
            return label;
        }
    }
}
