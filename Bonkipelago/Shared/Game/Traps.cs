#if MELONLOADER
using Il2Cpp;
using Il2CppActors.Enemies;
using Il2CppAssets.Scripts.Actors.Enemies;
using Il2CppAssets.Scripts.Game.Spawning.New;
using Il2CppAssets.Scripts.Game.Spawning.New.Timelines;
using Il2CppAssets.Scripts.Inventory__Items__Pickups.Items;
using Il2CppAssets.Scripts.Inventory__Items__Pickups.Stats;
using Il2CppAssets.Scripts.Managers;
using Il2CppAssets.Scripts.Menu.Shop;
using Il2CppAssets.Scripts.Utility;
using TrapEnemy = Il2CppAssets.Scripts.Actors.Enemies.Enemy;
using TrapEnemyStats = Il2CppAssets.Scripts.Inventory.Stats.EnemyStats;
#else
using Actors.Enemies;
using Assets.Scripts.Actors.Enemies;
using Assets.Scripts.Game.Spawning.New;
using Assets.Scripts.Game.Spawning.New.Timelines;
using Assets.Scripts.Inventory__Items__Pickups.Items;
using Assets.Scripts.Inventory__Items__Pickups.Stats;
using Assets.Scripts.Managers;
using Assets.Scripts.Menu.Shop;
using Assets.Scripts.Utility;
using TrapEnemy = Assets.Scripts.Actors.Enemies.Enemy;
using TrapEnemyStats = Assets.Scripts.Inventory.Stats.EnemyStats;
#endif
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Archipelago.MultiClient.Net.Enums;
using HarmonyLib;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace Bonkipelago
{
    internal static class Traps
    {
        const string DeliveryStateKey = "bonkipelago_delivery_state";

        class Setting
        {
            public int Percent;
            public int Duration;
            public int Speed;
            public int Distance;
            public int Multiplier;
            public int Steps;
            public int Minibosses;
            public int Items;
            public int Vision;
            public int Curses;
        }

        class Status
        {
            public string Id;
            public float Until;
        }

        static readonly Dictionary<int, float> MinibossDamageMultipliers = new();
        static readonly Dictionary<string, string> Ids = new()
        {
            ["Lose Money"] = "lose_money",
            ["Slow Player"] = "slow_player",
            ["Swarm Spawn"] = "swarm_spawn",
            ["Enemy Speedup"] = "enemy_speedup",
            ["Random Warp"] = "random_warp",
            ["Disable Jump"] = "disable_jump",
            ["Tornado Spawn"] = "tornado_spawn",
            ["Greed Shrine"] = "greed_shrine",
            ["Miniboss Spawn"] = "miniboss_spawn",
            ["Remove Item"] = "remove_item",
            ["Map Fog"] = "map_fog",
            ["Boss Curse"] = "boss_curse",
        };

        static readonly Dictionary<string, Setting> _settings = new();
        static readonly List<(int start, List<string> names)> _batches = new();
        static readonly List<string> _queued = new();
        static readonly List<Status> _statuses = new();

        static bool _configReady;
        static bool _indexReady;
        static int _generation;
        static int _nextIndex;
        static BaseSummoner _trapSwarm;
        static float _trapSwarmUntil;
        static bool _warpPending;
        static Vector3 _warpOrigin;
        static int _warpDistance;
        static float _warpUntil;
        static GameObject _warpFx;

        public static void Reset()
        {
            _generation++;
            _configReady = false;
            _indexReady = false;
            _nextIndex = 0;
            _settings.Clear();
            _batches.Clear();
            _queued.Clear();
            ClearEffects();
        }

        public static void Configure(object slotData)
        {
            _settings.Clear();
            JToken token = slotData as JToken;
            if (token == null && slotData != null)
                token = JToken.FromObject(slotData);
            if (token is JObject slot && slot["traps"] is JObject traps)
            {
                foreach (var pair in traps.Properties())
                {
                    var entry = pair.Value as JObject;
                    if (entry == null)
                        continue;
                    _settings[pair.Name] = new Setting
                    {
                        Percent = ReadNumber(entry["percent"]),
                        Duration = ReadNumber(entry["duration"]),
                        Speed = ReadNumber(entry["speed"]),
                        Distance = ReadNumber(entry["distance"]),
                        Multiplier = ReadNumber(entry["multiplier"]),
                        Steps = ReadNumber(entry["steps"]),
                        Minibosses = ReadNumber(entry["minibosses"]),
                        Items = ReadNumber(entry["items"]),
                        Vision = ReadNumber(entry["vision"]),
                        Curses = ReadNumber(entry["curses"]),
                    };
                }
            }
            _configReady = true;
            DeliverReceived();
        }

        public static void BeginIndexLoad()
        {
            var session = Network.session;
            if (session == null)
            {
                _nextIndex = 0;
                _indexReady = true;
                DeliverReceived();
                return;
            }

            var generation = _generation;
            session.DataStorage[Scope.Slot, DeliveryStateKey].GetAsync()
                .ContinueWith(task => OnIndexLoaded(task, generation));
        }

        static void OnIndexLoaded(Task<JToken> task, int generation)
        {
            if (task.Status != TaskStatus.RanToCompletion)
            {
                Log.Error("Reward delivery state could not be loaded: " + task.Exception?.GetBaseException().Message);
                return;
            }
            var index = 0;
            var state = task.Result as JObject;
            if (state?["index"]?.Type == JTokenType.Integer)
                index = state["index"].Value<int>();
            var pending = state?["pending"];
            Utils.RunLater(() => FinishIndexLoad(generation, index, pending));
        }

        static void FinishIndexLoad(int generation, int index, JToken pending)
        {
            if (generation != _generation)
                return;
            _nextIndex = index;
            Rewards.Restore(pending);
            _indexReady = true;
            DeliverReceived();
        }

        public static void Receive(int start, List<string> names)
        {
            _batches.Add((start, names));
            DeliverReceived();
        }

        public static void Tick()
        {
            var now = MyTime.time;
            if (IsRunEnded())
            {
                ClearEffects();
                return;
            }

            if (_queued.Count > 0)
                Flush();

            _statuses.RemoveAll(status => status.Until <= now);
            if (_trapSwarm != null && now >= _trapSwarmUntil)
                EndTrapSwarm();
            TickWarp();
        }

        public static void Flush()
        {
            var pending = new List<string>(_queued);
            _queued.Clear();
            foreach (var id in pending)
            {
                if (_settings.TryGetValue(id, out var setting))
                    Apply(id, setting);
            }
        }

        static void DeliverReceived()
        {
            if (!_indexReady || !_configReady)
                return;

            _batches.Sort((a, b) => a.start.CompareTo(b.start));
            foreach (var batch in _batches)
            {
                for (var i = 0; i < batch.names.Count; i++)
                {
                    var index = batch.start + i;
                    if (index < _nextIndex)
                        continue;
                    _nextIndex = index + 1;
                    var name = batch.names[i];
                    const string prefix = "Trap - ";
                    const string rewardPrefix = "Filler - ";
                    if (name != null && name.StartsWith(prefix, StringComparison.Ordinal))
                        DeliverTrap(name.Substring(prefix.Length));
                    else if (name != null && name.StartsWith(rewardPrefix, StringComparison.Ordinal))
                        Rewards.Queue(name.Substring(rewardPrefix.Length));
                }
            }
            _batches.Clear();
            StoreIndex();
        }

        internal static void StoreIndex()
        {
            var session = Network.session;
            if (session == null || !_indexReady)
                return;
            session.DataStorage[Scope.Slot, DeliveryStateKey] = new JObject
            {
                ["index"] = _nextIndex,
                ["pending"] = Rewards.Pending()
            };
        }

        internal static string BannerText(string name, string sender)
        {
            if (!Ids.TryGetValue(name, out var id) || !_settings.TryGetValue(id, out var setting))
                return "from " + sender;

            var description = EffectText(id, setting);
            if (!string.IsNullOrEmpty(sender))
                description += " from " + sender;
            return description;
        }

        internal static void ForgetMiniboss(TrapEnemy enemy)
        {
            MinibossDamageMultipliers.Remove(enemy.GetInstanceID());
        }

        internal static float MinibossDamageMultiplier(TrapEnemy enemy)
        {
            return enemy != null && MinibossDamageMultipliers.TryGetValue(enemy.GetInstanceID(), out var multiplier)
                ? multiplier : 1f;
        }

        static void DeliverTrap(string name)
        {
            if (!Ids.TryGetValue(name, out var id) || !_settings.TryGetValue(id, out var setting))
            {
                Log.Warning("Trap has no settings: " + name);
                return;
            }

            if (IsRunEnded())
            {
                _queued.Add(id);
                return;
            }
            Apply(id, setting);
        }

        static void Apply(string id, Setting setting)
        {
            var inventory = GameManager.Instance != null ? GameManager.Instance.GetPlayerInventory() : null;
            if (inventory == null)
            {
                _queued.Add(id);
                return;
            }

            switch (id)
            {
                case "lose_money":
                    ShowTrapScore("-" + TakeGold(inventory, setting.Percent), "Gold");
                    break;
                case "slow_player":
                    ChangeStat(inventory, EStat.MoveSpeedMultiplier, setting.Speed, setting.Duration);
                    ShowTrapScore(setting.Speed + "%", "Move Speed");
                    break;
                case "swarm_spawn":
                    StartSwarm(setting.Duration);
                    ShowTrapScore(setting.Duration + "s", "Swarm");
                    break;
                case "enemy_speedup":
                    ChangeStat(inventory, EStat.EnemySpeedMultiplier, setting.Speed, setting.Duration);
                    ShowTrapScore(setting.Speed + "%", "Enemy Speed");
                    break;
                case "random_warp":
                    ShowTrapScore(setting.Distance.ToString(), "Warp");
                    BeginWarp(setting.Distance);
                    break;
                case "disable_jump":
                    if (setting.Duration >= 1)
                    {
                        _statuses.RemoveAll(status => status.Id == "disable_jump");
                        _statuses.Add(new Status { Id = "disable_jump", Until = MyTime.time + setting.Duration });
                    }
                    ShowTrapScore(setting.Duration + "s", "No Jump");
                    break;
                case "tornado_spawn":
                {
                    var tornadoes = 25 * setting.Multiplier;
                    if (tornadoes >= 1)
                    {
                        var effects = EffectManager.Instance;
                        if (effects != null)
                            effects.SpawnTornadoes(tornadoes);
                    }
                    ShowTrapScore(setting.Multiplier + "x", "Tornado");
                    break;
                }
                case "greed_shrine":
                    AddDifficulty(inventory, setting.Steps);
                    ShowTrapScore(Mathf.RoundToInt(GreedStep() * 100f * setting.Steps) + "%", "Difficulty");
                    break;
                case "miniboss_spawn":
                    ShowTrapScore(SpawnMinibosses(setting.Minibosses, setting.Multiplier).ToString(), "Miniboss");
                    break;
                case "remove_item":
                {
                    var removed = RemoveItems(inventory, setting.Items);
                    if (removed.Count == 1)
                        ShowTrapScore("-1", removed[0]);
                    else
                        ShowTrapScore("-" + removed.Count, "Item");
                    break;
                }
                case "map_fog":
                    MapFog.BeginTrap(setting.Vision, setting.Duration);
                    ShowTrapScore(setting.Vision.ToString(), "Vision");
                    break;
                case "boss_curse":
                    AddBossCurses(setting.Curses);
                    ShowTrapScore("+" + setting.Curses, "Boss Curse");
                    break;
            }
        }

        static int TakeGold(PlayerInventory inventory, int percent)
        {
            var gold = inventory.goldInt;
            var loss = Mathf.RoundToInt(gold * (percent / 100f));
            if (gold > 0 && loss < 1)
                loss = 1;
            if (loss > gold)
                loss = gold;
            if (loss <= 0)
                return 0;
            inventory.ChangeGold(-loss);
            return loss;
        }

        static void ShowTrapScore(string number, string text)
        {
            Utils.ShowScore("<b><color=#ff3224>" + number + "</color></b>", text, positive: false);
        }

        static void ChangeStat(PlayerInventory inventory, EStat stat, int percent, int duration)
        {
            var modifier = new StatModifier();
            modifier.stat = stat;
            modifier.modifyType = EStatModifyType.Multiplication;
            modifier.modification = percent / 100f;
            inventory.statInventory.ChangeStat(modifier, false, duration, false);
        }

        static void AddBossCurses(int curses)
        {
            if (curses < 1)
                return;
            var game = GameManager.Instance;
            if (game == null)
                return;
            game.bossCurses += curses;
        }

        static void AddDifficulty(PlayerInventory inventory, int steps)
        {
            if (steps < 1)
                return;
            var modifier = new StatModifier();
            modifier.stat = EStat.Difficulty;
            modifier.modifyType = EStatModifyType.Flat;
            modifier.modification = GreedStep() * steps;
            inventory.statInventory.ChangeStat(modifier, true, 0f, true);
        }

        static float GreedStep()
        {
            var shrines = Cache.FindObjects<InteractableShrineGreed>(true);
            for (var i = 0; i < shrines.Length; i++)
            {
                var effect = shrines[i].statEffect;
                if (effect == null || effect.statModifier == null)
                    continue;
                if (effect.statModifier.stat != EStat.Difficulty)
                    continue;
                var amount = Mathf.Abs(effect.statModifier.modification);
                if (amount > 0f)
                    return amount;
            }
            return 0.05f;
        }

        static void BeginWarp(int distance)
        {
            var movement = PlayerMovement.Instance;
            if (movement == null || distance < 1)
                return;
            _warpOrigin = movement.transform.position;
            _warpDistance = distance;
            _warpUntil = MyTime.time + 1f;
            _warpPending = true;
            PlayPortal(_warpOrigin);
        }

        static void TickWarp()
        {
            if (!_warpPending)
                return;
            var movement = PlayerMovement.Instance;
            if (movement == null)
            {
                _warpPending = false;
                return;
            }
            if (TryFindGround(out var point))
            {
                _warpPending = false;
                point.y += 3f;
                FinishWarp(movement, point);
                return;
            }
            if (MyTime.time < _warpUntil)
                return;
            _warpPending = false;
            var lifted = movement.transform.position;
            lifted.y += _warpDistance;
            FinishWarp(movement, lifted);
        }

        static void FinishWarp(PlayerMovement movement, Vector3 point)
        {
            PlayPortal(point);
            movement.TeleportPlayer(point);
        }

        static bool TryFindGround(out Vector3 point)
        {
            point = default;
            var game = GameManager.Instance;
            if (game == null)
                return false;
            var angle = UnityEngine.Random.Range(0f, Mathf.PI * 2f);
            var x = _warpOrigin.x + Mathf.Cos(angle) * _warpDistance;
            var z = _warpOrigin.z + Mathf.Sin(angle) * _warpDistance;
            var distance = 2000f;
            var mask = game.whatIsGround;
            var best = float.NegativeInfinity;
            var found = false;
            KeepHighestGround(Physics.RaycastAll(new Vector3(x, 1000f, z), Vector3.down, distance, mask, QueryTriggerInteraction.Ignore), ref best, ref point, ref found);
            KeepHighestGround(Physics.RaycastAll(new Vector3(x, -1000f, z), Vector3.up, distance, mask, QueryTriggerInteraction.Ignore), ref best, ref point, ref found);
            return found;
        }

        static void KeepHighestGround(Il2CppStructArray<RaycastHit> hits, ref float best, ref Vector3 point, ref bool found)
        {
            if (hits == null)
                return;
            for (var i = 0; i < hits.Length; i++)
            {
                var y = hits[i].point.y;
                if (y <= best)
                    continue;
                best = y;
                point = hits[i].point;
                found = true;
            }
        }

        static void PlayPortal(Vector3 position)
        {
            KeepPortalEffect();
            if (_warpFx == null)
                return;
            var fx = UnityEngine.Object.Instantiate(_warpFx, position, Quaternion.identity);
            fx.SetActive(true);
            var particles = fx.GetComponent<ParticleSystem>();
            if (particles != null)
                particles.Play(true);
            UnityEngine.Object.Destroy(fx, 4f);
        }

        internal static void KeepPortalEffect()
        {
            if (_warpFx != null)
                return;
            var portal = Cache.FindObject<SpawnPlayerPortal>();
            if (portal == null || portal.passingFx == null)
                return;
            var copy = UnityEngine.Object.Instantiate(portal.passingFx.gameObject, new Vector3(0f, -1000f, 0f), Quaternion.identity);
            copy.SetActive(false);
            UnityEngine.Object.DontDestroyOnLoad(copy);
            _warpFx = copy;
        }

        static void StartSwarm(int duration)
        {
            var manager = EnemyManager.Instance;
            var controller = manager != null ? manager.summonerController : null;
            var stage = controller != null ? controller.stageSummoner : null;
            if (stage == null || duration < 1)
                return;

            var enemies = CopyEnemies(stage.currentEnemies);
            if (enemies.Count == 0 && controller.timeline != null)
                enemies = CopyEnemies(controller.timeline.startEnemies);
            if (enemies.Count == 0)
                return;

            if (controller.swarmSummoner != null)
                controller.DestroySummoner(controller.swarmSummoner);

            var evt = new TimelineEvent();
            evt.enemies = enemies;
            evt.duration = duration;
            evt.timeMinutes = (MyTime.stageTimer + 1f) / 60f;
            controller.EventSwarm(evt);
            controller.swarmOverAtTime = MyTime.stageTimer + duration;
            _trapSwarm = controller.swarmSummoner;
            _trapSwarmUntil = MyTime.time + duration;
        }

        static void EndTrapSwarm()
        {
            var swarm = _trapSwarm;
            _trapSwarm = null;
            _trapSwarmUntil = 0f;
            if (swarm == null)
                return;
            var manager = EnemyManager.Instance;
            var controller = manager != null ? manager.summonerController : null;
            if (controller != null && controller.swarmSummoner == swarm)
                controller.DestroySummoner(swarm);
        }

        static Il2CppSystem.Collections.Generic.List<EEnemy> CopyEnemies(Il2CppSystem.Collections.Generic.List<EEnemy> source)
        {
            var copy = new Il2CppSystem.Collections.Generic.List<EEnemy>();
            if (source == null)
                return copy;
            for (var i = 0; i < source.Count; i++)
                copy.Add(source[i]);
            return copy;
        }

        static int SpawnMinibosses(int count, int multiplier)
        {
            if (count < 1)
                return 0;
            Data.Initialize();
            var manager = EnemyManager.Instance;
            var player = PlayerMovement.Instance;
            if (manager == null || player == null || Data.EnemyData == null)
                return 0;

            var pool = MinibossPool(manager);
            if (pool.Count == 0)
                return 0;

            var spawned = 0;
            for (var i = 0; i < count; i++)
            {
                var id = pool[UnityEngine.Random.Range(0, pool.Count)];
                if (!Data.EnemyData.TryGetValue(id, out var data) || data == null)
                    continue;
                var angle = (Mathf.PI * 2f * i) / count;
                var pos = player.transform.position + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * 8f;
                var enemy = manager.SpawnEnemy(data, pos, 1, true, EEnemyFlag.SummonerMiniboss, false, 1f);
                if (enemy == null)
                    continue;
                enemy.SetSwarmMultiplierHp(multiplier);
                MinibossDamageMultipliers[enemy.GetInstanceID()] = multiplier;
                spawned++;
            }
            return spawned;
        }

        static List<EEnemy> MinibossPool(EnemyManager manager)
        {
            var pool = new List<EEnemy>();
            var controller = manager.summonerController;
            if (controller == null)
                return pool;
            AddEnemies(pool, controller.minibossPool);
            if (pool.Count == 0 && controller.timeline != null)
                AddEnemies(pool, controller.timeline.minibosses);
            return pool;
        }

        static void AddEnemies(List<EEnemy> pool, Il2CppSystem.Collections.Generic.List<EEnemy> source)
        {
            if (source == null)
                return;
            for (var i = 0; i < source.Count; i++)
            {
                if (!pool.Contains(source[i]))
                    pool.Add(source[i]);
            }
        }

        static List<string> RemoveItems(PlayerInventory inventory, int count)
        {
            var removed = new List<string>();
            var items = inventory.itemInventory;
            if (items == null || count < 1)
                return removed;

            Data.Initialize();
            for (var i = 0; i < count; i++)
            {
                var sorted = items.itemsSorted;
                if (sorted == null || sorted.Count == 0)
                    break;
                var pick = sorted[UnityEngine.Random.Range(0, sorted.Count)];
                removed.Add(DisplayName(pick));
                items.RemoveItem(pick, true);
            }
            return removed;
        }

        static string DisplayName(EItem item)
        {
            if (Data.ItemData != null && Data.ItemData.TryGetValue(item, out var data) && data != null)
            {
                var name = data.GetName();
                if (!string.IsNullOrEmpty(name))
                    return name;
            }
            return item.ToString();
        }

        static void ClearEffects()
        {
            MinibossDamageMultipliers.Clear();
            MapFog.EndTrap();
            EndTrapSwarm();
            _statuses.Clear();
            _warpPending = false;
        }

        static string EffectText(string id, Setting setting)
        {
            switch (id)
            {
                case "lose_money":
                    return "Lose " + setting.Percent + "% gold";
                case "slow_player":
                    return "Move speed " + setting.Speed + "% for " + setting.Duration + "s";
                case "swarm_spawn":
                    return "Swarm for " + setting.Duration + "s";
                case "enemy_speedup":
                    return "Enemy speed " + setting.Speed + "% for " + setting.Duration + "s";
                case "random_warp":
                    return "Warp";
                case "disable_jump":
                    return "Cannot jump for " + setting.Duration + "s";
                case "tornado_spawn":
                    return setting.Multiplier + "x tornadoes";
                case "greed_shrine":
                    return "Difficulty +" + setting.Steps;
                case "miniboss_spawn":
                    return (setting.Minibosses == 1 ? "Miniboss" : setting.Minibosses + " minibosses")
                        + " (" + setting.Multiplier + "x HP and damage)";
                case "remove_item":
                    return setting.Items == 1 ? "Remove an item" : "Remove " + setting.Items + " items";
                case "map_fog":
                    return "See " + setting.Vision + " for " + setting.Duration + "s";
                case "boss_curse":
                    return setting.Curses == 1 ? "Boss Curse" : setting.Curses + " boss curses";
                default:
                    return "Trap";
            }
        }

        static int ReadNumber(JToken token)
        {
            if (token == null || token.Type == JTokenType.Null)
                return 0;
            return token.Value<int>();
        }

        static bool IsRunEnded()
        {
            var game = GameManager.Instance;
            return game == null || game.isGameOver || !game.IsPlaying();
        }

        public static bool IsJumpDisabled()
        {
            var now = MyTime.time;
            for (var i = 0; i < _statuses.Count; i++)
            {
                if (_statuses[i].Until > now && _statuses[i].Id == "disable_jump")
                    return true;
            }
            return false;
        }
    }

    [HarmonyPatch(typeof(TrapEnemyStats), "GetDamage")]
    internal static class TrapMinibossDamagePatch
    {
        public static void Postfix(TrapEnemy __0, ref float __result)
        {
            __result *= Traps.MinibossDamageMultiplier(__0);
        }
    }

    [HarmonyPatch(typeof(TrapEnemy), "InitEnemy")]
    internal static class TrapMinibossInitPatch
    {
        public static void Prefix(TrapEnemy __instance)
        {
            Traps.ForgetMiniboss(__instance);
        }
    }

    [HarmonyPatch(typeof(TrapEnemy), "ReleaseToPool")]
    internal static class TrapMinibossReleasePatch
    {
        public static void Prefix(TrapEnemy __instance)
        {
            Traps.ForgetMiniboss(__instance);
        }
    }

    [HarmonyPatch(typeof(PlayerMovement), "CanJump")]
    internal static class TrapCanJumpPatch
    {
        public static bool Prefix(ref bool __result)
        {
            if (!Traps.IsJumpDisabled())
                return true;
            __result = false;
            return false;
        }
    }

    [HarmonyPatch(typeof(PlayerMovement), "Jump")]
    internal static class TrapJumpPatch
    {
        public static bool Prefix()
        {
            return !Traps.IsJumpDisabled();
        }
    }

    [HarmonyPatch(typeof(GameManager), "StartPlaying")]
    internal static class TrapRunStartPatch
    {
        public static void Postfix()
        {
            Traps.KeepPortalEffect();
            Traps.Flush();
        }
    }
}