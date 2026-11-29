#if MELONLOADER
using Il2Cpp;
using Il2CppDiscord;
#else
using Discord;
#endif
using HarmonyLib;

[HarmonyPatch(typeof(DiscordManager), "UpdateActivity")]
internal static class DiscordManagerUpdateActivityPatch
{
    public static bool Prefix(Activity activity)
    {
        activity.State = "In Archipelago Room";
        return true;
    }
}