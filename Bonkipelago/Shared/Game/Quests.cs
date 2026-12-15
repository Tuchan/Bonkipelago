#if MELONLOADER
using Il2Cpp;
using Il2CppAssets.Scripts._Data.Progression;
using Il2CppAssets.Scripts.Saves___Serialization.Progression.Achievements;
#else
using Assets.Scripts._Data.Progression;
using Assets.Scripts.Saves___Serialization.Progression.Achievements;
#endif
using System.Collections;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace Bonkipelago
{
    internal static class Quests
    {
        public static readonly Dictionary<string, QuestDef> Definitions = new();

        static bool _registering;

        public static bool IsQuest(MyAchievement achievement)
        {
            return achievement != null
                && !string.IsNullOrEmpty(achievement.internalName)
                && achievement.internalName.StartsWith(GameData.QuestIdPrefix);
        }

        public static bool TryGetId(MyAchievement achievement, out string id)
        {
            id = null;
            if (!IsQuest(achievement))
                return false;
            id = achievement.internalName.Substring(GameData.QuestIdPrefix.Length);
            return !string.IsNullOrEmpty(id);
        }

        public static void Complete(QuestDef def, string character)
        {
            if (def.Character)
            {
                if (!Save.CompleteCharacterQuest(character, def.Id))
                    return;
            }
            else if (!Save.CompleteQuest(def.Id))
                return;

            Network.CompleteLocationCheck(GameData.QuestLocationName(def, def.Character ? character : null));
            Log.Msg(def.Character
                ? $"Completed {def.Id} for {character}"
                : $"Completed Bonkipelago quest: {def.Id}");
        }

        internal static (int Current, int Target, bool IsCompleted) GetProgress(QuestDef def, string character)
        {
            bool completed = IsCompleted(def, character);
            var (current, target) = ReadProgress(def, character);
            return (completed ? target : Math.Min(current, target), target, completed);
        }

        internal static void CompleteFromProgress(QuestDef def, string character)
        {
            if (IsCompleted(def, character))
                return;
            var (current, target) = ReadProgress(def, character);
            if (current >= target)
                Complete(def, character);
        }

        internal static void CompleteRestoredQuests()
        {
            var savedCharacters = new HashSet<string>(Save.Data.characterQuests.Keys);
            foreach (var key in Save.Data.questKills.Keys.Concat(Save.Data.questTierClears.Keys))
            {
                int separator = key.IndexOf('\n');
                if (separator > 0)
                    savedCharacters.Add(key.Substring(0, separator));
            }

            foreach (var def in GameData.Quests)
            {
                if (string.IsNullOrEmpty(def.Id))
                    continue;
                if (!def.Character)
                {
                    CompleteFromProgress(def, null);
                    continue;
                }

                if (def.Locations != null)
                {
                    foreach (var location in def.Locations)
                    {
                        if (!string.IsNullOrEmpty(location.Character))
                            CompleteFromProgress(def, location.Character);
                    }
                    continue;
                }

                foreach (var character in savedCharacters)
                {
                    if (def.AssignedTo(character))
                        CompleteFromProgress(def, character);
                }
            }
        }

        public static void Register()
        {
            if (_registering)
                return;
            _registering = true;
            Loader.StartCoroutine(RegisterRoutine());
        }

        static IEnumerator RegisterRoutine()
        {
            while (DataManager.Instance == null || DataManager.Instance.unsortedAchievements == null)
                yield return null;

            var count = 0;
            foreach (var def in GameData.Quests)
            {
                if (string.IsNullOrEmpty(def.Id))
                {
                    Log.Warning("Quest entry missing id, skipped");
                    continue;
                }

                if (def.Character)
                    continue;

                var internalName = GameData.QuestInternalName(def.Id);
                if (DataManager.Instance.achievementsData.ContainsKey(internalName))
                    continue;

                var ach = ScriptableObject.CreateInstance<MyAchievement>();
                ach.name = internalName;
                ach.internalName = internalName;
                ach.isEnabled = true;
                ach.isHidden = false;
                ach.sortingOrder = 0;
                ach.difficulty = EAchievementDifficulty.Easy;
                ach.achievementType = EAchievementType.General;
                ach.statName = "";
                ach.targetValue = 1;
                ach.targetValueFloat = 0f;
                ach.targetValueString = "";
                ach.useIterations = false;
                ach.achIteration = 0;
                ach.icon = Items.LogoSmallOutlineColorTexture;

                Definitions[internalName] = def;
                DataManager.Instance.unsortedAchievements.Add(ach);
                DataManager.Instance.achievementsData.Add(internalName, ach);
                count++;
            }

            Log.Msg($"Registered {count} Bonkipelago quest(s)");
        }

        static (int Current, int Target) ReadProgress(QuestDef def, string character)
        {
            character = def.Character ? character : null;
            if (def.Kind == "complete_tier")
            {
                if (def.Rule != "every")
                    return (0, 1);
                return (Save.ClearedTierCount(character, def.Id, def.Tiers), Math.Max(1, def.Tiers?.Count ?? 0));
            }

            if (def.Kind == "character_level")
            {
                if (def.Character)
                    return (Goals.CharacterLevel(character), def.Count);

                Data.Initialize();
                int reachedRank = 0;
                foreach (var id in Data.CharacterData.Keys)
                {
                    if (Goals.CharacterLevel(id.ToString()) >= def.Count)
                        reachedRank++;
                }
                return (reachedRank, def.Amount);
            }

            if (def.All)
                return (0, 1);
            return (Save.QuestCount(character, def.Id), def.Count);
        }

        internal static bool IsCompleted(QuestDef def, string character)
        {
            return def.Character
                ? Save.IsCharacterQuestCompleted(character, def.Id)
                : Save.IsQuestCompleted(def.Id);
        }
    }

    [HarmonyPatch(typeof(MyAchievement), "IsVisible")]
    internal static class MyAchievementIsVisiblePatch
    {
        public static bool Prefix(MyAchievement __instance, ref bool __result)
        {
            __result = Quests.IsQuest(__instance);
            return false;
        }
    }

    [HarmonyPatch(typeof(MyAchievement), "IsHiddenInMenus")]
    internal static class MyAchievementIsHiddenInMenusPatch
    {
        public static bool Prefix(MyAchievement __instance, ref bool __result)
        {
            __result = !Quests.IsQuest(__instance);
            return false;
        }
    }

    [HarmonyPatch(typeof(MyAchievement), "IsCompleted")]
    internal static class MyAchievementIsCompletedPatch
    {
        public static bool Prefix(MyAchievement __instance, ref bool __result)
        {
            if (!Quests.TryGetId(__instance, out var questId))
                return true;

            __result = Save.IsQuestCompleted(questId);
            return false;
        }
    }

    [HarmonyPatch(typeof(MyAchievement), "IsClaimed")]
    internal static class MyAchievementIsClaimedPatch
    {
        public static bool Prefix(MyAchievement __instance, ref bool __result)
        {
            if (!Quests.IsQuest(__instance))
                return true;

            __result = true;
            return false;
        }
    }

    [HarmonyPatch(typeof(MyAchievement), "GetDisplayName")]
    internal static class MyAchievementGetDisplayNamePatch
    {
        public static bool Prefix(MyAchievement __instance, ref string __result)
        {
            if (__instance == null)
            {
                __result = "";
                return false;
            }
            if (string.IsNullOrEmpty(__instance.internalName))
                return true;
            if (!string.IsNullOrEmpty(__instance.internalName)
                && AchievementPopup.PopupText.TryGetValue(__instance.internalName, out var line))
            {
                __result = line.Title;
                return false;
            }

            if (!Quests.Definitions.TryGetValue(__instance.internalName, out var def))
                return true;

            __result = def.Description;
            return false;
        }
    }

    [HarmonyPatch(typeof(MyAchievement), "GetUnlockRequirement")]
    internal static class MyAchievementGetUnlockRequirementPatch
    {
        public static bool Prefix(MyAchievement __instance, ref string __result)
        {
            if (__instance == null)
            {
                __result = "";
                return false;
            }
            if (string.IsNullOrEmpty(__instance.internalName))
                return true;
            if (!string.IsNullOrEmpty(__instance.internalName)
                && AchievementPopup.PopupText.TryGetValue(__instance.internalName, out var line))
            {
                __result = line.Description;
                return false;
            }

            if (!Quests.Definitions.TryGetValue(__instance.internalName, out var def))
                return true;

            __result = def.Description;
            return false;
        }
    }

    [HarmonyPatch(typeof(MyAchievement), "GetRewardString")]
    internal static class MyAchievementGetRewardStringPatch
    {
        public static bool Prefix(MyAchievement __instance, ref string __result)
        {
            if (__instance == null)
            {
                __result = "";
                return false;
            }
            if (string.IsNullOrEmpty(__instance.internalName))
                return true;
            if (!Quests.Definitions.TryGetValue(__instance.internalName, out var def))
                return true;

            __result = def.Reward;
            return false;
        }
    }
}