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
            internal Vector2 Origin;
            internal Vector2 Velocity;
            internal float Start;
            internal float Life;
            internal Color Tint;
        }

        static readonly Spark[] Sparks = new Spark[96];
        static readonly System.Random Random = new();
        static int _next;
        static int _active;
        static Texture2D _shine;
        static int _total;
        static double _nextVoteSound;
        static AudioClip _open;
        static AudioClip _vote;
        static AudioClip _shake;
        static AudioClip _find;
        static AudioClip _trap;

        internal static void Open(Transform root)
        {
            Clear();
            _total = 0;
            _nextVoteSound = 0;
            if (_shine == null)
                _shine = Array.Find(Cache.FindAllObjects<Texture2D>(), texture => texture != null && texture.name == "ShinePixel");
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
            var panel = root.GetComponent<RectTransform>().rect;
            var purple = new Color(0.8f, 0.61f, 1f);
            var rowHeight = panel.height / 4f;
            for (int row = 0; row < 4; row++)
                Burst(root, Vector2.down * (row * rowHeight), panel.width, 8, purple, height: rowHeight);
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

        internal static void Highlight(RectTransform bar, Color color, bool first)
        {
            var audio = AudioManager.Instance;
            if (first) Play(_shake, 0.9f);
            else if (audio != null && audio.uiSelect != null) audio.uiSelect.Play(0f, 0.65f);
            color.a *= 0.85f;
            BarBurst(bar, color, 0.8f, 24f);
        }

        internal static void Winner(RectTransform bar, Color color, bool isTrap)
        {
            if (isTrap) Play(_trap, 1f);
            else Play(_find, 1f);
            BarBurst(bar, color, 3f, 44f);
        }

        static void BarBurst(RectTransform bar, Color color, float scale, float height)
        {
            var track = bar.parent.GetComponent<RectTransform>();
            var origin = track.anchoredPosition + Vector2.up * ((height - track.rect.height) * 0.5f);
            Burst(track.parent, origin, bar.rect.width, 24, color, scale, height);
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

        static void Burst(Transform root, Vector2 origin, float width, int count, Color tint, float scale = 1f, float height = 0f)
        {
            for (int i = 0; i < count; i++)
            {
                ref var spark = ref Sparks[_next];
                _next = (_next + 1) % Sparks.Length;
                if (spark.Image == null)
                {
                    var go = new GameObject("VoteSpark");
                    spark.Rect = go.AddComponent<RectTransform>();
                    spark.Rect.SetParent(root, false);
                    spark.Rect.anchorMin = spark.Rect.anchorMax = Vector2.up;
                    spark.Image = go.AddComponent<RawImage>();
                    spark.Image.raycastTarget = false;
                }
                if (spark.Life == 0f) _active++;
                spark.Start = Time.unscaledTime;
                spark.Life = Range(0.32f, 0.6f);
                spark.Origin = origin + new Vector2(width * (i + Range(0f, 1f)) / count, -Range(0f, height));
                spark.Velocity = new Vector2(Range(-68f, 68f), Range(25f, 145f));
                spark.Tint = tint;
                spark.Image.texture = _shine;
                spark.Image.color = tint;
                spark.Rect.sizeDelta = Vector2.one * scale * (_shine == null ? 3f : Range(10f, 22f));
                spark.Rect.anchoredPosition = spark.Origin;
                spark.Rect.localScale = Vector3.one;
                spark.Image.enabled = true;
            }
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
                var remaining = 1f - age / spark.Life;
                spark.Rect.anchoredPosition = spark.Origin + spark.Velocity * age + Vector2.down * (145f * age * age);
                spark.Rect.localScale = Vector3.one * Mathf.Sqrt(remaining);
                var color = spark.Tint;
                color.a *= remaining;
                spark.Image.color = color;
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