#if MELONLOADER
using Il2CppAssets.Scripts.Inventory__Items__Pickups.Interactables;
using Il2CppAssets.Scripts.Saves___Serialization.Progression.Stats;
#else
using Assets.Scripts.Inventory__Items__Pickups.Interactables;
using Assets.Scripts.Saves___Serialization.Progression.Stats;
#endif
using HarmonyLib;

namespace Bonkipelago
{
    [HarmonyPatch(typeof(ChestUtility), "OpenChestNoAnimation")]
    internal static class OpenChestNoAnimationPatch
    {
        public static void Postfix()
        {
            MyStats.AddValue(EMyStat.chestsOpened, 1f);
            RunStats.AddValue(EMyStat.chestsOpened, 1);
            if (!ArchipelagoChests.IsShowing())
            {
                InteractableObjectives.MarkArmedChest();
                InteractableObjectives.OnUsed("open_chest");
            }
        }
    }
}