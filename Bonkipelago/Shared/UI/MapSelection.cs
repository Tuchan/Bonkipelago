#if MELONLOADER
using Il2Cpp;
#endif
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;

namespace Bonkipelago.UI
{
    internal static class MapSelection
    {
        public static void Initialize()
        {
            if (!Cache.IsGameObjectActive("UI/Tabs/MapNew2")) return;
            DisableChallenges();
        }

        internal static void StyleFooter(Transform maps, Transform footer, int lines)
        {
            var layout = footer.GetComponent<LayoutElement>();
            if (layout != null)
                layout.minHeight = 24 + lines * 33;
            var background = Cache.FindChild(footer, "Background")?.GetComponent<RawImage>();
            if (background != null)
                background.color = new Color32(27, 35, 33, 255);
            if (footer.Find("ProgressBorder") != null) return;
            var border = Cache.FindChild(maps, "Header/Header/Border")?.GetComponent<Image>();
            if (border == null) return;
            var frame = UnityEngine.Object.Instantiate(border, footer, false);
            frame.name = "ProgressBorder";
            frame.fillCenter = false;
            frame.raycastTarget = false;
            frame.transform.SetAsLastSibling();
        }

        public static void DisableChallenges(MyButton challengeButton = null)
        {
            if (challengeButton == null)
            {
                var challengeObject = Cache.GetGameObjectWithoutError("UI/Tabs/MapNew2/Maps And Stats/W_Stats/Content/Footer/B_Challenge");
                if (challengeObject == null)
                    return;
                challengeButton = challengeObject.GetComponent<MyButton>();
            }

            challengeButton.SetInteractable(false);
            HideChallengeAlert(challengeButton.transform);
            var tooltipObject = Cache.GetOrAddComponent<ToolTipObject>(challengeButton.gameObject);
            tooltipObject.text = "Challenges are disabled in Bonkipelago! For now...";
        }

        static void HideChallengeAlert(MapStatsWindow window)
        {
            HideChallengeAlert(window.newChallengesIndicator);
            if (window.btnChallenges != null)
                HideChallengeAlert(window.btnChallenges.transform);
        }

        static void HideChallengeAlert(UnityEngine.Transform root)
        {
            for (var i = 0; i < root.childCount; i++)
            {
                var child = root.GetChild(i);
                if (child.name.StartsWith("Alert"))
                    child.gameObject.SetActive(false);
            }
        }

        static void HideChallengeAlert(UnityEngine.GameObject alert)
        {
            if (alert != null)
                alert.SetActive(false);
        }

        [HarmonyPatch(typeof(MyButton), "SetInteractable")]
        internal static class ChallengeButtonSetInteractablePatch
        {
            public static void Postfix(MyButton __instance, bool interactable)
            {
                if (!interactable || __instance.name != "B_Challenge")
                    return;
                DisableChallenges(__instance);
            }
        }

        [HarmonyPatch(typeof(MapStatsWindow), "Refresh")]
        internal static class MapStatsWindowRefreshChallengesPatch
        {
            public static void Postfix(MapStatsWindow __instance)
            {
                DisableChallenges(__instance.btnChallenges);
                HideChallengeAlert(__instance);
            }
        }

        [HarmonyPatch(typeof(MapStatsWindow), "RefreshTiers")]
        internal static class MapStatsWindowRefreshTiersChallengesPatch
        {
            public static void Postfix(MapStatsWindow __instance)
            {
                HideChallengeAlert(__instance);
            }
        }

        [HarmonyPatch(typeof(MapStatsWindow), "OnMapSelected")]
        internal static class MapStatsWindowOnMapSelectedPatch
        {
            public static void Postfix(MapStatsWindow __instance)
            {
                HideChallengeAlert(__instance);
            }
        }

        [HarmonyPatch(typeof(MainMenu), "GoToMapSelection")]
        internal static class MainMenuGoToMapSelectionPatch
        {
            public static void Postfix()
            {
                Utils.RunNextFrame(() =>
                {
                    Utils.RunLater(() =>
                    {
                        if (Cache.IsGameObjectActive("UI/Tabs/MapNew2"))
                        {
                            Initialize();
                            MapProgression.RefreshOpenMapUi();
                        }
                    });
                });
            }
        }
    }
}