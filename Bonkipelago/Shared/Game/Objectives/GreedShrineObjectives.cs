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
        private static int _spawned;
        private static int _activated;
        private static bool _stageOpen;
        private static bool _runMissed;
        private static bool _runHadShrines;

        internal static void StartRun()
        {
            _spawned = 0;
            _activated = 0;
            _stageOpen = false;
            _runMissed = false;
            _runHadShrines = false;
            Utils.RunNextFrame(() =>
            {
                if (_stageOpen || !IsInRun())
                    return;
                RefreshStage();
            });
        }

        internal static void CheckStage()
        {
            RefreshStage();
            if (_stageOpen && _spawned > 0 && _activated >= _spawned)
                Complete(false);
        }

        internal static void OnVictory()
        {
            var shrines = Cache.FindObjects<InteractableShrineGreed>(true);
            if (shrines != null && shrines.Length > 0)
                RefreshStage(false);
            CloseStage();
            if (_runMissed || !_runHadShrines)
                return;
            Complete(true);
        }

        internal static void CloseStage()
        {
            if (!_stageOpen)
                return;
            _stageOpen = false;
            if (_spawned > 0 && _activated < _spawned)
                _runMissed = true;
        }

        static void RefreshStage(bool requirePlaying = true)
        {
            if (requirePlaying && !IsInRun())
                return;
            var shrines = Cache.FindObjects<InteractableShrineGreed>(true);
            int spawned = 0;
            int activated = 0;
            if (shrines != null)
            {
                for (int i = 0; i < shrines.Length; i++)
                {
                    var shrine = shrines[i];
                    if (shrine == null)
                        continue;
                    spawned++;
                    if (shrine.done)
                        activated++;
                }
            }
            _spawned = spawned;
            _activated = activated;
            _stageOpen = true;
            if (spawned > 0)
                _runHadShrines = true;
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