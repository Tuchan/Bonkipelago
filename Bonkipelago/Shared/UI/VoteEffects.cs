#if MELONLOADER
using Il2Cpp;
#endif
using UnityEngine;
using UnityEngine.UI;

namespace Bonkipelago.UI
{
    internal static class VoteEffects
    {
        struct Spark
        {
            internal RawImage Image;
            internal RectTransform Rect;
            internal Vector2 Velocity;
            internal float Gravity;
            internal float Drag;
            internal float Spin;
            internal bool Streak;
            internal float Start;
            internal float Life;
            internal Color Tint;
        }

        static readonly (float Side, float Vertical)[] BurstCorners =
        {
            (-1f, -1f), (1f, -1f),
            (-1f, 1f), (1f, 1f)
        };
        static readonly Spark[] Sparks = new Spark[64];
        static readonly System.Random Random = new();
        static int _next;
        static int _active;
        internal static bool Active => _active > 0;
        static Texture2D _shine;
        static int _total;
        static double _nextVoteSound;
        static AudioClip _open;
        static AudioClip _vote;
        static AudioClip _shake;
        static AudioClip _find;
        static AudioClip _trap;

        internal static void Open(RectTransform panel)
        {
            _total = 0;
            _nextVoteSound = 0;
            if (_open == null || _vote == null || _shake == null || _find == null || _trap == null)
            {
                foreach (var clip in Cache.FindAllObjects<AudioClip>())
                {
                    if (clip == null) continue;
                    switch (clip.name)
                    {
                        case "NewButton": _open = clip; break;
                        case "Select": _vote = clip; break;
                        case "ChestShake": _shake = clip; break;
                        case "ChestFind": _find = clip; break;
                        case "DarknessStart": _trap = clip; break;
                    }
                }
            }
            Play(_open, 0.85f);
            PanelBurst(panel);
        }

        internal static void PanelBurst(RectTransform panel)
        {
            Clear();
            if (!BonkipelagoSettings.VoteParticles) return;
            if (_shine == null)
                _shine = Array.Find(Cache.FindAllObjects<Texture2D>(), texture => texture != null && texture.name == "ShinePixel");
            var purple = new Color(0.73f, 0.51f, 1f);
            foreach (var (side, vertical) in BurstCorners)
            {
                var direction = Mathf.Atan2(side, vertical);
                for (int i = 0; i < 7; i++)
                {
                    var origin = new Vector2(
                        0.5f + side * Range(0.03f, 0.49f),
                        0.5f + vertical * Range(0.04f, 0.48f));
                    var angle = direction + Range(-1.05f, 1.05f);
                    var speed = Range(90f, 230f);
                    var delay = Range(0.03f, 0.065f);
                    if (i < 2)
                        Emit(panel, origin, purple, delay, angle, Range(310f, 490f), streak: true);
                    Emit(panel, origin, purple, delay, angle, speed);
                }
            }
        }

        internal static void UpdateTotal(int total)
        {
            var increased = total > _total;
            _total = total;
            if (!increased || _vote == null) return;

            var now = Time.unscaledTimeAsDouble;
            if (now < _nextVoteSound) return;
            _nextVoteSound = now + 0.05;
            Play(_vote, 0.8f);
        }

        internal static void Highlight(bool first)
        {
            var audio = AudioManager.Instance;
            if (first) Play(_shake, 0.9f);
            else if (audio != null && audio.uiSelect != null) audio.uiSelect.Play(0f, 0.65f);
        }

        internal static void Winner(RectTransform panel, RectTransform bar, Color color, bool isTrap)
        {
            if (isTrap) Play(_trap, 1f);
            else Play(_find, 1f);
            if (!BonkipelagoSettings.VoteParticles) return;
            var track = bar.parent.GetComponent<RectTransform>();
            var left = track.anchorMin.x;
            var right = track.anchorMax.x;
            var bottom = track.anchorMin.y;
            var top = track.anchorMax.y;
            const int count = 30;
            for (int i = 0; i < count; i++)
            {
                var x = (i + Range(0f, 1f)) / count;
                var origin = new Vector2(Mathf.Lerp(left, right, x), Range(bottom, top));
                var angle = (x - 0.5f) * 0.9f + Range(-0.7f, 0.7f);
                if (i % 5 == 2)
                    Emit(panel, origin, color, 0f, angle, Range(385f, 575f), streak: true);
                Emit(panel, origin, color, Range(0f, 0.075f), angle, Range(145f, 290f));
            }
        }

        static void Play(AudioClip clip, float volume)
        {
            var audio = AudioManager.Instance;
            if (audio != null && audio.customSfx != null && audio.customSfx.s != null && clip != null)
                audio.customSfx.s.PlayOneShot(clip, volume);
            else if (audio != null && audio.uiClick != null)
                audio.uiClick.Play(0f, volume);
        }

        static float Range(float min, float max) => min + (max - min) * (float)Random.NextDouble();

        static void Emit(RectTransform panel, Vector2 anchor, Color tint, float delay, float angle, float speed, bool streak = false)
        {
            ref var spark = ref Sparks[_next];
            _next = (_next + 1) % Sparks.Length;
            if (spark.Image == null)
            {
                var go = new GameObject("VoteSpark");
                spark.Rect = go.AddComponent<RectTransform>();
                spark.Rect.SetParent(panel, false);
                spark.Image = go.AddComponent<RawImage>();
                spark.Image.raycastTarget = false;
            }
            var scale = ChatVoteOverlay.Scale(panel.rect.size);
            var mass = Range(0f, 1f);
            var glint = !streak && _shine != null && mass > 0.76f;
            var size = glint ? Range(14f, 21f) : 2.5f + 3f * mass;
            if (spark.Life == 0f) _active++;
            spark.Streak = streak;
            spark.Start = Time.unscaledTime + delay;
            spark.Life = streak ? Range(0.12f, 0.18f) : Range(0.26f, 0.45f) + mass * 0.13f;
            spark.Velocity = new Vector2(Mathf.Sin(angle), Mathf.Cos(angle)) * (speed * scale);
            spark.Gravity = streak ? 0f : 660f * scale;
            spark.Drag = streak ? 11f : Mathf.Lerp(6f, 2.5f, mass);
            spark.Spin = Range(-260f, 260f);
            spark.Tint = Color.Lerp(tint, Color.white, streak ? 0.65f : Range(0f, 0.48f));
            spark.Image.enabled = false;
            spark.Image.texture = glint ? _shine : null;
            spark.Rect.anchorMin = spark.Rect.anchorMax = anchor;
            spark.Rect.sizeDelta = streak ? new Vector2(3f, speed * 0.032f) * scale : Vector2.one * (size * scale);
            if (streak) spark.Rect.localEulerAngles = Vector3.forward * (-angle * Mathf.Rad2Deg);
        }

        internal static void Tick()
        {
            if (_active == 0) return;
            for (int i = 0; i < Sparks.Length; i++)
            {
                ref var spark = ref Sparks[i];
                if (spark.Life == 0f) continue;
                var age = Time.unscaledTime - spark.Start;
                if (age >= spark.Life || spark.Image == null)
                {
                    if (spark.Image != null) spark.Image.enabled = false;
                    spark.Life = 0f;
                    _active--;
                    continue;
                }
                if (age < 0f) continue;
                var progress = age / spark.Life;
                var speedRatio = Mathf.Exp(-spark.Drag * age);
                var travel = (1f - speedRatio) / spark.Drag;
                spark.Rect.anchoredPosition = spark.Velocity * travel + Vector2.down * (spark.Gravity * (age - travel) / spark.Drag);
                if (spark.Streak)
                    spark.Rect.localScale = new Vector3(1f - progress, speedRatio, 1f);
                else
                {
                    spark.Rect.localEulerAngles = Vector3.forward * (spark.Spin * age);
                    spark.Rect.localScale = Vector3.one * (1f - 0.65f * progress * progress);
                }
                var color = spark.Tint;
                color.a *= Mathf.SmoothStep(1f, 0f, (progress - 0.38f) / 0.62f);
                spark.Image.color = color;
                if (!spark.Image.enabled) spark.Image.enabled = true;
            }
        }

        internal static void Clear()
        {
            if (_active == 0) return;
            for (int i = 0; i < Sparks.Length; i++)
            {
                if (Sparks[i].Image != null) Sparks[i].Image.enabled = false;
                Sparks[i].Life = 0f;
            }
            _active = 0;
        }
    }
}