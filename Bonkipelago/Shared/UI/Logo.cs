using UnityEngine;
using UnityEngine.UI;

namespace Bonkipelago.UI
{
    internal static class Logo
    {
        static bool _started;

        public static void Reset()
        {
            _started = false;
        }

        public static void Initialize()
        {
            if (_started) return;
            if (!Cache.IsGameObjectActive("UI/Tabs/Menu")) return;
            var logo = Cache.GetGameObject("UI/Tabs/Menu/Logo");
            var logoImage = Cache.GetComponent<RawImage>(logo);
            if (logoImage == null) return;
            _started = true;
            MainMenuIntro.Hold();
            Utils.LoadTextureFromAssetBundleAsync("assets/megabonk_logo.png", texture =>
            {
                try
                {
                    if (logoImage != null && texture != null)
                        logoImage.texture = texture;
                }
                finally
                {
                    MainMenuIntro.Release();
                    MainMenuIntro.MarkLogoReady();
                }
            });
        }
    }
}