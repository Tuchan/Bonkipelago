using UnityEngine;
using UnityEngine.UI;

namespace Bonkipelago.UI
{
    internal static class UnavailableOverlay
    {
        static RawImage MapLockTexture;
        static Texture _mapLockTexture;

        public static void KeepMapLock(Texture texture)
        {
            if (texture != null)
                _mapLockTexture = texture;
        }

        public static Texture TryGetMapLockTexture()
        {
            if (_mapLockTexture != null)
                return _mapLockTexture;

            if (MapLockTexture != null && MapLockTexture.texture != null)
            {
                _mapLockTexture = MapLockTexture.texture;
                return _mapLockTexture;
            }

            var lockTransform = Cache.GetGameObjectWithoutError("UI/Tabs/MapNew2/Maps And Stats/W_Maps/WindowLayers/Content/ScrollRect/Maps/MapEntry/MapDisplay/Locked/Lock");
            if (lockTransform == null)
                return null;

            MapLockTexture = Cache.GetComponent<RawImage>(lockTransform);
            if (MapLockTexture != null)
                _mapLockTexture = MapLockTexture.texture;
            return _mapLockTexture;
        }

        internal static GameObject CreateUnavailableOverlayChild(GameObject parent)
        {
            var go = new GameObject("UnavailableOverlay");
            go.transform.SetParent(parent.transform, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            var dim = go.AddComponent<Image>();
            dim.color = new Color(0f, 0f, 0f, 0.55f);
            dim.raycastTarget = true;
            return go;
        }

        public static void EnsureDimOverlay(GameObject parent, bool unavailable)
        {
            if (parent == null)
                return;

            var overlayGo = Cache.GetChildWithoutError(parent, "UnavailableOverlay");
            if (overlayGo == null)
                overlayGo = CreateUnavailableOverlayChild(parent);

            overlayGo.SetActive(unavailable);
        }

        public static void EnsureUnavailableOverlay(GameObject parent, bool unavailable, float lockLocalScale = 0.6f)
        {
            if (parent == null)
                return;

            var lockTexture = TryGetMapLockTexture();

            var overlayGo = Cache.GetChildWithoutError(parent, "UnavailableOverlay");
            if (overlayGo == null)
                overlayGo = CreateUnavailableOverlayChild(parent);

            overlayGo.SetActive(unavailable);

            if (lockTexture == null)
                return;

            var existingLock = Cache.GetChildWithoutError(overlayGo, "Lock");
            if (existingLock != null)
            {
                var existingRaw = Cache.GetComponent<RawImage>(existingLock);
                if (existingRaw != null)
                    existingRaw.texture = lockTexture;
                return;
            }

            var lockObject = new GameObject("Lock");
            lockObject.transform.SetParent(overlayGo.transform, false);
            lockObject.transform.localPosition = Vector3.zero;
            lockObject.transform.localScale = new Vector3(lockLocalScale, lockLocalScale, lockLocalScale);
            var overlayLockRaw = Cache.GetOrAddComponent<RawImage>(lockObject);
            overlayLockRaw.texture = lockTexture;
        }
    }
}