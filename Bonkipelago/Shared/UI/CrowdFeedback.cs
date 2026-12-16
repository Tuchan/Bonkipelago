#if MELONLOADER
using Il2CppAssets.Scripts.Inventory__Items__Pickups.Stats;
using Il2CppAssets.Scripts.Utility;
#else
using Assets.Scripts.Inventory__Items__Pickups.Stats;
using Assets.Scripts.Utility;
#endif

namespace Bonkipelago.UI
{
    internal static class CrowdFeedback
    {
        internal static string Tint(string text, string color) => $"<color={color}>{text}</color>";

        internal static string Benefit(string amount) => Tint(amount, "#78E08F");

        internal static void ShowScore(string amount, string label, bool trap = false)
        {
            var value = StatUtility.EncapsulateNumber(amount, MyColorUtility.GetStatTextColor(!trap));
            Utils.ShowScore(value, label, positive: !trap, sound: !trap);
        }
    }
}