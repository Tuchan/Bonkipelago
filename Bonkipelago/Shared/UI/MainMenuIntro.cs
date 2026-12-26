#if MELONLOADER
using Il2Cpp;
#endif
using System.Collections;
using Bonkipelago.UI;
using HarmonyLib;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Bonkipelago
{
    internal static class MainMenuIntro
    {
        private static GameObject _overlayRoot;
        private static CanvasGroup _canvasGroup;
        private static object _fadeCoroutine;
        private static int _pending;
        private static bool _menuReady;
        private static bool _logoReady;
        private static bool _covering;
        private static float _coverSince;
        internal static bool Visible => _overlayRoot != null && _overlayRoot.activeInHierarchy;

        public static void Begin()
        {
            if (_fadeCoroutine != null)
            {
                Loader.StopCoroutine(_fadeCoroutine);
                _fadeCoroutine = null;
            }
            NotificationWindow.Suspend();
            _pending = 0;
            _menuReady = false;
            _logoReady = false;
            _covering = true;
            _coverSince = Time.unscaledTime;
            Logo.Reset();
            AttachToMenu();
        }

        public static void Hold()
        {
            if (!_covering) return;
            _pending++;
        }

        public static void Release()
        {
            if (_pending > 0)
                _pending--;
            TryReveal();
        }

        public static void MarkLogoReady()
        {
            _logoReady = true;
            TryReveal();
        }

        public static void RevealWhenReady()
        {
            _menuReady = true;
            TryReveal();
        }

        public static void KeepCovered()
        {
            if (!_covering) return;
            if (SceneManager.GetActiveScene().name != "MainMenu")
            {
                Dismiss();
                return;
            }
            AttachToMenu();
            if (_canvasGroup != null)
                _canvasGroup.alpha = 1f;
            Logo.Initialize();
            TryReveal();
        }

        public static void Dismiss()
        {
            _covering = false;
            if (_fadeCoroutine != null)
            {
                Loader.StopCoroutine(_fadeCoroutine);
                _fadeCoroutine = null;
            }
            if (_overlayRoot != null)
                _overlayRoot.SetActive(false);
        }

        public static void OnMenuReveal(TransitionUI ui)
        {
            if (SceneManager.GetActiveScene().name != "MainMenu") return;
            if (!_covering && _logoReady) return;
            if (!_covering)
            {
                _covering = true;
                _coverSince = Time.unscaledTime;
            }
            Attach(ui);
        }

        static void TryReveal()
        {
            if (!_covering || !_menuReady || _pending > 0) return;
            var timedOut = Time.unscaledTime - _coverSince >= 8f;
            if (!_logoReady && !timedOut) return;
            _covering = false;
            FadeOut();
        }

        static void AttachToMenu()
        {
            var ui = TransitionUI.Instance;
            if (ui == null) return;
            Attach(ui);
        }

        static void Attach(TransitionUI ui)
        {
            if (ui.overlay == null) return;
            var parent = ui.overlay.transform.parent;
            if (_overlayRoot == null)
                Build(parent);
            else if (_overlayRoot.transform.parent != parent)
                _overlayRoot.transform.SetParent(parent, false);

            _overlayRoot.SetActive(true);
            _overlayRoot.transform.SetAsLastSibling();
            _canvasGroup.alpha = 1f;
            _canvasGroup.blocksRaycasts = true;
            _canvasGroup.interactable = false;
        }

        public static void FadeOut(float duration = 0.75f)
        {
            if (_canvasGroup == null || _overlayRoot == null || !_overlayRoot.activeSelf) return;
            if (_fadeCoroutine != null)
            {
                Loader.StopCoroutine(_fadeCoroutine);
                _fadeCoroutine = null;
            }
            _canvasGroup.blocksRaycasts = false;
            _canvasGroup.interactable = false;
            _fadeCoroutine = Loader.StartCoroutine(FadeOutCoroutine(duration));
        }

        static void Build(Transform parent)
        {
            _overlayRoot = new GameObject("BonkipelagoScreenFade");
            _overlayRoot.transform.SetParent(parent, false);

            var rt = _overlayRoot.AddComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            rt.localScale = Vector3.one;

            var raw = _overlayRoot.AddComponent<RawImage>();
            raw.texture = Texture2D.whiteTexture;
            raw.color = Color.black;
            raw.raycastTarget = true;

            _canvasGroup = _overlayRoot.AddComponent<CanvasGroup>();
            _canvasGroup.alpha = 1f;
            _canvasGroup.blocksRaycasts = true;
            _canvasGroup.interactable = false;
        }

        static IEnumerator FadeOutCoroutine(float duration)
        {
            if (_canvasGroup == null) yield break;
            duration = Mathf.Max(0.01f, duration);
            var start = _canvasGroup.alpha;
            var t = 0f;
            while (t < duration)
            {
                t += Time.unscaledDeltaTime;
                _canvasGroup.alpha = Mathf.Lerp(start, 0f, t / duration);
                yield return null;
            }
            _canvasGroup.alpha = 0f;
            _canvasGroup.blocksRaycasts = false;
            _canvasGroup.interactable = false;
            if (_overlayRoot != null)
                _overlayRoot.SetActive(false);
            _fadeCoroutine = null;
        }
    }

    [HarmonyPatch(typeof(TransitionUI), "EndTransition")]
    internal static class TransitionUIEndPatch
    {
        public static void Prefix(TransitionUI __instance)
        {
            MainMenuIntro.OnMenuReveal(__instance);
        }
    }
}