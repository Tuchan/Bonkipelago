#if MELONLOADER
using Il2Cpp;
using Il2CppAssets.Scripts.Actors.Player;
using Il2CppAssets.Scripts.Inventory__Items__Pickups.Interactables;
using Il2CppAssets.Scripts.Managers;
#else
using Assets.Scripts.Actors.Player;
using Assets.Scripts.Inventory__Items__Pickups.Interactables;
using Assets.Scripts.Managers;
#endif
using HarmonyLib;

namespace Bonkipelago
{
    internal static class GreedShrineObjectives
    {
        static bool _clearedStage;

        internal static void StartRun()
        {
            _clearedStage = false;
        }

        internal static void CheckStage()
        {
            if (_clearedStage || !IsInRun() || !AllShrinesActivated())
                return;
            _clearedStage = true;
            Complete(false);
        }

        internal static void OnVictory()
        {
            if (!_clearedStage && !AllShrinesActivated())
                return;
            if (!_clearedStage)
                Complete(false);
            Complete(true);
        }

        static bool AllShrinesActivated()
        {
            var shrines = Cache.FindObjects<InteractableShrineGreed>(true);
            var found = false;
            if (shrines == null)
                return false;
            foreach (var shrine in shrines)
            {
                if (shrine == null)
                    continue;
                if (!shrine.done)
                    return false;
                found = true;
            }
            return found;
        }

        static bool IsInRun()
        {
            var game = GameManager.Instance;
            return game != null && game.IsPlaying() && !game.isGameOver;
        }

        static void Complete(bool live)
        {
            if (MyPlayer.Instance == null)
                return;
            var tier = Goals.CurrentTier();
            var character = Data.CharacterData[MyPlayer.Instance.character].GetInternalName();

            foreach (var def in GameData.Quests)
            {
                if (def.Kind != "greed_shrines" || def.Live != live || string.IsNullOrEmpty(def.Id))
                    continue;
                if (!QuestTiers.Counts(def.Tiers, tier))
                    continue;
                if (def.Character && !def.AssignedTo(character))
                    continue;
                Quests.Complete(def, character);
            }
        }
    }

    [HarmonyPatch(typeof(InteractableShrineGreed), "Interact")]
    internal static class GreedShrinePatch
    {
        public static void Postfix(InteractableShrineGreed __instance, bool __result)
        {
            if (!__result || __instance == null || !__instance.done)
                return;
            GreedShrineObjectives.CheckStage();
        }
    }
}