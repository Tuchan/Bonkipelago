#if MELONLOADER
using Il2Cpp;
#endif
using System.Collections;
using Bonkipelago;
using HarmonyLib;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Bonkipelago.UI
{
    internal static class MainMenuOther
    {
        private static GameObject _pauseVersion;

        public static void Initialize()
        {
            var versionObject = Cache.GetGameObjectWithoutError("UI/Version (1)");
            if (versionObject != null)
            {
                VersionLabelPatch.UpdateLabel(Cache.GetComponent<VersionNumber>(versionObject));
                if (_pauseVersion == null)
                {
                    _pauseVersion = UnityEngine.Object.Instantiate(versionObject);
                    _pauseVersion.name = "BonkipelagoPauseVersion";
                    _pauseVersion.SetActive(false);
                    UnityEngine.Object.DontDestroyOnLoad(_pauseVersion);
                }
            }

            Loader.StartCoroutine(DelayedPhotosensConfirmCoroutine());

            if (!Cache.IsGameObjectActive("UI/Tabs/Menu")) return;
            var leaderboardWindow = Cache.GetGameObject("UI/Tabs/Menu/Content/Main/W_Leaderboards");
            if (leaderboardWindow == null) return;
            // foreach (Transform child in leaderboardWindow.transform)
            // {
            //     child.gameObject.SetActive(false);
            // }
            leaderboardWindow.SetActive(false);
        }

        public static void PlaceInRun()
        {
            if (_pauseVersion == null) return;
            var pauses = Cache.FindObjects<PauseUi>(true);
            if (pauses.Length == 0) return;
            var label = UnityEngine.Object.Instantiate(_pauseVersion, pauses[0].transform, false);
            label.name = "Version (1)";
            label.transform.SetAsLastSibling();
            label.SetActive(true);
            VersionLabelPatch.UpdateLabel(Cache.GetComponent<VersionNumber>(label));
        }

        private static IEnumerator DelayedPhotosensConfirmCoroutine()
        {
            //adding this cause i can't seem to figure out how to refocus the button properly
            //assuming that user has already played at least once so they won't see it, but who knows
            //its still displayed for a few seconds so its probably not a big deal... its also in readme just in case
            yield return new WaitForSeconds(5f);
            if (Cache.GetGameObjectWithoutError("AlwaysManagers/AlwaysUI/Canvas/PhotosensitivityWarning/Window/") == null) yield break;
            var go = Cache.GetGameObject("AlwaysManagers/AlwaysUI/Canvas/PhotosensitivityWarning");
            if (go == null) yield break;
            var w = Cache.GetComponent<PhotosensWarning>(go);
            if (w != null) w.Confirm();
        }
    }

    [HarmonyPatch(typeof(VersionNumber), nameof(VersionNumber.Refresh))]
    internal static class VersionLabelPatch
    {
        public static void Postfix(VersionNumber __instance)
        {
            UpdateLabel(__instance);
        }

        internal static void UpdateLabel(VersionNumber version)
        {
            if (version == null || version.gameObject.name != "Version (1)" || version.t_version == null)
                return;

            version.t_version.text = $"{Utils.GetGameVersion()} / {Utils.GetModVersion()}";
        }
    }
}