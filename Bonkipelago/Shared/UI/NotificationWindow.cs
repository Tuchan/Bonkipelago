#if MELONLOADER
using Il2Cpp;
using Il2CppCoffee.UIExtensions;
#else
using Coffee.UIExtensions;
#endif
using System.Collections;
using System.Reflection;
using HarmonyLib;
using Il2CppInterop.Runtime;
using UnityEngine;
using UnityEngine.UI;
using static UnityEngine.ParticleSystem;

namespace Bonkipelago.UI
{
    internal static class NotificationWindow
    {
        sealed record Notification(float Duration, Action<RectTransform> BuildContent, string Key);

        static readonly List<Notification> Pending = new();
        static CrystalFountain _crystals;
        static RectTransform _panel;
        static RectTransform _content;
        static CanvasGroup _group;
        static float _offset;
        static object _display;
        static object _animation;
        static double _started;

        internal static void Show(float duration, Action<RectTransform> buildContent, string key = null)
        {
            Dismiss(key);
            Pending.Add(new Notification(duration, buildContent, key));
            if (Pending.Count == 1)
                _display = Loader.StartCoroutine(Display());
        }

        internal static void Dismiss(string key)
        {
            if (key == null) return;
            var index = Pending.FindIndex(notification => notification.Key == key);
            if (index < 0) return;
            Pending.RemoveAt(index);
            if (index == 0) PlayNext();
        }

        internal static void Reset()
        {
            Pending.Clear();
            PlayNext();
        }

        internal static void Suspend()
        {
            if (_animation == null) return;
            var elapsed = (float)(Time.unscaledTimeAsDouble - _started);
            Stop();
            _display = Loader.StartCoroutine(Display(elapsed));
        }

        static void Stop()
        {
            if (_display != null) Loader.StopCoroutine(_display);
            if (_animation != null) Loader.StopCoroutine(_animation);
            _display = null;
            _animation = null;
            if (_panel != null) _panel.gameObject.SetActive(false);
        }

        static void PlayNext()
        {
            Stop();
            if (_content != null) UnityEngine.Object.Destroy(_content.gameObject);
            _content = null;
            if (Pending.Count > 0)
                _display = Loader.StartCoroutine(Display());
        }

        static IEnumerator Display(float elapsed = 0f)
        {
            yield return null;
            GameObject canvas;
            while (IsCovered() || (canvas = Cache.GetGameObjectWithoutError("AlwaysManagers/AlwaysUI/Canvas")) == null)
                yield return new WaitForSecondsRealtime(0.1f);

            var notification = Pending[0];
            if (_panel == null) Create(canvas.transform);
            if (_content == null)
            {
                _content = new GameObject("Content").AddComponent<RectTransform>();
                _content.SetParent(_panel, false);
                _content.sizeDelta = _panel.sizeDelta;
                try
                {
                    notification.BuildContent(_content);
                }
                catch (Exception error)
                {
                    Log.Error("Could not build notification: " + error);
                    Finish();
                    yield break;
                }
            }
            _panel.SetAsLastSibling();
            _panel.gameObject.SetActive(true);
            Place();
            _crystals?.Restart();
            PlayCompletionSound();
            _started = Time.unscaledTimeAsDouble - elapsed;
            _animation = Loader.StartCoroutine(Animate(notification.Duration));
            if (elapsed < notification.Duration)
                yield return new WaitForSecondsRealtime(notification.Duration - elapsed);
            Finish();
        }

        static void Finish()
        {
            _display = null;
            Pending.RemoveAt(0);
            PlayNext();
        }

        static bool IsCovered()
        {
            var transition = TransitionUI.Instance;
            if (MainMenuIntro.Visible || (transition != null && transition.IsTransitioning())) return true;
            if (!LogWindow.IsInRun() || PauseMenuWindows.IsUnlocksVisible()) return false;
            var ui = UiManager.Instance;
            var mapTitle = ui != null && ui.mapTile != null ? ui.mapTile.titleCanvasGroup : null;
            return mapTitle != null && mapTitle.isActiveAndEnabled && mapTitle.alpha > 0.01f;
        }

        internal static void Place()
        {
            if (_panel == null || !_panel.gameObject.activeSelf) return;
            var inRun = LogWindow.IsInRun() && !PauseMenuWindows.IsUnlocksVisible();
            _offset = inRun ? 205f : 58f;
            _panel.localScale = Vector3.one * (inRun ? 1f : 0.76f);
        }

        static IEnumerator Animate(float duration)
        {
            while (_panel != null)
            {
                var age = (float)(Time.unscaledTimeAsDouble - _started);
                var remaining = duration - age;
                const float fadeIn = 0.16f;
                const float fadeOut = 0.45f;
                var enter = Mathf.Clamp01(age / 0.35f);
                var leave = Mathf.SmoothStep(0f, 1f, 1f - remaining / fadeOut);
                _group.alpha = Mathf.Clamp01(age / fadeIn) * (1f - leave);
                _panel.anchoredPosition = Vector2.up * (32f * (1f - enter) * (1f - enter) + 22f * leave - _offset);

                _crystals?.Update(Mathf.Max(0f, age - fadeIn - 0.125f), Mathf.Clamp01((remaining - fadeOut) / 0.2f));
                yield return null;
            }
        }

        static void Create(Transform canvas)
        {
            _panel = new GameObject("NotificationWindow").AddComponent<RectTransform>();
            _panel.SetParent(canvas, false);
            _panel.anchorMin = _panel.anchorMax = new Vector2(0.5f, 1f);
            _panel.sizeDelta = new Vector2(576f, 140f);
            _group = _panel.gameObject.AddComponent<CanvasGroup>();
            _group.interactable = false;
            _group.blocksRaycasts = false;

            _crystals = CrystalFountain.Attach(_panel);
            var window = Cache.FindChild(canvas, "W_Resolution/Window");
            var shadow = Cache.FindChild(window, "Shadow")?.GetComponent<Image>();
            var border = Cache.FindChild(window, "Header/Border")?.GetComponent<Image>();
            WindowLayer("Shadow", shadow, 40f, new Color(1f, 1f, 1f, 0.5f));

            var backdrop = new GameObject("Backdrop").AddComponent<Image>();
            backdrop.rectTransform.SetParent(_panel, false);
            backdrop.rectTransform.sizeDelta = _panel.sizeDelta - Vector2.one * 8f;
            backdrop.raycastTarget = false;
            backdrop.color = new Color(0.11f, 0.14f, 0.12f);

            WindowLayer("Border", border, 0f, Color.white);
        }

        static void WindowLayer(string name, Image source, float padding, Color color)
        {
            if (source == null) return;
            var layer = new GameObject(name).AddComponent<Image>();
            layer.rectTransform.SetParent(_panel, false);
            layer.rectTransform.sizeDelta = _panel.sizeDelta + Vector2.one * padding;
            layer.raycastTarget = false;
            layer.sprite = source.sprite;
            layer.type = Image.Type.Sliced;
            layer.color = color;
        }

        static void PlayCompletionSound()
        {
            var audio = AudioManager.Instance;
            if (audio == null || audio.customSfx == null || audio.customSfx.s == null) return;

            AudioSource source;
            if (LogWindow.IsInRun())
            {
                var ui = UiManager.Instance;
                if (ui == null || ui.deathScreen == null || ui.deathScreen.victoryScreen == null) return;
                source = Cache.GetComponent<VictoryScreen>(ui.deathScreen.victoryScreen)?.sfx;
            }
            else
                source = Cache.GetComponent<ChargeShrine>("Background/General/ChargeShrine (1)")?.audioComplete;

            if (source != null && source.clip != null)
                audio.customSfx.s.PlayOneShot(source.clip, 1f);
        }

        sealed class CrystalFountain
        {
            const float EmissionRate = 12f;

            delegate void FlagSetter(ref IntPtr module, bool value);
            delegate void FloatSetter(ref IntPtr module, float value);
            delegate void ShapeSetter(ref IntPtr module, ParticleSystemShapeType value);
            delegate void VectorSetter(ref IntPtr module, ref Vector3 value);
            delegate void CurveSetter(ref IntPtr module, ref MinMaxCurveBlittable value);

            readonly UIParticle _ui;
            readonly ParticleSystem[] _streams;
            readonly FloatSetter _setSize = Bind<FloatSetter>("SizeOverLifetime", "sizeMultiplier");
            float _time;

            static T Bind<T>(string module, string property) where T : Delegate =>
                IL2CPP.ResolveICall<T>($"UnityEngine.ParticleSystem/{module}Module::set_{property}");

            internal static CrystalFountain Attach(Transform parent)
            {
                const string fountain = "Particles_UI/Levelup/Particles/CrystalBlueFountain";
                var source = LogWindow.IsInRun()
                    ? Cache.GetChildWithoutError("/GameUI", "GameUI/DeathScreen/TierVictoryScreen/" + fountain)
                    : Cache.GetChildWithoutError("/UI", "ItemPurchasedUI/Background/" + fountain);
                var particles = source?.GetComponent<ParticleSystem>();
                if (particles == null) return null;

                var host = new GameObject("Crystals").AddComponent<RectTransform>();
                host.SetParent(parent, false);
                host.gameObject.SetActive(false);
                try
                {
                    return new CrystalFountain(host, particles);
                }
                catch (Exception error)
                {
                    UnityEngine.Object.Destroy(host.gameObject);
                    Log.Warning("Could not set up notification crystals: " + error.Message);
                    return null;
                }
            }

            CrystalFountain(RectTransform host, ParticleSystem source)
            {
                _ui = host.gameObject.AddComponent<UIParticle>();
                _ui.raycastTarget = false;
                _ui.scale = 1f;
                _ui.useCustomView = true;
                _ui.customViewSize = 40f;

                var right = UnityEngine.Object.Instantiate(source, host, false);
                right.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
                right.transform.localRotation = Quaternion.identity;
                right.transform.localScale = Vector3.one;
                right.GetComponent<ParticleSystemRenderer>().material.SetFloat("_ExtraGlow", 1f);
                var main = right.main;
                main.startSpeedMultiplier = 0f;
                main.startColor = Palette();
                right.emission.burstCount = 0;
                var velocity = right.velocityOverLifetime;
                velocity.y = Range(-92f, 92f);
                velocity.z = Range(0f, 0f);
                ConfigureStrippedModules(right);

                var left = UnityEngine.Object.Instantiate(right, host, false);
                var module = left.Pointer;
                Bind<FloatSetter>("Main", "startDelayMultiplier")(ref module, 0.5f / EmissionRate);

                _streams = new[] { right, left };
                foreach (var stream in _streams)
                {
                    var side = stream == right ? 1f : -1f;
                    stream.transform.localPosition = Vector3.right * (side * 244f);
                    stream.velocityOverLifetime.x = Range(side * 288f, side * 288f);
                    for (var i = 0; i < stream.transform.childCount; i++)
                        UnityEngine.Object.Destroy(stream.transform.GetChild(i).gameObject);
                    _ui.particles.Add(stream);
                }
                host.gameObject.SetActive(true);
            }

            static MinMaxGradient Palette()
            {
                static GradientColorKey Tint(int step, byte r, byte g, byte b)
                {
                    float peak = Math.Max(r, Math.Max(g, b));
                    return new GradientColorKey { color = new Color(r / peak, g / peak, b / peak), time = step / 6f };
                }

                var gradient = new Gradient
                {
                    mode = GradientMode.Fixed,
                    colorKeys = new[]
                    {
                        Tint(1, 0xC9, 0x76, 0x82), Tint(2, 0xEE, 0xE3, 0x91), Tint(3, 0x75, 0x7E, 0xBD),
                        Tint(4, 0xD9, 0xA0, 0x7D), Tint(5, 0xCA, 0x94, 0xC2), Tint(6, 0x75, 0xC2, 0x75)
                    }
                };
                return new MinMaxGradient { m_Mode = ParticleSystemGradientMode.Gradient, m_GradientMax = gradient };
            }

            static void ConfigureStrippedModules(ParticleSystem stream)
            {
                var module = stream.Pointer;
                void Main(string property, float value) => Bind<FloatSetter>("Main", property)(ref module, value);
                void Enabled(string name, bool value) => Bind<FlagSetter>(name, "enabled")(ref module, value);
                void Curve(string name, string property, MinMaxCurveBlittable curve) =>
                    Bind<CurveSetter>(name, property + "Blittable_Injected")(ref module, ref curve);

                Bind<FlagSetter>("Main", "loop")(ref module, true);
                Main("duration", 0.5f);
                Main("simulationSpeed", 1f);
                Main("gravityModifierMultiplier", 0f);
                Curve("Main", "startLifetime", new MinMaxCurve(1f));
                Curve("Main", "startSize", Range(32f, 60f));
                Bind<FloatSetter>("Emission", "rateOverTimeMultiplier")(ref module, EmissionRate);
                Enabled("LimitVelocityOverLifetime", false);
                Enabled("VelocityOverLifetime", true);

                var box = new Vector3(0f, 0f, 68f);
                Bind<ShapeSetter>("Shape", "shapeType")(ref module, ParticleSystemShapeType.Box);
                Bind<VectorSetter>("Shape", "scale_Injected")(ref module, ref box);

                const float spin = 120f * Mathf.Deg2Rad;
                Curve("RotationOverLifetime", "z", Range(-spin, spin));
                var size = new AnimationCurve();
                size.AddKey(new Keyframe(0f, 0f, 0f, Mathf.PI));
                size.AddKey(new Keyframe(0.5f, 1f));
                size.AddKey(new Keyframe(1f, 0f, -Mathf.PI, 0f));
                Curve("SizeOverLifetime", "size", new MinMaxCurve
                {
                    m_Mode = ParticleSystemCurveMode.Curve,
                    m_CurveMultiplier = 1f,
                    m_CurveMax = size
                });
            }

            static MinMaxCurve Range(float min, float max) => new()
            {
                m_Mode = ParticleSystemCurveMode.TwoConstants, m_ConstantMin = min, m_ConstantMax = max
            };

            internal void Restart()
            {
                _ui.Pause();
                _ui.Clear();
                _time = 0f;
            }

            internal void Update(float age, float scale)
            {
                if (age <= 0f || scale <= 0.03f)
                {
                    if (_time > 0f) Restart();
                    return;
                }
                var boost = 1f - MathF.Pow(Mathf.Clamp01(1f - age / 0.84f), 4f);
                var time = age * 0.65f + boost;
                var delta = time - _time;
                foreach (var stream in _streams)
                {
                    if (_time == 0f || scale < 1f)
                    {
                        var module = stream.Pointer;
                        _setSize(ref module, scale);
                    }
                    stream.Simulate(delta, false, _time == 0f, delta > 0.1f);
                }
                _time = time;
            }
        }
    }

    [HarmonyPatch]
    internal static class NotificationWindowTransition
    {
        static IEnumerable<MethodBase> TargetMethods()
        {
            yield return AccessTools.Method(typeof(TransitionUI), nameof(TransitionUI.StartTransition));
            yield return AccessTools.Method(typeof(MapTitle), nameof(MapTitle.StartAnimation));
        }

        static void Postfix()
        {
            NotificationWindow.Suspend();
        }
    }
}
