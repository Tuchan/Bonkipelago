#if MELONLOADER
using Il2Cpp;
using Il2CppAssets.Scripts._Data.Progression.Achievements.Challenges.ChallengeModifiers;
using Il2CppAssets.Scripts.Actors.Player;
using Il2CppAssets.Scripts.Managers;
using Il2CppAssets.Scripts.Utility;
using Il2CppAssets.Scripts.Saves___Serialization.Progression.Challenges;
#else
using Assets.Scripts._Data.Progression.Achievements.Challenges.ChallengeModifiers;
using Assets.Scripts.Actors.Player;
using Assets.Scripts.Managers;
using Assets.Scripts.Utility;
using Assets.Scripts.Saves___Serialization.Progression.Challenges;
#endif
using System.Collections;
using HarmonyLib;
using UnityEngine;

//todo: revisit this cause this sucks lol

namespace Bonkipelago
{
    internal enum FogMode
    {
        Off,
        Unlock,
        Progressive
    }

    internal static class MapFog
    {
        public static FogMode Mode { get; set; }
        public static int StartVision { get; set; } = 60;
        public static int Steps { get; set; } = 5;

        static ChallengeModifierBlind _modifier;
        static ChallengeData _data;
        static bool _applied;
        static string _blindKey;
        static GameObject _sphere;
        static object _fade;
        static object _step;
        static object _trapWait;
        static float _stepScale;
        static float _stepDensity;
        static float _trapVision;
        static bool _trap;

        internal static int CrowdTrapVision()
        {
            if (_trap) return 0;
            return IsOn() ? Mathf.Min(40, Mathf.FloorToInt(CurrentVision() * 0.65f)) : 40;
        }

        public static void BeginTrap(int vision, int duration)
        {
            if (duration < 1)
                return;
            StopTrapWait();
            _trapVision = vision;
            _trap = true;
            StopStep();
            if (_fade != null)
            {
                StopFade();
                DestroySphere();
                ReleaseModifier(false);
            }
            _trapWait = Loader.StartCoroutine(WaitTrap(duration));
            if (!IsInRun())
                return;
            if (!_applied)
                ApplyStage();
            SetVision(_trapVision);
            Log.Msg("Map fog trap " + vision + " for " + duration + "s");
        }

        static IEnumerator WaitTrap(float duration)
        {
            var end = MyTime.time + duration;
            while (MyTime.time < end)
                yield return null;
            _trapWait = null;
            EndTrap();
        }

        static void StopTrapWait()
        {
            if (_trapWait == null)
                return;
            Loader.StopCoroutine(_trapWait);
            _trapWait = null;
        }

        public static void EndTrap()
        {
            if (!_trap)
                return;
            _trap = false;
            StopTrapWait();
            if (IsOn() && (_applied || _sphere != null))
            {
                AnimateProgress();
                return;
            }
            if (IsOn())
                return;
            if (IsInRun())
            {
                Clear();
                return;
            }
            StopFade();
            ReleaseModifier(true);
            DestroySphere();
            var stage = MapController.currentStage;
            if (stage != null && IsOnStage())
                stage.ApplyFogAndSky(RenderSettings.sun);
        }

        public static void Keep()
        {
            if (!IsOn() || !IsInRun())
                return;
            if (_sphere == null)
                _sphere = FindBlindSphere();
            if (_applied && _sphere != null)
            {
                ShowProgress();
                return;
            }
            StopFade();
            _applied = false;
            ApplyStage();
            if (_trap)
                SetVision(_trapVision);
            else
                ShowProgress();
        }

        public static void OnStageGenerated()
        {
            StopFade();
            StopStep();
            DestroySphere();
            ReleaseModifier(false);
            if (_trap)
            {
                ApplyStage();
                SetVision(_trapVision);
                return;
            }
            if (!IsOn())
                return;
            ApplyStage();
            ShowProgress();
        }

        public static void Sync()
        {
            if (!IsOn())
            {
                Clear();
                return;
            }
            if (_fade != null)
            {
                StopFade();
                DestroySphere();
                _applied = false;
            }
            if (_applied || !IsInRun())
            {
                if (_applied)
                {
                    if (_trap)
                        SetVision(_trapVision);
                    else
                        AnimateProgress();
                }
                return;
            }
            ApplyStage();
            if (_trap)
                SetVision(_trapVision);
            else
                ShowProgress();
        }

        public static void Clear()
        {
            if (_trap && IsInRun() && IsOnStage())
                return;
            _trap = false;
            StopTrapWait();
            if (_fade != null)
                return;
            if (IsInRun() && (_applied || _sphere != null))
            {
                BeginFade();
                return;
            }
            FinishClear();
        }

        static void BeginFade()
        {
            ReleaseModifier(false);
            if (_sphere == null)
                _sphere = FindBlindSphere();
            var sphere = _sphere;
            if (sphere != null)
            {
                var driver = sphere.GetComponent<FogOfWar>();
                if (driver != null)
                    driver.enabled = false;
            }
            StopStep();
            _fade = Loader.StartCoroutine(FadeOut(sphere));
            Log.Msg("Map fog fading");
        }

        static IEnumerator FadeOut(GameObject sphere)
        {
            var stage = MapController.currentStage;
            var startScale = sphere != null ? sphere.transform.localScale : Vector3.one;
            var endScale = ClearScale(startScale);
            var startDensity = RenderSettings.fogDensity;
            var startColor = RenderSettings.fogColor;
            var endDensity = stage.fogIntensity;
            var endColor = stage.fogColor;
            var renderers = sphere != null ? sphere.GetComponentsInChildren<Renderer>(true) : null;
            var colors = renderers != null ? new Color[renderers.Length] : null;
            if (renderers != null)
            {
                for (var i = 0; i < renderers.Length; i++)
                    colors[i] = renderers[i].material.color;
            }

            return Blend(k =>
            {
                RenderSettings.fogDensity = Mathf.Lerp(startDensity, endDensity, k);
                RenderSettings.fogColor = Color.Lerp(startColor, endColor, k);
                if (sphere != null)
                {
                    var player = MyPlayer.Instance;
                    if (player != null)
                        sphere.transform.position = player.transform.position;
                    sphere.transform.localScale = Vector3.Lerp(startScale, endScale, k);
                }
                if (renderers != null)
                {
                    for (var i = 0; i < renderers.Length; i++)
                    {
                        var color = colors[i];
                        color.a = Mathf.Lerp(colors[i].a, 0f, k);
                        renderers[i].material.color = color;
                    }
                }
                if (k < 1f)
                    return;
                stage.ApplyFogAndSky(RenderSettings.sun);
                if (sphere != null)
                    UnityEngine.Object.Destroy(sphere);
                if (_sphere == sphere)
                    _sphere = null;
                _fade = null;
            });
        }

        static IEnumerator Blend(Action<float> apply)
        {
            var start = MyTime.time;
            while (MyTime.time < start + 2f)
            {
                apply(Mathf.SmoothStep(0f, 1f, (MyTime.time - start) / 2f));
                yield return null;
            }
            apply(1f);
        }

        static Vector3 ClearScale(Vector3 start)
        {
            var player = MyPlayer.Instance;
            if (player != null && player.fogOfWar != null)
                return player.fogOfWar.transform.localScale;
            return start * 3.5f;
        }

        static void SetVision(float scale)
        {
            if (_sphere == null)
                _sphere = FindBlindSphere();
            if (_sphere == null)
                return;
            _sphere.transform.localScale = new Vector3(scale, scale, scale);
        }

        static void ShowProgress()
        {
            StopStep();
            SetVision(CurrentVision());
            if (Mode != FogMode.Progressive)
                return;
            var stage = MapController.currentStage;
            if (stage == null)
                return;
            FogAt(Progress(), stage, out var density, out var color);
            RenderSettings.fogDensity = density;
            RenderSettings.fogColor = color;
        }

        static void AnimateProgress()
        {
            if (Mode != FogMode.Progressive)
            {
                ShowProgress();
                return;
            }
            var stage = MapController.currentStage;
            if (stage == null)
            {
                ShowProgress();
                return;
            }
            FogAt(Progress(), stage, out var endDensity, out var endColor);
            var endScale = CurrentVision();
            if (_step != null && Mathf.Approximately(_stepScale, endScale) && Mathf.Approximately(_stepDensity, endDensity))
                return;
            var startScale = SphereScale();
            var startDensity = RenderSettings.fogDensity;
            if (Mathf.Approximately(startScale, endScale) && Mathf.Approximately(startDensity, endDensity))
            {
                StopStep();
                RenderSettings.fogColor = endColor;
                return;
            }
            StopStep();
            _stepScale = endScale;
            _stepDensity = endDensity;
            _step = Loader.StartCoroutine(AnimateStep(startScale, endScale, startDensity, endDensity, RenderSettings.fogColor, endColor));
        }

        static IEnumerator AnimateStep(float startScale, float endScale, float startDensity, float endDensity, Color startColor, Color endColor)
        {
            var sphere = _sphere != null ? _sphere : FindBlindSphere();
            return Blend(k =>
            {
                var scale = Mathf.Lerp(startScale, endScale, k);
                if (sphere != null)
                    sphere.transform.localScale = new Vector3(scale, scale, scale);
                RenderSettings.fogDensity = Mathf.Lerp(startDensity, endDensity, k);
                RenderSettings.fogColor = Color.Lerp(startColor, endColor, k);
                if (k >= 1f)
                    _step = null;
            });
        }

        static void FogAt(float t, StageData stage, out float density, out Color color)
        {
            var sight = Mathf.Lerp(1f / 5f, 1f, t);
            density = stage.fogIntensity / sight;
            color = Color.Lerp(stage.fogColor * 0.5f, stage.fogColor, t);
        }

        static float SphereScale()
        {
            if (_sphere == null)
                _sphere = FindBlindSphere();
            if (_sphere == null)
                return CurrentVision();
            return _sphere.transform.localScale.x;
        }

        static void StopStep()
        {
            if (_step == null)
                return;
            Loader.StopCoroutine(_step);
            _step = null;
        }

        static float Progress()
        {
            if (Mode != FogMode.Progressive || Steps < 1)
                return 0f;
            var got = Save.FogProgress();
            if (got < 0)
                got = 0;
            if (got > Steps)
                got = Steps;
            return got / (float)Steps;
        }

        static bool IsOn()
        {
            if (Mode == FogMode.Off)
                return false;
            if (Mode == FogMode.Unlock)
                return !Save.IsMapVisible();
            if (Mode == FogMode.Progressive)
                return Steps >= 1 && Save.FogProgress() < Steps;
            return false;
        }

        static float CurrentVision()
        {
            if (Mode != FogMode.Progressive || Steps < 1)
                return StartVision;
            return Mathf.Lerp(StartVision, 200f, Progress());
        }

        static void StopFade()
        {
            if (_fade == null)
                return;
            Loader.StopCoroutine(_fade);
            _fade = null;
        }

        static void FinishClear()
        {
            StopFade();
            StopStep();
            ReleaseModifier(true);
            DestroySphere();
            if (!IsInRun())
                return;
            MapController.currentStage.ApplyFogAndSky(RenderSettings.sun);
        }

        static void ReleaseModifier(bool log)
        {
            if (_applied && _modifier != null)
            {
                _modifier.Cleanup();
                if (log)
                    Log.Msg("Map fog off");
            }
            UnregisterBlind();
            _applied = false;
        }

        static void DestroySphere()
        {
            _sphere = null;
            Cache.InvalidateObjects<FogOfWar>();
            var fogs = Cache.FindAllObjects<FogOfWar>();
            for (var i = 0; i < fogs.Length; i++)
            {
                var go = BlindClone(fogs[i]);
                if (go == null)
                    continue;
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        static void ApplyStage()
        {
            if (!FindModifier())
                return;

            try
            {
                _modifier.Init(_data);
                RegisterBlind();
                _modifier.OnGenerationComplete();
                _sphere = FindBlindSphere();
                if (!_applied)
                    Log.Msg("Map fog on");
                _applied = true;
            }
            catch (System.Exception e)
            {
                _applied = false;
                Log.Error("Map fog: " + e.GetBaseException().Message);
            }
        }

        static GameObject FindBlindSphere()
        {
            Cache.InvalidateObjects<FogOfWar>();
            var fogs = Cache.FindAllObjects<FogOfWar>();
            GameObject found = null;
            for (var i = 0; i < fogs.Length; i++)
            {
                var go = BlindClone(fogs[i]);
                if (go == null)
                    continue;
                if (found == null)
                    found = go;
                else
                    UnityEngine.Object.DestroyImmediate(go);
            }
            return found;
        }

        static GameObject BlindClone(FogOfWar fog)
        {
            if (fog == null)
                return null;
            var go = fog.gameObject;
            if (go.name != "ChallengeBlindSphere(Clone)")
                return null;
            if (!go.scene.IsValid())
                return null;
            return go;
        }

        static bool FindModifier()
        {
            if (_modifier != null && _data != null)
                return true;

            var manager = DataManager.Instance;
            if (manager == null || manager.maps == null)
                return false;

            var maps = manager.maps;
            for (var i = 0; i < maps.Count; i++)
            {
                var stages = maps[i].stages;
                if (stages == null)
                    continue;
                for (var s = 0; s < stages.Length; s++)
                {
                    var challenges = stages[s].challenges;
                    if (challenges == null)
                        continue;
                    for (var c = 0; c < challenges.Length; c++)
                    {
                        var challenge = challenges[c];
                        var modifiers = challenge.challengeModifiers;
                        if (modifiers == null)
                            continue;
                        for (var m = 0; m < modifiers.Length; m++)
                        {
                            var blind = modifiers[m].TryCast<ChallengeModifierBlind>();
                            if (blind == null)
                                continue;
                            _modifier = blind;
                            _data = challenge;
                            return true;
                        }
                    }
                }
            }

            Log.Warning("Map fog: Blind challenge modifier was not found");
            return false;
        }

        static void RegisterBlind()
        {
            var key = ChallengesTracker.MODIFIER_BLIND;
            if (string.IsNullOrEmpty(key))
                key = "blind";
            var names = ChallengesTracker.modifierNames;
            if (names == null || names.Contains(key))
                return;
            names.Add(key);
            _blindKey = key;
        }

        static void UnregisterBlind()
        {
            if (_blindKey == null)
                return;
            var names = ChallengesTracker.modifierNames;
            if (names != null)
                names.Remove(_blindKey);
            _blindKey = null;
        }

        static bool IsInRun()
        {
            var game = GameManager.Instance;
            return game != null && game.IsPlaying() && !game.isGameOver;
        }

        static bool IsOnStage()
        {
            var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;
            return scene == "GeneratedMap" || scene == "FinalBossMap";
        }
    }

    [HarmonyPatch(typeof(EffectManager), "OnMapGenerationComplete")]
    internal static class EffectManagerMapFogPatch
    {
        public static void Postfix()
        {
            MapFog.OnStageGenerated();
        }
    }
}