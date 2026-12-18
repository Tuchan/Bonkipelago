#if MELONLOADER
using Il2CppActors.Enemies;
#else
using Actors.Enemies;
#endif
using UnityEngine;
using UnityEngine.UI;

namespace Bonkipelago.UI
{
    internal sealed class QuestPreviews : IDisposable
    {
        private readonly Dictionary<string, RenderTexture> _renders = new();
        private readonly Dictionary<string, Texture> _ready = new();
        private readonly List<(int Id, RawImage Icon, string Key)> _pending = new();
        private UnlockPreviews _previews;

        private static string Key(QuestDef def)
        {
            if (def.IsKill || def.Kind == "weapon_kill")
            {
                if (def.Enemies is { Count: > 0 })
                    return "Enemy - " + string.Join("+", def.Enemies.Take(3));
                if (!string.IsNullOrEmpty(def.Enemy) && def.Enemy != "any")
                    return "Enemy - " + def.Enemy;
                return def.IsKill ? "Enemy - Goblin+Skeleton+Mummy" : null;
            }
            if (def.Kind == "complete_tier" && def.Tiers is { Count: > 0 })
            {
                foreach (var (map, tiers) in QuestTiers.ByMap)
                    if (def.Tiers.All(tiers.Contains))
                        return "Map - " + map;
            }
            return def.Kind switch
            {
                "open_chest" => "Chest - Normal",
                "break_pot" => "Pot - Normal",
                "charge_shrine" => "Unlock - Shrines",
                "greed_shrines" => "Unlock - Greed Shrine",
                "blow_microwave" => "Microwave - " + (def.Rarities is { Count: 1 } ? def.Rarities[0] : "Common"),
                "survive_swarm" => "Trap - Swarm Spawn",
                _ => null
            };
        }

        internal void Bind(RawImage icon, QuestDef def, Texture fallback = null, bool selected = false)
        {
            int id = icon.GetInstanceID();
            _pending.RemoveAll(entry => entry.Id == id);
            var key = def == null ? null : Key(def);
            if (key != null && _ready.TryGetValue(key, out var texture) && texture != null)
            {
                icon.texture = texture;
                return;
            }
            icon.texture = def == null ? fallback : QuestIcons.QuestIcon(def);
            if (key == null || _ready.ContainsKey(key)) return;
            if (selected)
                _pending.Insert(0, (id, icon, key));
            else
                _pending.Add((id, icon, key));
        }

        private Texture Render(string key)
        {
            _previews ??= new UnlockPreviews(_renders);
            const string prefix = "Enemy - ";
            if (!key.StartsWith(prefix, StringComparison.Ordinal))
                return _previews.Resolve(key);

            var enemies = key.Substring(prefix.Length).Split('+').Select(Enum.Parse<EEnemy>).ToArray();
            return enemies.Length == 1 ? _previews.Enemy(enemies[0]) : _previews.EnemyGroup(key, enemies);
        }

        internal void Tick(bool visible)
        {
            if (_pending.Count == 0 || !visible)
            {
                ReleaseCamera();
                return;
            }
            var key = _pending[0].Key;
            Texture texture = null;
            try
            {
                texture = Render(key);
            }
            catch (Exception error)
            {
                Log.Warning($"Cannot preview {key}: {error.Message}");
            }
            _ready[key] = texture;
            for (int i = _pending.Count - 1; i >= 0; i--)
            {
                var (_, icon, target) = _pending[i];
                if (target != key) continue;
                if (icon != null && texture != null) icon.texture = texture;
                _pending.RemoveAt(i);
            }
            if (_pending.Count == 0) ReleaseCamera();
        }

        private void ReleaseCamera()
        {
            _previews?.Dispose();
            _previews = null;
        }

        public void Dispose()
        {
            ReleaseCamera();
            foreach (var texture in _renders.Values)
                UnityEngine.Object.Destroy(texture);
            _renders.Clear();
            _ready.Clear();
            _pending.Clear();
        }
    }
}
