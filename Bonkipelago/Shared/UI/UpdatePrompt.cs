#if MELONLOADER
using Il2Cpp;
using Il2CppAssets.Scripts.UI.DynamicWindows;
using Il2CppTMPro;
#else
using Assets.Scripts.UI.DynamicWindows;
using TMPro;
#endif
using System;
using UnityEngine;
using UnityEngine.UI;

namespace Bonkipelago.UI
{
    internal sealed record UpdatePrompt(string Note, string Instructions, Action ViewRelease)
    {
        internal void Configure(DWindowPrompt prompt, bool canInstall)
        {
            var content = prompt.t_content;
            content.richText = false;
            var sizer = content.GetComponent<TextSizer>();
            if (sizer != null)
            {
                var width = sizer.MaxSize.x + sizer.Padding.x;
                sizer.MaxSize = new Vector2(width, sizer.MaxSize.y);
                sizer.MinSize = new Vector2(width, sizer.MinSize.y);
                sizer.Padding = new Vector2(0f, sizer.Padding.y);
                sizer.Refresh();
            }

            var next = content.transform.GetSiblingIndex() + 1;
            TextMeshProUGUI AddParagraph(string name, string text)
            {
                var paragraph = UnityEngine.Object.Instantiate(content, content.transform.parent, false);
                paragraph.name = name;
                paragraph.text = text;
                paragraph.transform.SetSiblingIndex(next++);
                return paragraph;
            }

            if (!string.IsNullOrEmpty(Note))
                AddParagraph("T_UpdateNote", Note).color = new Color32(255, 211, 82, 255);
            AddParagraph("T_UpdateInstructions", Instructions);

            if (!canInstall)
            {
                var yes = Cache.FindDescendant(prompt.transform, "B_Yes");
                if (yes != null) yes.name = "B_ViewRelease";
            }
            else if (Cache.FindDescendant(prompt.transform, "B_No")?.GetComponent<Button>() is { } no)
            {
                var row = no.transform.parent;
                var release = UnityEngine.Object.Instantiate(no, row, false);
                release.name = "B_ViewRelease";
                var layout = row.GetComponent<HorizontalLayoutGroup>();
                if (layout != null) layout.spacing = 18f;
                var navigation = no.navigation;
                navigation.selectOnRight = release;
                no.navigation = navigation;
                navigation.selectOnLeft = no;
                navigation.selectOnRight = null;
                release.navigation = navigation;
                prompt.GetComponent<Window>()?.FindAllButtonsInWindow();
            }
        }
    }
}