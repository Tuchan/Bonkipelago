#if MELONLOADER
using Il2Cpp;
using Il2CppTMPro;
#else
using TMPro;
#endif
using System;
using UnityEngine;
using UnityEngine.UI;

namespace Bonkipelago.UI
{
    internal static class SettingsDialog
    {
        internal static void Show(GameObject window)
        {
            window.transform.SetAsLastSibling();
            var mouseUi = Cache.GetGameObjectWithoutError("AlwaysManagers/AlwaysUI/Canvas/MouseUI");
            if (mouseUi != null) mouseUi.transform.SetAsLastSibling();
            window.SetActive(true);
        }

        internal static RectTransform CreateFrame(string name, string heading, Vector2 size, Action onBack, out GameObject root)
        {
            var canvas = Cache.GetGameObject("AlwaysManagers/AlwaysUI/Canvas");
            var prefab = canvas == null ? null : Cache.GetChild(canvas, "W_Languages");
            root = null;
            if (prefab == null) return null;

            root = UnityEngine.Object.Instantiate(prefab, canvas.transform);
            root.name = "W_" + name;
            root.SetActive(false);
            var language = root.GetComponent<LanguageWindow>();
            if (language != null) UnityEngine.Object.Destroy(language);
            var frame = Cache.GetChild(root, "Window");
            var content = Cache.GetChild(frame, "WindowLayers/Content");
            var back = Cache.GetChild(frame, "Header/Header/B_Back")?.GetComponent<Button>();
            if (content == null || back == null)
            {
                UnityEngine.Object.Destroy(root);
                root = null;
                return null;
            }

            frame.GetComponent<RectTransform>().sizeDelta = size;
            var title = Cache.GetChild(frame, "Header/Header/T_Title");
            if (title != null) Utils.SetTextAndDisableLocalization(title.transform, heading);
            back.onClick.AddListener(onBack);

            var scroll = Cache.GetChild(content, "ScrollRect");
            if (scroll != null)
            {
                scroll.SetActive(false);
                UnityEngine.Object.Destroy(scroll);
            }

            var body = Place(content.transform, name + "Content", 0, 1, 0, 0);
            body.anchorMin = Vector2.zero;
            body.anchorMax = Vector2.one;
            body.offsetMin = Vector2.zero;
            body.offsetMax = Vector2.zero;
            body.gameObject.AddComponent<Image>().color = new Color(0.13f, 0.17f, 0.16f);
            return body;
        }

        internal static void FitRow(GameObject row)
        {
            if (row == null) return;
            var rect = row.GetComponent<RectTransform>();
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            rect.localScale = Vector3.one;
        }

        internal static Button ActionButton(RectTransform parent, string name, string text, float left, float right, float top, Color color, Action action)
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

        internal static TextMeshProUGUI Label(RectTransform parent, string name, string text, float left, float right, float top, float height, float size, Color color)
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

        internal static RectTransform Place(Transform parent, string name, float left, float right, float top, float height)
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