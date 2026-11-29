#if MELONLOADER
using Il2Cpp;
using Il2CppTMPro;
using Il2CppAssets.Scripts.Saves___Serialization.Progression.Achievements;
using Il2CppAssets.Scripts.UI.HUD;
using GameAchievementPopup = Il2Cpp.AchievementPopup;
#else
using TMPro;
using Assets.Scripts.Saves___Serialization.Progression.Achievements;
using Assets.Scripts.UI.HUD;
using GameAchievementPopup = AchievementPopup;
#endif
using System.Collections;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;

namespace Bonkipelago
{
    internal static class AchievementPopup
    {
        internal readonly struct PopupLine
        {
            public readonly string Title;
            public readonly string Description;

            public PopupLine(string title, string description)
            {
                Title = title;
                Description = description;
            }
        }

        internal static readonly Dictionary<string, PopupLine> PopupText = new();
        static int _popupId;
        static int _trapSounds;
        static AudioClip _greedLaugh;

        public static void ShowAchievement(string title, string description, Texture icon, bool playCheer = true)
        {
            if (!Network.ItemPopupsReady)
                return;

            var achievement = ScriptableObject.CreateInstance<MyAchievement>();
            var key = "popup_" + (++_popupId);
            achievement.internalName = key;
            achievement.icon = icon != null ? icon : Items.LogoSmallOutlineColorTexture;
            PopupText[key] = new PopupLine(title ?? "", description ?? "");

            if (playCheer)
                ApplyAchievementPopupSound();
            else
                PlayTrapSound();
            var achievementPopup = Cache.GetComponent<GameAchievementPopup>(Cache.GetGameObject("AlwaysManagers/AlwaysUI/Canvas/AchievementPopup/"));
            achievementPopup.OnAchievementUnlocked(achievement);
        }

        static void PlayTrapSound()
        {
            SilenceAchievementSound();
            if (_trapSounds == 0)
            {
                var clip = GreedLaugh();
                if (clip != null && AudioManager.Instance != null)
                    AudioManager.Instance.PlaySfx(clip);
            }
            _trapSounds++;
            Loader.StartCoroutine(RestoreAchievementSound(BonkipelagoSettings.ItemPopupFade));
        }

        static AudioClip GreedLaugh()
        {
            if (_greedLaugh != null)
                return _greedLaugh;
            var clips = Cache.FindAllObjects<AudioClip>();
            for (int i = 0; i < clips.Length; i++)
            {
                var clip = clips[i];
                if (clip != null && clip.name == "GreedActivate")
                {
                    _greedLaugh = clip;
                    break;
                }
            }
            return _greedLaugh;
        }

        static void SilenceAchievementSound()
        {
            var popupObject = Cache.GetGameObjectWithoutError("AlwaysManagers/AlwaysUI/Canvas/AchievementPopup/");
            if (popupObject == null)
                return;
            var sfx = popupObject.GetComponent<RandomSfx>();
            var source = popupObject.GetComponent<AudioSource>();
            sfx.Stop();
            source.Stop();
            sfx.enabled = false;
            source.enabled = false;
        }

        static IEnumerator RestoreAchievementSound(float delay)
        {
            if (delay > 0f)
                yield return new WaitForSecondsRealtime(delay);
            _trapSounds--;
            if (_trapSounds <= 0)
                ApplyAchievementPopupSound();
        }

        public static void ApplyAchievementPopupSound()
        {
            var popupObject = Cache.GetGameObjectWithoutError("AlwaysManagers/AlwaysUI/Canvas/AchievementPopup/");
            if (popupObject == null)
                return;

            bool on = BonkipelagoSettings.ItemPopupSoundEnabled;
            var sfx = popupObject.GetComponent<RandomSfx>();
            var source = popupObject.GetComponent<AudioSource>();
            if (!on)
            {
                sfx.Stop();
                source.Stop();
            }
            sfx.enabled = on;
            source.enabled = on;
        }
    }

    [HarmonyPatch(typeof(TextSizer), "Recalculate")]
    internal static class AchievementPopupTextFit
    {
        private const float TitleMaxHeight = 68f;
        private const float DescriptionMaxHeight = 36f;
        private const float TitleFont = 22f;
        private const float DescriptionFont = 18f;
        private const float MinFont = 12f;

        private static int _titleSizerId;
        private static int _descriptionSizerId;
        private static bool _fitting;

        public static void Postfix(TextSizer __instance)
        {
            if (_fitting)
                return;

            int id = __instance.GetInstanceID();
            if (id != _titleSizerId && id != _descriptionSizerId)
            {
                if (_titleSizerId != 0 && _descriptionSizerId != 0)
                    return;

                var popup = __instance.GetComponentInParent<GameAchievementPopup>();
                if (popup == null)
                    return;
                if (__instance.gameObject == popup.t_title.gameObject)
                    _titleSizerId = id;
                else if (__instance.gameObject == popup.t_description.gameObject)
                    _descriptionSizerId = id;
                else
                    return;
            }

            var text = __instance.GetComponent<TextMeshProUGUI>();
            bool title = id == _titleSizerId;
            _fitting = true;
            Fit(text, title ? TitleFont : DescriptionFont, title ? TitleMaxHeight : DescriptionMaxHeight);
            LayoutRebuilder.ForceRebuildLayoutImmediate(text.transform.parent.GetComponent<RectTransform>());
            _fitting = false;
        }

        private static void Fit(TextMeshProUGUI text, float maxFont, float maxHeight)
        {
            float width = text.rectTransform.sizeDelta.x;
            if (width < 1f)
                width = 238f;

            text.enableAutoSizing = false;
            text.enableWordWrapping = true;
            text.overflowMode = TextOverflowModes.Ellipsis;
            text.fontSize = maxFont;

            float preferred = text.GetPreferredValues(width, 0f).y;
            if (preferred > maxHeight)
            {
                float lo = MinFont;
                float hi = maxFont;
                for (int i = 0; i < 6; i++)
                {
                    float mid = (lo + hi) * 0.5f;
                    text.fontSize = mid;
                    preferred = text.GetPreferredValues(width, 0f).y;
                    if (preferred > maxHeight)
                        hi = mid;
                    else
                        lo = mid;
                }
                text.fontSize = lo;
                preferred = text.GetPreferredValues(width, 0f).y;
                if (preferred > maxHeight)
                    preferred = maxHeight;
            }

            var size = text.rectTransform.sizeDelta;
            text.rectTransform.sizeDelta = new Vector2(size.x, preferred);
        }
    }

    [HarmonyPatch(typeof(GameAchievementPopup), nameof(GameAchievementPopup.OnAchievementUnlocked))]
    internal static class AchievementPopupCorner
    {
        static readonly Queue<MyAchievement> Pending = new();
        static bool _playing;

        public static bool Prefix(GameAchievementPopup __instance, MyAchievement achievement)
        {
            if (!Network.ItemPopupsReady)
            {
                __instance.isAnimating = true;
                return false;
            }

            __instance.isAnimating = true;
            Pending.Enqueue(achievement);
            if (_playing)
                return false;
            _playing = true;
            Loader.StartCoroutine(Show(__instance));
            return false;
        }

        public static void Postfix(GameAchievementPopup __instance)
        {
            if (!Network.ItemPopupsReady && !_playing)
                __instance.isAnimating = false;
        }

        public static void Park()
        {
            var popupObject = Cache.GetGameObjectWithoutError("AlwaysManagers/AlwaysUI/Canvas/AchievementPopup/");
            if (popupObject == null)
                return;
            Park(popupObject.GetComponent<GameAchievementPopup>());
        }

        internal static void Park(GameAchievementPopup popup)
        {
            if (popup.isAnimating)
                return;
            var rect = popup.content;
            var corner = BonkipelagoSettings.ItemPopupCorner;
            Place(rect, corner);
            rect.anchoredPosition = Hidden(popup.contentHeight, corner);
        }

        static IEnumerator Show(GameAchievementPopup popup)
        {
            var content = popup.content;
            try
            {
                while (Pending.Count > 0)
                {
                    var achievement = Pending.Dequeue();
                    var corner = BonkipelagoSettings.ItemPopupCorner;
                    var hidden = Hidden(popup.contentHeight, corner);
                    Place(content, corner);
                    content.anchoredPosition = hidden;
                    content.gameObject.SetActive(true);
                    popup.icon.texture = achievement.GetIcon();
                    popup.t_title.text = achievement.GetDisplayName();
                    popup.t_description.text = achievement.GetUnlockRequirement();
                    popup.sfx.Play(0f, 1f);
                    var fade = BonkipelagoSettings.ItemPopupFade;
                    var stay = BonkipelagoSettings.ItemPopupStay;
                    var slideIn = Slide(content, hidden, Vector2.zero, fade);
                    while (slideIn.MoveNext())
                        yield return slideIn.Current;
                    if (stay > 0f)
                        yield return new WaitForSeconds(stay);
                    var slideOut = Slide(content, Vector2.zero, hidden, fade);
                    while (slideOut.MoveNext())
                        yield return slideOut.Current;
                }
            }
            finally
            {
                content.gameObject.SetActive(false);
                if (Pending.Count > 0)
                {
                    Loader.StartCoroutine(Show(popup));
                }
                else
                {
                    _playing = false;
                    popup.isAnimating = false;
                }
            }
        }

        static void Place(RectTransform rect, PopupCorner corner)
        {
            bool right = corner == PopupCorner.TopRight || corner == PopupCorner.BottomRight;
            bool bottom = corner == PopupCorner.BottomLeft || corner == PopupCorner.BottomRight;
            var anchor = new Vector2(right ? 1f : 0f, bottom ? 0f : 1f);
            rect.anchorMin = anchor;
            rect.anchorMax = anchor;
            rect.pivot = anchor;
        }

        static Vector2 Hidden(float height, PopupCorner corner)
        {
            bool bottom = corner == PopupCorner.BottomLeft || corner == PopupCorner.BottomRight;
            return new Vector2(0f, bottom ? -height : height);
        }

        static IEnumerator Slide(RectTransform rect, Vector2 from, Vector2 to, float duration)
        {
            if (duration <= 0f)
            {
                rect.anchoredPosition = to;
                yield break;
            }

            float t = 0f;
            while (t < duration)
            {
                t += Time.deltaTime;
                float u = Mathf.Clamp01(t / duration);
                rect.anchoredPosition = Vector2.Lerp(from, to, EaseInOutQuad(u));
                yield return null;
            }
            rect.anchoredPosition = to;
        }

        static float EaseInOutQuad(float t)
        {
            if (t < 0.5f)
                return 2f * t * t;
            return -2f * t * t + 4f * t - 1f;
        }
    }

    [HarmonyPatch(typeof(GameAchievementPopup), "Start")]
    internal static class AchievementPopupCornerPark
    {
        public static void Postfix(GameAchievementPopup __instance)
        {
            AchievementPopupCorner.Park(__instance);
        }
    }
}