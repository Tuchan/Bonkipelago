#if MELONLOADER
using Il2Cpp;
using Il2CppAssets.Scripts.Actors.Player;
using Il2CppAssets.Scripts.Inventory__Items__Pickups.Interactables;
using Il2CppAssets.Scripts.Inventory__Items__Pickups.Items;
using Il2CppAssets.Scripts.Inventory__Items__Pickups.Weapons;
using Il2CppAssets.Scripts.Managers;
using Il2CppAssets.Scripts.Saves___Serialization.Progression;
using Il2CppAssets.Scripts.Saves___Serialization.Progression.Challenges;
using Il2CppAssets.Scripts.Utility;
using Il2CppInventory__Items__Pickups.Xp_and_Levels;
#else
using Assets.Scripts.Actors.Player;
using Assets.Scripts.Inventory__Items__Pickups.Interactables;
using Assets.Scripts.Inventory__Items__Pickups.Items;
using Assets.Scripts.Inventory__Items__Pickups.Weapons;
using Assets.Scripts.Managers;
using Assets.Scripts.Saves___Serialization.Progression;
using Assets.Scripts.Saves___Serialization.Progression.Challenges;
using Assets.Scripts.Utility;
using Inventory__Items__Pickups.Xp_and_Levels;
#endif
using HarmonyLib;

namespace Bonkipelago
{
    internal static class Objectives
    {
        private static int _swarmSecond = -1;
        private static int _seenRunLevel = int.MinValue;

        internal static void OnCharacterLevels()
        {
            foreach (var def in GameData.Quests)
            {
                if (def.Kind != "character_level" || string.IsNullOrEmpty(def.Id))
                    continue;
                if (!def.Character)
                {
                    Quests.CompleteFromProgress(def, null);
                    continue;
                }

                Data.Initialize();
                foreach (var id in Data.CharacterData.Keys)
                {
                    var character = id.ToString();
                    if (def.AssignedTo(character))
                        Quests.CompleteFromProgress(def, character);
                }
            }
        }

        internal static void OnVictory()
        {
            var tier = Goals.CurrentTier();
            if (!string.IsNullOrEmpty(tier) && MyPlayer.Instance != null)
            {
                var character = Data.CharacterData[MyPlayer.Instance.character].GetInternalName();
                foreach (var def in GameData.Quests)
                {
                    if (def.Kind != "complete_tier" || string.IsNullOrEmpty(def.Id) || !QuestTiers.Counts(def.Tiers, tier))
                        continue;
                    if (def.Character && !def.AssignedTo(character))
                        continue;
                    if (def.Rule != "every")
                    {
                        Quests.Complete(def, character);
                        continue;
                    }

                    Save.MarkTierCleared(def.Character ? character : null, def.Id, tier);
                    Quests.CompleteFromProgress(def, character);
                }
            }

            GreedShrineObjectives.OnVictory();
        }

        internal static void OnMicrowave(EItemRarity rarity)
        {
            if (MyPlayer.Instance == null)
                return;
            var name = RunInteractables.MicrowaveTier(rarity);
            if (name == null)
                return;
            var tier = Goals.CurrentTier();
            var character = Data.CharacterData[MyPlayer.Instance.character].GetInternalName();

            foreach (var def in GameData.Quests)
            {
                if (def.Kind != "blow_microwave" || string.IsNullOrEmpty(def.Id))
                    continue;
                if ((def.Rarities != null && def.Rarities.Count > 0 && !def.Rarities.Contains(name)) || !QuestTiers.Counts(def.Tiers, tier))
                    continue;
                if (def.Character && !def.AssignedTo(character))
                    continue;
                var who = def.Character ? character : null;
                if (Save.IncrementQuestCount(who, def.Id) >= def.Count)
                    Quests.Complete(def, character);
            }
        }

        internal static void OnWeaponLevel(string weapon, int level)
        {
            if (string.IsNullOrEmpty(weapon) || level < 1 || MyPlayer.Instance == null)
                return;
            var tier = Goals.CurrentTier();
            var character = Data.CharacterData[MyPlayer.Instance.character].GetInternalName();

            foreach (var def in GameData.Quests)
            {
                if (def.Kind != "weapon_level" || !def.MatchesWeapon(weapon) || string.IsNullOrEmpty(def.Id))
                    continue;
                if (!QuestTiers.Counts(def.Tiers, tier))
                    continue;
                if (def.Character && !def.AssignedTo(character))
                    continue;
                RecordBest(def, character, level);
            }
        }

        internal static void SampleTomeLevels()
        {
            if (Data.TomeData == null || MyPlayer.Instance == null || GameManager.Instance == null)
                return;
            var inventory = GameManager.Instance.GetPlayerInventory();
            if (inventory == null || inventory.tomeInventory == null)
                return;
            var tier = Goals.CurrentTier();
            var character = Data.CharacterData[MyPlayer.Instance.character].GetInternalName();
            foreach (var def in GameData.Quests)
            {
                if (def.Kind != "tome_level" || string.IsNullOrEmpty(def.Id) || !QuestTiers.Counts(def.Tiers, tier) || (def.Character && !def.AssignedTo(character)))
                    continue;
                foreach (var pair in Data.TomeData)
                {
                    var tome = pair.Value;
                    var id = pair.Key.ToString();
                    if (tome == null || !inventory.tomeInventory.HasTome(pair.Key) ||
                        (def.Tomes != null && def.Tomes.Count > 0 ? !def.Tomes.Contains(id) : def.Tome != "any" && def.Tome != id))
                        continue;
                    RecordBest(def, character, tome.GetLevel());
                }
            }
        }

        internal static void OnRunXp(int level)
        {
            if (level == _seenRunLevel)
                return;
            _seenRunLevel = level;
            if (level < 1 || MyPlayer.Instance == null)
                return;
            var tier = Goals.CurrentTier();
            var character = Data.CharacterData[MyPlayer.Instance.character].GetInternalName();

            foreach (var def in GameData.Quests)
            {
                if (def.Kind != "run_level" || string.IsNullOrEmpty(def.Id))
                    continue;
                if (!QuestTiers.Counts(def.Tiers, tier))
                    continue;
                if (def.Character && !def.AssignedTo(character))
                    continue;
                RecordBest(def, character, level);
            }
        }

        internal static void SampleRunLevel()
        {
            _seenRunLevel = int.MinValue;
            var inventory = GameManager.Instance != null ? GameManager.Instance.GetPlayerInventory() : null;
            if (inventory == null || inventory.playerXp == null)
                return;
            OnRunXp(inventory.playerXp.level);
        }

        internal static void OnSwarmTick()
        {
            var game = GameManager.Instance;
            if (game == null || !game.IsFinalSwarm())
            {
                _swarmSecond = -1;
                return;
            }
            int seconds = (int)MyTime.finalSwarmTimer;
            if (seconds == _swarmSecond)
                return;
            _swarmSecond = seconds;
            var tier = Goals.CurrentTier();
            if (MyPlayer.Instance == null)
                return;
            var character = Data.CharacterData[MyPlayer.Instance.character].GetInternalName();

            foreach (var def in GameData.Quests)
            {
                if (def.Kind != "survive_swarm" || string.IsNullOrEmpty(def.Id))
                    continue;
                if (def.Character && !def.AssignedTo(character))
                    continue;
                if (!QuestTiers.Counts(def.Tiers, tier))
                    continue;
                RecordBest(def, character, seconds);
            }
        }

        static void RecordBest(QuestDef def, string character, int value)
        {
            int reached = Math.Min(value, def.Count);
            if (Save.TryRaiseQuestCount(def.Character ? character : null, def.Id, reached) && reached >= def.Count)
                Quests.Complete(def, character);
        }
    }

    [HarmonyPatch(typeof(MapProgress), "OnRunFinished")]
    internal static class TierClearedPatch
    {
        public static void Postfix(bool victory)
        {
            if (victory)
                Objectives.OnVictory();
        }
    }

    [HarmonyPatch(typeof(ChallengesTracker), "OnGameOver")]
    internal static class TierClearedOnGameOverPatch
    {
        public static void Prefix(out bool __state)
        {
            __state = ChallengesTracker.victory;
        }

        public static void Postfix(bool __state)
        {
            if (__state)
                Objectives.OnVictory();
        }
    }

    [HarmonyPatch(typeof(GameManager), "StartPlaying")]
    internal static class ObjectivesRunStartedPatch
    {
        public static void Postfix()
        {
            GreedShrineObjectives.StartRun();
            Objectives.SampleRunLevel();
        }
    }

    [HarmonyPatch(typeof(EffectManager), "OnMapGenerationComplete")]
    internal static class ObjectivesMapGeneratedPatch
    {
        public static void Postfix()
        {
            GreedShrineObjectives.CloseStage();
            GreedShrineObjectives.CheckStage();
            Objectives.SampleRunLevel();
        }
    }

    [HarmonyPatch(typeof(MyTime), "Update")]
    internal static class SwarmTimerPatch
    {
        public static void Postfix()
        {
            Objectives.OnSwarmTick();
        }
    }

    [HarmonyPatch(typeof(PlayerXp), nameof(PlayerXp.AddXp))]
    internal static class RunLevelPatch
    {
        public static void Postfix(PlayerXp __instance)
        {
            Objectives.OnRunXp(__instance.level);
        }
    }

    [HarmonyPatch(typeof(WeaponInventory), nameof(WeaponInventory.AddWeapon))]
    internal static class WeaponAddedPatch
    {
        public static void Postfix(WeaponInventory __instance, WeaponData weaponData)
        {
            if (!__instance.weapons.TryGetValue(weaponData.eWeapon, out var weapon))
                return;
            Objectives.OnWeaponLevel(weaponData.eWeapon.ToString(), weapon.level);
        }
    }

    [HarmonyPatch(typeof(WeaponBase), nameof(WeaponBase.Upgrade))]
    internal static class WeaponUpgradePatch
    {
        public static void Postfix(WeaponBase __instance)
        {
            Objectives.OnWeaponLevel(__instance.weaponData.eWeapon.ToString(), __instance.level);
        }
    }

    [HarmonyPatch(typeof(InteractableMicrowave), nameof(InteractableMicrowave.Explode))]
    internal static class MicrowaveExplodedPatch
    {
        public static void Postfix(InteractableMicrowave __instance)
        {
            if (__instance == null)
                return;
            Objectives.OnMicrowave(__instance.rarity);
        }
    }
}