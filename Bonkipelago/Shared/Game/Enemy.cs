#if MELONLOADER
using Il2Cpp;
using Il2CppAssets.Scripts.Actors;
using Il2CppAssets.Scripts.Actors.Enemies;
using Il2CppAssets.Scripts.Actors.Player;
using Il2CppAssets.Scripts.Managers;
#else
using Assets.Scripts.Actors;
using Assets.Scripts.Actors.Enemies;
using Assets.Scripts.Actors.Player;
using Assets.Scripts.Managers;
#endif
using System;
using System.Collections.Generic;
using Bonkipelago;
using UnityEngine;
using HarmonyLib;

namespace Bonkipelago
{
    internal static class Enemy
    {
        private static int _killFrame = -1;
        private static readonly HashSet<int> _killIds = new();
        private static readonly HashSet<int> _weaponKillIds = new();

        internal static void CheckDeadEnemy(Il2CppAssets.Scripts.Actors.Enemies.Enemy enemy, DamageContainer dc)
        {
            int frame = Time.frameCount;
            if (frame != _killFrame)
            {
                _killFrame = frame;
                _killIds.Clear();
                _weaponKillIds.Clear();
            }
            bool first = _killIds.Add(enemy.GetInstanceID());
            if (dc != null && _weaponKillIds.Add(enemy.GetInstanceID()))
                CountWeaponKill(dc, enemy.enemyData.name, enemy.enemyData.enemyName.ToString());
            if (!first)
                return;

            var data = enemy.enemyData;
            var character = Data.CharacterData[MyPlayer.Instance.character];
            var characterName = character.GetInternalName();
            var enemyId = data.name;
            var enemyEnum = data.enemyName.ToString();
            var tier = Goals.CurrentTier();
            foreach (var def in GameData.Quests)
            {
                if (!def.IsKill || string.IsNullOrEmpty(def.Enemy))
                    continue;
                if (!def.MatchesEnemy(enemyId, enemyEnum))
                    continue;
                if (!QuestTiers.Counts(def.Tiers, tier))
                    continue;
                if (def.Character && !def.AssignedTo(characterName))
                    continue;
                var who = def.Character ? characterName : null;
                int goal = def.Count < 1 ? 1 : def.Count;
                int kills = def.CountMode == "per_target"
                    ? Save.AddQuestTargetKill(who, def.Id, enemyEnum, goal)
                    : Save.IncrementQuestCount(who, def.Id);
                if (kills < goal)
                    continue;
                Quests.Complete(def, characterName);
            }
        }

        private static void CountWeaponKill(DamageContainer dc, string enemyId, string enemyEnum)
        {
            if (string.IsNullOrEmpty(dc.damageSource) || MyPlayer.Instance == null)
                return;
            string weaponId = null;
            foreach (var pair in Data.WeaponData)
            {
                if (pair.Value.damageSourceName != dc.damageSource)
                    continue;
                weaponId = pair.Key.ToString();
                break;
            }
            if (weaponId == null)
                return;
            var tier = Goals.CurrentTier();
            var characterName = Data.CharacterData[MyPlayer.Instance.character].GetInternalName();
            foreach (var def in GameData.Quests)
            {
                if (def.Kind != "weapon_kill" || !def.MatchesWeapon(weaponId) || !def.MatchesEnemy(enemyId, enemyEnum) || string.IsNullOrEmpty(def.Id))
                    continue;
                if (!QuestTiers.Counts(def.Tiers, tier))
                    continue;
                if (def.Character && !def.AssignedTo(characterName))
                    continue;
                var who = def.Character ? characterName : null;
                int goal = def.Count < 1 ? 1 : def.Count;
                int kills = def.CountMode == "per_target"
                    ? Save.AddQuestTargetKill(who, def.Id, weaponId, goal)
                    : Save.IncrementQuestCount(who, def.Id);
                if (kills < goal)
                    continue;
                Quests.Complete(def, characterName);
            }
        }
    }

    [HarmonyPatch(typeof(Il2CppAssets.Scripts.Actors.Enemies.Enemy), "EnemyDied", new Type[0])]
    internal static class EnemyEnemyDiedPatch
    {
        public static void Postfix(Il2CppAssets.Scripts.Actors.Enemies.Enemy __instance)
        {
            Enemy.CheckDeadEnemy(__instance, null);
        }
    }

    [HarmonyPatch(typeof(Il2CppAssets.Scripts.Actors.Enemies.Enemy), "EnemyDied", new Type[]
    {
        typeof(DamageContainer)
    })]
    internal static class EnemyEnemyDiedPatchContainer
    {
        public static void Postfix(Il2CppAssets.Scripts.Actors.Enemies.Enemy __instance, DamageContainer dc)
        {
            Enemy.CheckDeadEnemy(__instance, dc);
        }
    }

        // [HarmonyPatch(typeof(EnemyManager), "SpawnEnemy", new Type[]
    // {
    //     typeof(EnemyData), typeof(Vector3), typeof(int), typeof(bool), typeof(EEnemyFlag), typeof(bool), typeof(float)
    // })]
    // internal static class EnemyManagerSpawnEnemyPatch
    // {
    //     public static bool Prefix(EnemyData enemyData, Vector3 pos, int waveNumber, bool forceSpawn, EEnemyFlag flag, bool canBeElite, float extraSizeMultiplier)
    //     {
    //         // if (Log.isDebug)
    //             // Log.Msg("Enemy spawned: " + enemyData.name + " at position: " + pos + " with wave number: " + waveNumber + " with force spawn: " + forceSpawn + " with flag: " + flag + " with can be elite: " + canBeElite + " with extra size multiplier: " + extraSizeMultiplier);
    //         return true;
    //     }
    // }

    // [HarmonyPatch(typeof(EnemyManager), "SpawnEnemy", new Type[]
    // {
    //     typeof(EnemyData), typeof(int), typeof(bool), typeof(EEnemyFlag), typeof(bool)
    // })]
    // internal static class EnemyManagerSpawnEnemySummonerPatch
    // {
    //     public static bool Prefix(EnemyData enemyData, int summonerId, bool forceSpawn, EEnemyFlag flag, bool useDirectionBias)
    //     {
    //         // if (Log.isDebug)
    //             // Log.Msg("Enemy spawned: " + enemyData.name + " with summoner id: " + summonerId + " with force spawn: " + forceSpawn + " with flag: " + flag + " with use direction bias: " + useDirectionBias);
    //         return true;
    //     }
    // }
}