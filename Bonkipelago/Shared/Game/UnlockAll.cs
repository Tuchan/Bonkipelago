#if MELONLOADER
using Il2Cpp;
using Il2CppAssets.Scripts._Data.MapsAndStages;
using Il2CppAssets.Scripts.Saves___Serialization.Progression.Achievements;
using Il2CppAssets.Scripts.Saves___Serialization.Progression.Unlocks;
using Il2CppAssets.Scripts.Steam;
#else
using Assets.Scripts._Data.MapsAndStages;
using Assets.Scripts.Saves___Serialization.Progression.Achievements;
using Assets.Scripts.Saves___Serialization.Progression.Unlocks;
using Assets.Scripts.Steam;
#endif
using System;
using HarmonyLib;
using Il2CppSystem.Collections;
using Bonkipelago;

internal static class MapUnlocks
{
    public static bool TryGetRequirementMap(string achName, out EMap map)
    {
        map = default;
        var maps = DataManager.Instance?.maps;
        if (maps == null || string.IsNullOrEmpty(achName))
            return false;

        for (var i = 0; i < maps.Count; i++)
        {
            var requirement = maps[i].achievementRequirement;
            if (requirement != null && requirement.internalName == achName)
            {
                map = maps[i].eMap;
                return true;
            }
        }

        return false;
    }
}

[HarmonyPatch(typeof(MyAchievements), "IsAvailable")]
internal static class MyAchievementsIsAvailablePatch
{
    public static bool Prefix(UnlockableBase unlockable, ref bool __result)
    {
        if (unlockable is WeaponData weapon)
        {
            __result = Save.IsWeaponUnlocked(weapon.eWeapon.ToString()) && Items.IsTurnedOn(weapon);
            return false;
        }

        if (unlockable is TomeData tome)
        {
            __result = Save.IsTomeUnlocked(tome.eTome.ToString()) && Items.IsTurnedOn(tome);
            return false;
        }

        if (unlockable is ItemData item)
        {
            __result = Save.IsPassiveUnlocked(item.eItem.ToString()) && Items.IsTurnedOn(item);
            return false;
        }

        __result = true;
        return false;
    }
}

[HarmonyPatch(typeof(MyAchievements), "TryUnlock")]
internal static class MyAchievementsTryUnlockPatch
{
    public static bool Prefix(string unlockName, ref bool __result)
    {
        if (!BonkipelagoSettings.AllowSteamAchievements || unlockName.StartsWith(GameData.QuestIdPrefix) || MapUnlocks.TryGetRequirementMap(unlockName, out _))
        {
            __result = false;
            return false;
        }

        var done = SaveManager.Instance.progression.achievements;
        if (done.Contains(unlockName))
        {
            __result = false;
            return false;
        }

        done.Add(unlockName);
        MyAchievements.hasUnsavedChanges = true;
        SteamAchievementsManager.TryUnlockAchievement(unlockName);
        __result = true;
        return false;
    }
}

[HarmonyPatch(typeof(MyAchievements), "IsAchievementDone")]
internal static class MyAchievementsIsAchievementDonePatch
{
    public static bool Prefix(string achName, ref bool __result)
    {
        if (BonkipelagoSettings.AllowSteamAchievements || MapUnlocks.TryGetRequirementMap(achName, out _))
            return true;

        __result = true;
        return false;
    }
}

[HarmonyPatch(typeof(MyAchievements), "IsUnlocked", [typeof(MyAchievement)])]
internal static class MyAchievementsIsUnlockedPatch
{
    public static bool Prefix(MyAchievement myAchievement, ref bool __result)
    {
        if (myAchievement != null && MapUnlocks.TryGetRequirementMap(myAchievement.internalName, out var map))
        {
            if (!MapProgression.IsControllingMaps() || map == EMap.Hell)
                return true;

            __result = MapProgression.IsMapOpen(map);
            return false;
        }

        __result = true;
        return false;
    }
}

[HarmonyPatch(typeof(MyAchievements), "IsPurchased")]
internal static class MyAchievementsIsPurchasedPatch
{
    public static bool Prefix(UnlockableBase unlockable, ref bool __result)
    {
        __result = true;
        return false;
    }
}

[HarmonyPatch(typeof(CharacterData), "IsBlackedOutInCharacterSelectionScreen")]
internal static class CharacterDataIsBlackedOutInCharacterSelectionScreenPatch
{
    public static bool Prefix(ref bool __result)
    {
        __result = false;
        return false;
    }
}

[HarmonyPatch(typeof(UnlockableBase), "CanBuy")]
internal static class UnlockableBaseCanBuyPatch
{
    public static bool Prefix(ref bool __result)
    {
        __result = true;
        return false;
    }
}