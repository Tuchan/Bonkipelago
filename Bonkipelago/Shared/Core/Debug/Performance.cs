#if MELONLOADER
using Il2Cpp;
using Il2CppAssets.Scripts.UI.InGame.Levelup;
using Il2CppAssets.Scripts.UI.InGame.Rewards;
using Il2CppAssets.Scripts.Utility;
#else
using Assets.Scripts.UI.InGame.Levelup;
using Assets.Scripts.UI.InGame.Rewards;
using Assets.Scripts.Utility;
#endif
using System.Diagnostics;
using System.Globalization;
using HarmonyLib;

namespace Bonkipelago
{
    internal static class Performance
    {
        internal static void LogElapsed(string operation, long started, bool always = false)
        {
            if (!BonkipelagoSettings.DebugLoggingEnabled || started == 0) return;
            double ms = (Stopwatch.GetTimestamp() - started) * 1000.0 / Stopwatch.Frequency;
            if (always || ms >= 100)
                Log.Warning("[Performance] " + operation + " took "
                    + ms.ToString("F1", CultureInfo.InvariantCulture) + " ms");
        }
    }

    [HarmonyPatch(typeof(EncounterWindows), "AddEncounter")]
    internal static class EncounterRequestPerformancePatch
    {
        [HarmonyPriority(Priority.First)]
        static void Prefix(EEncounter rewardWindowType, out SaveTiming.ReasonScope __state)
        {
            __state = default;
            if (!BonkipelagoSettings.DebugLoggingEnabled) return;
            __state = SaveTiming.WithReason("encounter " + rewardWindowType);
        }

        [HarmonyPriority(Priority.Last)]
        static void Finalizer(EEncounter rewardWindowType, SaveTiming.ReasonScope __state)
        {
            if (__state.Started == 0) return;
            __state.Dispose();
            Performance.LogElapsed("AddEncounter " + rewardWindowType, __state.Started, always: true);
        }
    }

    [HarmonyPatch(typeof(MyTime), "Pause")]
    internal static class PausePerformancePatch
    {
        [HarmonyPriority(Priority.First)]
        static void Prefix(out SaveTiming.ReasonScope __state)
        {
            __state = default;
            if (!BonkipelagoSettings.DebugLoggingEnabled) return;
            __state = SaveTiming.WithReason("pause");
        }

        [HarmonyPriority(Priority.Last)]
        static void Finalizer(SaveTiming.ReasonScope __state)
        {
            if (__state.Started == 0) return;
            __state.Dispose();
            Performance.LogElapsed("MyTime.Pause", __state.Started);
        }
    }

    [HarmonyPatch(typeof(SaveManager), "SaveProgression")]
    internal static class SaveProgressionPerformancePatch
    {
        [HarmonyPriority(Priority.First)]
        static void Prefix(out long __state)
        {
            __state = BonkipelagoSettings.DebugLoggingEnabled ? Stopwatch.GetTimestamp() : 0;
        }

        [HarmonyPriority(Priority.Last)]
        static void Finalizer(long __state)
        {
            Performance.LogElapsed("SaveProgression", __state);
        }
    }

    [HarmonyPatch(typeof(SaveManager), "SaveStats")]
    internal static class SaveStatsPerformancePatch
    {
        [HarmonyPriority(Priority.First)]
        static void Prefix(out SaveTiming.Stats __state)
            => __state = BonkipelagoSettings.DebugLoggingEnabled ? SaveTiming.Begin() : null;

        [HarmonyPriority(Priority.Last)]
        static void Finalizer(SaveTiming.Stats __state, Exception __exception)
        {
            if (__state != null)
                SaveTiming.End(__state, __exception);
        }
    }

    [HarmonyPatch(typeof(SaveManager), "SaveTemp")]
    internal static class StatsSaveTempPerformancePatch
    {
        [HarmonyPriority(Priority.First)]
        static void Prefix(string serializedJson, out long __state)
        {
            __state = 0;
            var stats = SaveTiming.Current;
            if (stats == null) return;
            __state = Stopwatch.GetTimestamp();
            if (stats.TempCalls++ == 0) stats.FirstTemp = __state;
            stats.Characters += serializedJson?.Length ?? 0;
            stats.TempDepth++;
        }

        [HarmonyPriority(Priority.Last)]
        static void Finalizer(long __state)
        {
            if (__state != 0 && SaveTiming.Current != null)
            {
                SaveTiming.Current.TempTicks += Stopwatch.GetTimestamp() - __state;
                SaveTiming.Current.TempDepth--;
            }
        }
    }

    [HarmonyPatch(typeof(SimpleEncryptor), "Encrypt")]
    internal static class StatsEncryptionPerformancePatch
    {
        [HarmonyPriority(Priority.First)]
        static void Prefix(out long __state)
        {
            __state = SaveTiming.Current == null ? 0 : Stopwatch.GetTimestamp();
        }

        [HarmonyPriority(Priority.Last)]
        static void Finalizer(long __state)
        {
            if (__state != 0 && SaveTiming.Current != null)
            {
                var elapsed = Stopwatch.GetTimestamp() - __state;
                SaveTiming.Current.EncryptTicks += elapsed;
                if (SaveTiming.Current.TempDepth > 0)
                    SaveTiming.Current.EncryptInTempTicks += elapsed;
            }
        }
    }
}