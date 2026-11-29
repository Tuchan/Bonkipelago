#if MELONLOADER
using Il2Cpp;
#endif
using HarmonyLib;

namespace Bonkipelago.UI
{
    internal static class InputTips
    {
        static bool IsPortalSkipped()
        {
            return SaveManager.Instance.config.cfGameSettings.skip_portal_animation != 0;
        }

        [HarmonyPatch(typeof(InputTipUi), nameof(InputTipUi.SetTip))]
        internal static class InputTipUiSetTipPatch
        {
            public static bool Prefix()
            {
                return !IsPortalSkipped();
            }
        }

        [HarmonyPatch(typeof(InputTipUi), "OnRunStarted")]
        internal static class InputTipUiOnRunStartedPatch
        {
            public static bool Prefix()
            {
                return !IsPortalSkipped();
            }
        }

        [HarmonyPatch(typeof(InputTipUi), "OnWeaponAdded")]
        internal static class InputTipUiOnWeaponAddedPatch
        {
            public static bool Prefix()
            {
                return !IsPortalSkipped();
            }
        }

        [HarmonyPatch(typeof(InputTipUi), "ShowTip")]
        internal static class InputTipUiShowTipPatch
        {
            public static bool Prefix()
            {
                return !IsPortalSkipped();
            }
        }
    }
}