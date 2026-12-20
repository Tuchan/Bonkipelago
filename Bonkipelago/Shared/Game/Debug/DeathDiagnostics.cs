// Menu fails to initialize when returning to the main menu after dying.
// https://github.com/tuchan/Bonkipelago/issues/1 (please don't snipe the first issue ok thanks)

#if MELONLOADER
using Il2Cpp;
using Il2CppAssets.Scripts.Saves___Serialization.Progression.Challenges;
using Il2CppAssets.Scripts.Managers;
#else
using Assets.Scripts.Saves___Serialization.Progression.Challenges;
using Assets.Scripts.Managers;
#endif
using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Bonkipelago
{
    internal static class DeathDiagnostics
    {
        static bool _tracing;
        internal static bool Active => _tracing && BonkipelagoSettings.DebugLoggingEnabled;
        static int _death;
        static float _started, _nextSample, _nextHeartbeat;
        static Transform _screen;
        static readonly string[] Paths =
        {
            "B_Continue",
            "StatsWindows/W_Stats/WindowLayers/Content/Buttons/B_Continue"
        };
        static readonly string[] _last = new string[2];

        internal static void Begin()
        {
            _tracing = BonkipelagoSettings.DebugLoggingEnabled;
            if (!_tracing) return;
            _death++;
            _started = Time.realtimeSinceStartup;
            _nextSample = 0;
            _nextHeartbeat = _started + 5;
            _screen = null;
            Array.Clear(_last, 0, _last.Length);
            DeathAnimationTracePatch.Reset();
            Write("death observed; scene=" + SceneManager.GetActiveScene().name
                + "; timeScale=" + Time.timeScale + "; connected=" + Network.IsConnectionActive()
                + "; deathLinkThreshold=" + Network.deathLinkThreshold);
        }

        internal static void Write(string message)
        {
            if (!Active) return;
            try { Log.Warning($"[DeathTrace #{_death} +{Time.realtimeSinceStartup - _started:F3}s] {message}"); }
            catch { }
        }

        internal static void Observe(DeathScreen screen)
        {
            if (screen != null) _screen = screen.transform;
        }

        internal static void Scene(string phase, string name)
        {
            if (Active) Write(phase + ": " + name);
            if (phase == "scene initialized" && name == "MainMenu")
            {
                Write("return to main menu complete");
                _tracing = false;
                _screen = null;
            }
        }

        internal static void RunStarted()
        {
            Write("new run started");
            _tracing = false;
            _screen = null;
        }

        internal static bool IsContinue(Component component)
        {
            if (!Active || component == null || component.name != "B_Continue") return false;
            for (var parent = component.transform.parent; parent != null; parent = parent.parent)
                if (parent.name == "DeathScreen") return true;
            return false;
        }

        internal static void Tick()
        {
            if (!Active || Time.realtimeSinceStartup < _nextSample) return;
            _nextSample = Time.realtimeSinceStartup + 0.1f;
            try
            {
                if (_screen == null)
                {
                    var screens = Cache.FindObjects<DeathScreen>(true);
                    if (screens.Length > 0) Observe(screens[0]);
                }
                for (var i = 0; i < Paths.Length; i++)
                {
                    var node = _screen == null ? null : _screen.Find(Paths[i]);
                    var state = "missing";
                    if (node != null)
                    {
                        var button = node.GetComponent<Button>();
                        var scale = node.localScale.x;
                        state = "active=" + node.gameObject.activeInHierarchy
                            + "; scale=" + (scale < 0.01f ? "hidden" : scale < 0.99f ? "growing" : "full")
                            + "; interactable=" + (button != null && button.IsInteractable());
                    }
                    if (state == _last[i]) continue;
                    _last[i] = state;
                    Write(Paths[i] + ": " + state);
                }
                if (Time.realtimeSinceStartup >= _nextHeartbeat)
                {
                    _nextHeartbeat = Time.realtimeSinceStartup + 5;
                    var game = GameManager.Instance;
                    Write("heartbeat; scene=" + SceneManager.GetActiveScene().name
                        + "; timeScale=" + Time.timeScale
                        + "; gameOver=" + (game != null && game.isGameOver));
                }
            }
            catch (Exception error)
            {
                Write("UI observation failed: " + error);
                _screen = null;
                _nextSample = Time.realtimeSinceStartup + 5;
            }
        }
    }

    [HarmonyPatch]
    internal static class DeathFlowTracePatch
    {
        static IEnumerable<MethodBase> TargetMethods()
        {
            yield return AccessTools.Method(typeof(GameManager), "OnDied");
            foreach (var name in new[] { "StartDeathScreen", "ShowStats", "ShowLeaderboard", "HideVictoryScreen", "GoToMenu", "Restart", "OnDestroy" })
                yield return AccessTools.Method(typeof(DeathScreen), name);
            yield return AccessTools.Method(typeof(DeathStatsUi), "Start");
            yield return AccessTools.Method(typeof(DeathStatsUi), "ShowInventory");
            yield return AccessTools.Method(typeof(ChallengesTracker), "OnGameOver");
            yield return AccessTools.Method(typeof(SaveManager), "SaveStats");
            yield return AccessTools.Method(typeof(SaveManager), "SaveProgression");
            yield return AccessTools.Method(typeof(LoadingScreen), "LoadSceneAsync");
            yield return AccessTools.Method(typeof(MusicController), "OnSceneTransitionStart");
            yield return AccessTools.Method(typeof(ButtonManager), "ForceHoverButton");
            yield return AccessTools.Method(typeof(TransitionUI), "LoadMenu");
        }

        [HarmonyPriority(Priority.First)]
        static void Prefix(object __instance, MethodBase __originalMethod, out bool __state)
        {
            if (__originalMethod.DeclaringType == typeof(GameManager)) DeathDiagnostics.Begin();
            __state = DeathDiagnostics.Active;
            if (!__state) return;
            if (__instance is DeathScreen screen) DeathDiagnostics.Observe(screen);
            DeathDiagnostics.Write("enter " + __originalMethod.DeclaringType.Name + "." + __originalMethod.Name);
        }

        [HarmonyPriority(Priority.Last)]
        static void Finalizer(MethodBase __originalMethod, bool __state, Exception __exception)
        {
            if (!__state) return;
            DeathDiagnostics.Write((__exception == null ? "exit " : "FAILED ")
                + __originalMethod.DeclaringType.Name + "." + __originalMethod.Name
                + (__exception == null ? "" : ": " + __exception));
        }
    }

    [HarmonyPatch]
    internal static class DeathAnimationTracePatch
    {
        static readonly Dictionary<MethodBase, int> LastState = new();

        static IEnumerable<MethodBase> TargetMethods()
        {
            foreach (var owner in new[] { typeof(GameManager), typeof(DeathScreen) })
                foreach (var type in owner.GetNestedTypes(BindingFlags.Public | BindingFlags.NonPublic))
                    if (type.Name.StartsWith("_DoDeathAnimation_d__") || type.Name.StartsWith("_DoTransition_d__"))
                    {
                        var method = AccessTools.Method(type, "MoveNext");
                        if (method != null) yield return method;
                    }
        }

        internal static void Reset()
        {
            LastState.Clear();
        }

        static void Prefix(object __instance, MethodBase __originalMethod)
        {
            if (!DeathDiagnostics.Active) return;
            try
            {
                var property = AccessTools.Property(__originalMethod.DeclaringType, "__1__state");
                if (property == null) return;
                var state = (int)property.GetValue(__instance);
                if (LastState.TryGetValue(__originalMethod, out var previous) && previous == state) return;
                LastState[__originalMethod] = state;
                DeathDiagnostics.Write(__originalMethod.DeclaringType.Name + " resume; state=" + state);
            }
            catch (Exception error) { DeathDiagnostics.Write("animation observation failed: " + error); }
        }

        static void Postfix(MethodBase __originalMethod, bool __result)
        {
            if (!__result && DeathDiagnostics.Active)
                DeathDiagnostics.Write(__originalMethod.DeclaringType.Name + " completed");
        }

        static void Finalizer(MethodBase __originalMethod, Exception __exception)
        {
            if (__exception != null && DeathDiagnostics.Active)
                DeathDiagnostics.Write(__originalMethod.DeclaringType.Name + " FAILED: " + __exception);
        }
    }

    [HarmonyPatch]
    internal static class DeathContinueTracePatch
    {
        static IEnumerable<MethodBase> TargetMethods()
        {
            yield return AccessTools.Method(typeof(Button), "OnPointerClick");
            yield return AccessTools.Method(typeof(Button), "OnSubmit");
            foreach (var name in new[] { "Scale", "ScaleIn", "CrossFadeAndScaleIn", "CrossFade" })
                yield return AccessTools.Method(typeof(UiAnimation), name);
        }

        [HarmonyPriority(Priority.First)]
        static void Prefix(Component __instance, MethodBase __originalMethod, out bool __state)
        {
            __state = DeathDiagnostics.IsContinue(__instance);
            if (__state) DeathDiagnostics.Write("Continue enter: " + __originalMethod.DeclaringType.Name
                + "." + __originalMethod.Name + "; parent=" + __instance.transform.parent.name);
        }

        [HarmonyPriority(Priority.Last)]
        static void Finalizer(MethodBase __originalMethod, bool __state, Exception __exception)
        {
            if (__state) DeathDiagnostics.Write("Continue exit: " + __originalMethod.DeclaringType.Name + "." + __originalMethod.Name
                + (__exception == null ? "" : "; FAILED: " + __exception));
        }
    }
}