#if MELONLOADER
using Il2Cpp;
#endif
using HarmonyLib;
using Bonkipelago;

[HarmonyPatch(typeof(PlayerCamera), "DeathCamera")]
internal static class DeathCameraDeathLinkPatch
{
    public static void Prefix()
    {
        DeathDiagnostics.Write("DeathLink send starting");
        Network.SendDeathLink();
        DeathDiagnostics.Write("DeathLink send finished");
    }
}

[HarmonyPatch(typeof(GameManager), "StartPlaying")]
internal static class DeathLinkRunStartPatch
{
    public static void Postfix()
    {
        DeathDiagnostics.RunStarted();
        Network.OnRunStarted();
    }
}