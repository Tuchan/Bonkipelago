#if MELONLOADER
using Il2Cpp;
using Il2CppAssets.Scripts.Actors.Player;
#else
using Assets.Scripts.Actors.Player;
#endif
using System;
using System.Collections.Generic;
using System.Reflection;
using Bonkipelago.UI;
using HarmonyLib;
using Il2CppInterop.Runtime.InteropTypes;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Bonkipelago
{
    internal static class RunStartupDiagnostics
    {
        const string MapScene = "GeneratedMap";
        const string MissingChestStat = "Failed to get stat: ChestIncreaseMultiplier";
        const float StartupTimeout = 30f;
        const float RecoveryGrace = 1f;
        const int TraceLimit = 96;

        sealed class Attempt
        {
            public readonly string Id = Guid.NewGuid().ToString("N")[..8];
            public readonly DateTime Created = DateTime.UtcNow;
            public readonly float Started = Time.realtimeSinceStartup;
            public readonly Queue<string> Events = new();
            public readonly Dictionary<MethodBase, (IntPtr Instance, int State)> CoroutineStates = new();
            public string Selection = "selection unavailable";
            public int? FailedScene;
            public float RecoverAfter;
            public bool ReportedTimeout;

            public void Record(string message)
            {
                if (Events.Count >= TraceLimit)
                    Events.Dequeue();
                Events.Enqueue($"+{Time.realtimeSinceStartup - Started:F3}s frame={Time.frameCount} {message}");
            }
        }

        static Attempt _attempt;

        internal static void Begin(MapSelectionUi menu)
        {
            var attempt = new Attempt();
            _attempt = attempt;
            try
            {
                var config = menu.runConfig;
                var map = config?.mapData;
                var stage = config?.stageData;
                attempt.Selection = $"character={CharacterMenu.selectedCharacter}; "
                    + $"map={(map != null ? map.eMap.ToString() : "missing")}; "
                    + $"tierIndex={config?.mapTierIndex}; stage={(stage != null ? stage.name : "missing")}";
                if (BonkipelagoSettings.DebugLoggingEnabled)
                {
                    attempt.Record("map confirmed");
                    Log.Warning($"[RunStartup {attempt.Id}] {attempt.Selection}");
                }
            }
            catch (Exception error)
            {
                attempt.Record("could not read map selection: " + error.Message);
            }
        }

        internal static void SceneLoaded(string name)
        {
            var attempt = _attempt;
            if (attempt == null)
                return;
            if (BonkipelagoSettings.DebugLoggingEnabled)
                attempt.Record("scene loaded: " + name);
            if (name == "MainMenu")
                _attempt = null;
        }

        internal static void Method(MethodBase method, object instance, bool entering, Exception error = null)
        {
            var attempt = _attempt;
            if (attempt == null || (error == null && !BonkipelagoSettings.DebugLoggingEnabled))
                return;

            var name = method.DeclaringType.Name + "." + method.Name;
            try
            {
                var phase = entering ? "enter" : error == null ? "exit" : "failed";
                attempt.Record($"{phase} {name}; instance={Identity(instance as Il2CppObjectBase)}");
                if (error != null)
                    attempt.Record(error.ToString());
                attempt.Record(ReadState());

                if (!entering && method.DeclaringType == typeof(SpawnInteractables))
                    ObserveChestFailure(attempt, error);
            }
            catch (Exception failure)
            {
                attempt.Record($"{name} observation failed: {failure.Message}");
            }
        }

        internal static void Coroutine(MethodBase method, object instance, PropertyInfo stateProperty)
        {
            var attempt = _attempt;
            if (attempt == null)
                return;
            try
            {
                var coroutine = (Il2CppObjectBase)instance;
                var state = (Instance: coroutine.Pointer, State: (int)stateProperty.GetValue(instance));
                if (attempt.CoroutineStates.TryGetValue(method, out var previous) && previous == state)
                    return;
                attempt.CoroutineStates[method] = state;
                attempt.Record($"{method.DeclaringType.Name} resume state={state.State}; {ReadState()}");
            }
            catch (Exception error)
            {
                attempt.Record("coroutine observation failed: " + error.Message);
            }
        }

        internal static void CoroutineEnded(MethodBase method, Exception error)
        {
            var attempt = _attempt;
            if (attempt == null || (error == null && !BonkipelagoSettings.DebugLoggingEnabled))
                return;
            attempt.CoroutineStates.Remove(method);
            attempt.Record(method.DeclaringType.Name + (error == null ? " ended" : " failed: " + error));
        }

        static void ObserveChestFailure(Attempt attempt, Exception error)
        {
            if (error == null || attempt.FailedScene.HasValue
                || !error.Message.Contains(MissingChestStat, StringComparison.Ordinal))
                return;

            var scene = SceneManager.GetActiveScene();
            if (scene.name != MapScene)
                return;

            attempt.FailedScene = scene.handle;
            attempt.RecoverAfter = Time.realtimeSinceStartup + RecoveryGrace;
            WriteReport(attempt, "chest setup failed because the player inventory was unavailable");
        }

        internal static void Tick()
        {
            var attempt = _attempt;
            if (attempt == null)
                return;
            try
            {
                var now = Time.realtimeSinceStartup;
                var scene = SceneManager.GetActiveScene();
                if (attempt.FailedScene is int failedScene && scene.handle != failedScene)
                {
                    Finish(attempt, "scene changed before recovery");
                    return;
                }

                var game = GameManager.Instance;
                if (scene.name == MapScene && game != null && game.IsPlaying())
                {
                    if (attempt.FailedScene.HasValue || attempt.ReportedTimeout || game.GetPlayerInventory() == null)
                        Finish(attempt, "the game reached StartPlaying");
                    else
                        _attempt = null;
                    return;
                }

                if (attempt.FailedScene.HasValue && now >= attempt.RecoverAfter)
                {
                    if (game != null && game.GetPlayerInventory() != null)
                    {
                        Finish(attempt, "inventory became available before recovery");
                        return;
                    }
                    var transition = TransitionUI.Instance;
                    if ((game == null || !game.isGameOver) && transition != null && !transition.IsTransitioning())
                    {
                        Finish(attempt, "confirmed startup failure, returning to the main menu");
                        Time.timeScale = 1f;
                        transition.LoadMenu();
                        LogWindow.AppendLine("<color=red><b>The run could not start.</b> Returning to the main menu.</color>");
                        return;
                    }
                }

                if (!attempt.ReportedTimeout && now - attempt.Started >= StartupTimeout)
                {
                    attempt.ReportedTimeout = true;
                    attempt.Record(ReadState());
                    WriteReport(attempt, "startup did not reach gameplay within 30 seconds");
                }
            }
            catch (Exception error)
            {
                _attempt = null;
                attempt.Record("startup diagnostics or recovery failed: " + error);
                WriteReport(attempt, "startup observation stopped");
            }
        }

        static void Finish(Attempt attempt, string reason)
        {
            _attempt = null;
            attempt.Record(reason + "; " + ReadState());
            WriteReport(attempt, reason);
        }

        static string ReadState()
        {
            try { return DescribeState(); }
            catch (Exception error) { return "state observation failed: " + error.Message; }
        }

        static string DescribeState()
        {
            var game = GameManager.Instance;
            var player = MyPlayer.Instance;
            var current = game != null ? game.GetPlayerInventory() : null;
            var attached = player != null ? player.inventory : null;
            var transition = TransitionUI.Instance;
            var playerId = ReferenceEquals(player, null) ? "missing" : player == null ? "destroyed" : Identity(player);
            return $"scene={SceneManager.GetActiveScene().name}; "
                + $"playing={game != null && game.IsPlaying()}; gameOver={game != null && game.isGameOver}; "
                + $"player={playerId}; active={player != null && player.gameObject.activeInHierarchy}; "
                + $"inventory={Identity(attached)}; currentInventory={Identity(current)}; "
                + $"transitioning={transition != null && transition.IsTransitioning()}; timeScale={Time.timeScale}";
        }

        static string Identity(Il2CppObjectBase value)
            => value == null ? "missing" : $"0x{value.Pointer:X}";

        static void WriteReport(Attempt attempt, string reason)
        {
            try
            {
                var name = $"run-start-{attempt.Created:yyyyMMdd-HHmmssfff}-{attempt.Id}.txt";
                var header = $"Run startup {attempt.Id} at {attempt.Created:O}\n"
                    + $"Bonkipelago {ModVersion.Value}, Megabonk {Application.version}\n"
                    + $"{attempt.Selection}\n{reason}\n";
                var path = DebugLogHistory.Write(PlayDump.Folder(), name,
                    header + string.Join(Environment.NewLine, attempt.Events) + Environment.NewLine);
                Log.Warning($"[RunStartup {attempt.Id}] {reason}. Report: {path}");
            }
            catch (Exception error)
            {
                Log.Warning($"[RunStartup {attempt.Id}] Could not save startup report: {error.Message}");
            }
        }
    }

    [HarmonyPatch]
    internal static class RunStartupMethodPatch
    {
        static IEnumerable<MethodBase> TargetMethods()
        {
            yield return AccessTools.Method(typeof(MapGenerationController), "GenerateMap");
            yield return AccessTools.Method(typeof(SpawnPlayerPortal), nameof(SpawnPlayerPortal.StartPortal));
            yield return AccessTools.Method(typeof(MyPlayer), nameof(MyPlayer.Spawn));
            yield return AccessTools.Method(typeof(MyPlayer), nameof(MyPlayer.StartPlayer));
            yield return AccessTools.Method(typeof(SpawnInteractables), nameof(SpawnInteractables.SpawnChests));
            yield return AccessTools.Method(typeof(GameManager), nameof(GameManager.StartPlaying));
        }

        [HarmonyPriority(Priority.First)]
        static void Prefix(MethodBase __originalMethod, object __instance)
            => RunStartupDiagnostics.Method(__originalMethod, __instance, entering: true);

        [HarmonyPriority(Priority.Last)]
        static void Finalizer(MethodBase __originalMethod, object __instance, Exception __exception)
            => RunStartupDiagnostics.Method(__originalMethod, __instance, entering: false, error: __exception);
    }

    [HarmonyPatch]
    internal static class RunStartupCoroutinePatch
    {
        static readonly Dictionary<MethodBase, PropertyInfo> StateProperties = new();

        static IEnumerable<MethodBase> TargetMethods()
        {
            foreach (var (owner, prefix) in new[]
            {
                (typeof(MapGenerationController), "_GenerateMap_d__"),
                (typeof(SpawnPlayerPortal), "_DoPortal_d__"),
            })
            {
                foreach (var nested in owner.GetNestedTypes(BindingFlags.Public | BindingFlags.NonPublic))
                {
                    if (!nested.Name.StartsWith(prefix, StringComparison.Ordinal))
                        continue;
                    var method = AccessTools.Method(nested, "MoveNext");
                    var property = AccessTools.Property(nested, "__1__state");
                    if (method == null || property == null)
                        continue;
                    StateProperties[method] = property;
                    yield return method;
                }
            }
        }

        static void Prefix(MethodBase __originalMethod, object __instance)
        {
            if (BonkipelagoSettings.DebugLoggingEnabled && StateProperties.TryGetValue(__originalMethod, out var property))
                RunStartupDiagnostics.Coroutine(__originalMethod, __instance, property);
        }

        static void Finalizer(MethodBase __originalMethod, bool __result, Exception __exception)
        {
            if (__exception != null || !__result)
                RunStartupDiagnostics.CoroutineEnded(__originalMethod, __exception);
        }
    }
}
