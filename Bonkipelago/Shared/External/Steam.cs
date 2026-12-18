#if MELONLOADER
using Il2Cpp;
using Il2CppAssets.Scripts.Steam;
#else
using Assets.Scripts.Steam;
#endif
using HarmonyLib;

namespace Bonkipelago
{
    [HarmonyPatch(typeof(Leaderboards), "UploadScore")]
    internal static class LeaderboardsUploadScorePatch
    {
        public static bool Prefix(int score)
        {
            return false;
        }
    }

    [HarmonyPatch(typeof(SteamAchievementsManager), "CheckAchievements")]
    internal static class SteamAchievementsManagerCheckAchievementsPatch
    {
        public static bool Prefix()
        {
            return false;
        }
    }

    [HarmonyPatch(typeof(SteamAchievementsManager), "TryUnlockAchievement")]
    internal static class SteamAchievementsManagerTryUnlockAchievementPatch
    {
        public static bool Prefix(string achievementKey)
        {
            return BonkipelagoSettings.AllowSteamAchievements;
        }
    }

    [HarmonyPatch(typeof(SteamAchievementsManager), "TryUploadAchievements")]
    internal static class SteamAchievementsManagerTryUploadAchievementsPatch
    {
        public static bool Prefix()
        {
            return BonkipelagoSettings.AllowSteamAchievements;
        }
    }

    [HarmonyPatch(typeof(SteamStatsManager), "TryUploadStats")]
    internal static class SteamStatsManagerTryUploadStatsPatch
    {
        public static bool Prefix()
        {
            return false;
        }
    }

    [HarmonyPatch(typeof(SteamStatsManager), "OnStatUpdated")]
    internal static class SteamStatsManagerOnStatUpdatedPatch
    {
        public static bool Prefix()
        {
            return false;
        }
    }

    [HarmonyPatch(typeof(SteamStatsManager), "SetCachedStats")]
    internal static class SteamStatsManagerSetCachedStatsPatch
    {
        public static bool Prefix()
        {
            return false;
        }
    }

    [HarmonyPatch(typeof(SteamStatsManager), "Update")]
    internal static class SteamStatsManagerUpdatePatch
    {
        public static bool Prefix()
        {
            return false;
        }
    }
}