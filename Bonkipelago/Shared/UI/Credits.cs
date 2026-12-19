#if MELONLOADER
using Il2CppTMPro;
#else
using TMPro;
#endif

namespace Bonkipelago.UI
{
    internal static class Credits
    {
        public static void Initialize()
        {
            var tabs = Cache.GetGameObjectWithoutError("UI/Tabs");
            if (tabs == null) return;
            var title = Cache.FindChild(tabs.transform, "W_Credits/WindowLayers/Content/ScrollRect/ContentEntries/T_Title");
            if (title == null) return;
            var tmp = title.GetComponent<TextMeshProUGUI>();
            if (tmp == null || tmp.text.StartsWith("<size=120%><b>Bonkipelago</b>")) return;

            tmp.text = "<size=120%><b>Bonkipelago</b></size>\n"
                + "<color=#FFC14D><b>Ages</b></color>, Azuri Caelum, Bokyuni/Boku, burakh, Crimsette, <color=#FFC14D><b>dovahkiin1307</b></color>, Dusk, fallouthero, Fox, Gabens, Hugo0272, ItsStheno, Jeffdev, <color=#FFC14D><b>Kaizo</b></color>, Kayak, Kirbs, Magnatix, <color=#FFC14D><b>MasterMelon</b></color>, Nolfinkol, oz, Rewd1307, <color=#FFC14D><b>Riffz</b></color>, <color=#FFC14D><b>rurs</b></color>, <color=#FFC14D><b>snekuru</b></color>, Sparrow, StuJ, taywoodz, Thedragon005, TheWaywardAldori, <color=#FFC14D><b>Wyachu</b></color>, zuils"
                + "\n\nThe <b>Rhythm Monkey</b> hat is based on <b>Monkey Model ~free~</b> by <b>Mina Models</b>."
                + "\nhttps://booth.pm/en/items/4500401"
                + "\n\n<size=120%><b>Megabonk</b></size>\n"
                + tmp.text;
        }
    }
}