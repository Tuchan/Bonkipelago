#if MELONLOADER
using Il2Cpp;
using Il2CppTMPro;
#else
using TMPro;
#endif
using UnityEngine;
using UnityEngine.UI;

namespace Bonkipelago.UI
{
    internal static class CharacterBanner
    {
        internal static void ShowReady(string character)
        {
            NotificationWindow.Show(5.5f, content =>
            {
                var name = AddPortrait(content, character);
                Heading(content, $"{name} is ready!", 31f, 37f);
                Status(content, "<size=52%>Send the remaining checks from</size>\n<size=60%>Unlocks > Characters > Finish</size>", -24f);
            }, key: $"CharacterReady/{character}");
        }

        internal static void DismissReady(string character)
        {
            NotificationWindow.Dismiss($"CharacterReady/{character}");
        }

        internal static void ShowCleared(string character)
        {
            DismissReady(character);
            NotificationWindow.Show(4.25f, content =>
            {

                var name = AddPortrait(content, character);
                Heading(content, name, 23.25f, 44f);
                Status(content, "CLEARED!", -27.25f);
            });
        }

        internal static void ShowGameReady()
        {
            NotificationWindow.Show(5.5f, content =>
            {
                AddPortrait(content, null);
                Heading(content, "Megabonk is completed!", 31f, 37f);
                Status(content, "<size=52%>Send the remaining checks from</size>\n<size=60%>Unlocks > Release</size>", -24f);
            }, key: "GameReady");
        }

        internal static void ShowGameCleared()
        {
            NotificationWindow.Dismiss("GameReady");
            NotificationWindow.Show(4.25f, content =>
            {
                AddPortrait(content, null);
                Heading(content, "Megabonk", 23.25f, 44f);
                Status(content, "COMPLETED!", -27.25f);
            });
        }

        static string AddPortrait(RectTransform content, string character)
        {
            var data = character != null && Enum.TryParse<ECharacter>(character, out var id) ? Data.CharacterData?.GetValueOrDefault(id) : null;
            var portrait = new GameObject("Portrait").AddComponent<RawImage>();
            portrait.rectTransform.SetParent(content, false);
            portrait.rectTransform.sizeDelta = new Vector2(112f, 112f);
            portrait.rectTransform.anchoredPosition = new Vector2(-204f, 0f);
            portrait.raycastTarget = false;
            portrait.texture = data != null && data.icon != null ? data.icon : Items.LogoSmallOutlineColorTexture;

            return data == null ? character : data.GetName();
        }

        static void Heading(RectTransform content, string value, float y, float size)
        {
            var heading = Label(content, "Character", 54f, y, size);
            heading.color = Color.white;
            heading.text = value;
        }

        static void Status(RectTransform content, string value, float y)
        {
            var status = Label(content, "Status", 72f, y, 48f);
            status.color = new Color(1f, 0.82f, 0.31f);
            status.text = value;
        }

        static TextMeshProUGUI Label(RectTransform content, string name, float height, float y, float size)
        {
            var text = new GameObject(name).AddComponent<TextMeshProUGUI>();
            text.rectTransform.SetParent(content, false);
            text.rectTransform.sizeDelta = new Vector2(390f, height);
            text.rectTransform.anchoredPosition = new Vector2(68f, y);
            text.alignment = TextAlignmentOptions.Center;
            text.raycastTarget = false;
            text.enableWordWrapping = false;
            text.enableAutoSizing = true;
            text.fontSizeMin = 22f;
            text.fontSizeMax = size;
            return text;
        }
    }
}
