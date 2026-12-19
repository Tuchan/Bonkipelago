#if MELONLOADER
using Il2Cpp;
using Il2CppActors.Enemies;
using Il2CppAssets.Scripts.Actors.Enemies;
using Il2CppAssets.Scripts.Actors.Player;
using Il2CppAssets.Scripts.Game.Spawning;
using Il2CppAssets.Scripts.Game.Spawning.New;
using Il2CppAssets.Scripts.Game.Spawning.New.Timelines;
using Il2CppAssets.Scripts.Inventory__Items__Pickups.GoldAndMoney;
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
using Assets.Scripts.Actors.Player;
using Assets.Scripts.Game.Spawning;
using Assets.Scripts.Game.Spawning.New;
using Assets.Scripts.Game.Spawning.New.Timelines;
using Assets.Scripts.Inventory__Items__Pickups.GoldAndMoney;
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
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace Bonkipelago
{
    internal static partial class Traps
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
            public int Tornadoes;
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
            ["Chest Price Increase"] = "chest_price_increase",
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
        static readonly Queue<(int Distance, bool Crowd)> _warps = new();
        static IEnumerator<object> _warp;
        static int _warpFailures;
        static float _warpRetryAt;
        static PlayerMovement _warpRecoveryPlayer;
        static Vector3 _warpReturnPoint;
        internal static PlayerInput WarpInput { get; private set; }

        public static void Reset()
        {
            _generation++;
            _configReady = false;
            _indexReady = false;
            _nextIndex = 0;
            _settings.Clear();
            _batches.Clear();
            _queued.Clear();
            _warps.Clear();
            _warpFailures = 0;
            _warpRetryAt = 0f;
            StopWarpAnimation();
            ClearEffects();
        }

        public static void Configure(object slotData)
        {
            _settings.Clear();
            JToken token = slotData as JToken;
            if (token == null && slotData != null)
                token = JToken.FromObject(slotData);
            Rewards.Configure(token);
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
            var game = GameManager.Instance;
            if (IsRunEnded())
            {
                ClearEffects();
            }
            else
            {
                if (_queued.Count > 0)
                    Flush();

                _statuses.RemoveAll(status => status.Until <= now);
                if (_trapSwarm != null && now >= _trapSwarmUntil)
                    EndTrapSwarm();
            }
            if (_warp == null && _warps.Count == 0)
                return;

            var player = MyPlayer.Instance;
            if (game == null || game.isGameOver || !CanWarp(player))
            {
                StopWarpAnimation();
                return;
            }

            if (_warp == null)
            {
                if (now < _warpRetryAt || IsWarpBlocked(game))
                    return;
                var warp = _warps.Peek();
                _warp = Warp(player, warp.Distance, warp.Crowd);
            }
            if (!_warp.MoveNext())
                _warp = null;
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

        static bool Apply(string id, Setting setting, bool crowd = false)
        {
            var inventory = GameManager.Instance != null ? GameManager.Instance.GetPlayerInventory() : null;
            if (inventory == null || (id == "chest_price_increase" && Rewards.IsBlockingUiOpen()))
            {
                if (!crowd) _queued.Add(id);
                return false;
            }

            switch (id)
            {
                case "lose_money":
                    if (crowd && inventory.goldInt <= 0) return false;
                    ShowTrapScore("-" + TakeGold(inventory, setting.Percent), "Gold", crowd);
                    break;
                case "slow_player":
                    ChangeStat(inventory, EStat.MoveSpeedMultiplier, setting.Speed, setting.Duration);
                    ShowTrapScore(setting.Speed + "%", "Move Speed");
                    break;
                case "swarm_spawn":
                    if (crowd && !CanStartCrowdSwarm(EnemyManager.Instance)) return false;
                    if (!StartSwarm(setting.Duration) && crowd) return false;
                    ShowTrapScore(setting.Duration + "s", "Swarm", crowd);
                    break;
                case "enemy_speedup":
                    ChangeStat(inventory, EStat.EnemySpeedMultiplier, setting.Speed, setting.Duration);
                    ShowTrapScore(crowd ? $"+{setting.Speed - 100}%" : setting.Speed + "%", "Enemy Speed", crowd);
                    break;
                case "random_warp":
                    if (setting.Distance > 0)
                        _warps.Enqueue((setting.Distance, crowd));
                    break;
                case "disable_jump":
                    if (crowd && IsJumpDisabled()) return false;
                    if (setting.Duration >= 1)
                    {
                        _statuses.RemoveAll(status => status.Id == "disable_jump");
                        _statuses.Add(new Status { Id = "disable_jump", Until = MyTime.time + setting.Duration });
                    }
                    ShowTrapScore(setting.Duration + "s", "No Jump", crowd);
                    break;
                case "tornado_spawn":
                {
                    var tornadoes = crowd ? setting.Tornadoes : 25 * setting.Multiplier;
                    if (tornadoes >= 1)
                    {
                        var effects = EffectManager.Instance;
                        if (effects == null && crowd) return false;
                        if (effects != null)
                            effects.SpawnTornadoes(tornadoes);
                    }
                    ShowTrapScore(crowd ? tornadoes.ToString() : setting.Multiplier + "x", crowd ? "Tornadoes" : "Tornado", crowd);
                    break;
                }
                case "greed_shrine":
                    AddDifficulty(inventory, setting.Steps);
                    var increase = Mathf.RoundToInt(GreedStep() * 100f * setting.Steps) + "%";
                    ShowTrapScore(crowd ? "+" + increase : increase, "Difficulty", crowd);
                    break;
                case "miniboss_spawn":
                {
                    var spawned = SpawnMinibosses(setting.Minibosses, setting.Multiplier);
                    if (crowd && spawned == 0) return false;
                    ShowTrapScore(spawned + " spawned", "Miniboss", crowd);
                    break;
                }
                case "weapon_level":
                    return LoseWeaponLevel(inventory.weaponInventory);
                case "remove_item":
                {
                    var removed = RemoveItems(inventory, setting.Items, crowd);
                    if (crowd && removed.Count == 0) return false;
                    if (removed.Count == 1)
                        ShowTrapScore("-1", removed[0], crowd);
                    else
                        ShowTrapScore("-" + removed.Count, "Item", crowd);
                    break;
                }
                case "map_fog":
                    if (crowd && MapFog.CrowdTrapVision() == 0) return false;
                    MapFog.BeginTrap(setting.Vision, setting.Duration);
                    ShowTrapScore(crowd ? setting.Duration + "s" : setting.Vision.ToString(), crowd ? "Map Fog" : "Vision", crowd);
                    break;
                case "boss_curse":
                    AddBossCurses(setting.Curses);
                    ShowTrapScore("+" + setting.Curses, "Boss Curse", crowd);
                    break;
                case "chest_price_increase":
                {
                    var price = MoneyUtility.GetChestPrice();
                    MoneyUtility.IncreaseChestPrice();
                    ShowTrapScore("+" + (MoneyUtility.GetChestPrice() - price), "Chest Price", crowd);
                    break;
                }
                default:
                    return false;
            }
            return true;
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

        static void ShowTrapScore(string number, string text, bool crowd = false)
        {
            if (crowd)
                UI.CrowdFeedback.ShowScore(number, text, trap: true);
            else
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

        static IEnumerator<object> Warp(MyPlayer player, int distance, bool crowd)
        {
            var game = GameManager.Instance;
            var movement = player.playerMovement;
            if (game == null || movement == null)
            {
                RetryWarp();
                yield break;
            }
            var body = movement.GetRb();
            var capsule = movement.GetComponent<CapsuleCollider>();
            if (body == null || capsule == null || !capsule.enabled)
            {
                RetryWarp();
                yield break;
            }

            var origin = body.position;
            if (!TryGetWarpReturnPoint(movement, capsule, game, origin, out var returnPoint)
                || !TryFindWarpLanding(origin, distance, movement, capsule, game, out var point))
            {
                RetryWarp();
                yield break;
            }

            var source = player.teleportEffect;
            GameObject departure = null;
            ParticleSystem beam = null;
            try
            {
                if (source != null)
                {
                    departure = UnityEngine.Object.Instantiate(source, movement.GetRbFeetPosition(), Quaternion.identity);
                    departure.transform.localScale = source.transform.lossyScale;
                    WarpInput = player.playerInput;
                    if (WarpInput != null)
                    {
                        WarpInput.moveHorizontal = 0f;
                        WarpInput.moveVertical = 0f;
                        WarpInput.jumping = false;
                        WarpInput.interacting = false;
                        WarpInput.sliding = false;
                        WarpInput.holdingJump = false;
                        WarpInput.holdingWallrun = false;
                    }
                    movement.SetBetterInput(default);
                    body.velocity = new Vector3(0f, body.velocity.y, 0f);
                    departure.SetActive(true);

                    var chargeParticles = departure.GetComponent<ParticleSystem>();
                    var audio = departure.GetComponent<AudioSource>();
                    var lastTime = MyTime.time;
                    var teleportAt = lastTime + 1.05f;
                    var paused = false;
                    while (true)
                    {
                        yield return null;
                        if (!CanWarp(player))
                            yield break;
                        if (movement == null || departure == null)
                        {
                            RetryWarp();
                            yield break;
                        }

                        var now = MyTime.time;
                        if (IsWarpBlocked(game))
                        {
                            teleportAt += now - lastTime;
                            lastTime = now;
                            if (!paused)
                            {
                                if (chargeParticles != null)
                                    chargeParticles.Pause(true);
                                if (audio != null)
                                    audio.Pause();
                                paused = true;
                            }
                            continue;
                        }

                        lastTime = now;
                        if (paused)
                        {
                            if (chargeParticles != null)
                                chargeParticles.Play(true);
                            if (audio != null)
                                audio.UnPause();
                            paused = false;
                        }
                        departure.transform.position = movement.GetRbFeetPosition();
                        if (now >= teleportAt)
                            break;
                    }

                    WarpInput = null;
                    UnityEngine.Object.Destroy(departure, 2f);
                    departure = null;
                    if (game == null || body == null || capsule == null || !capsule.enabled)
                    {
                        RetryWarp();
                        yield break;
                    }
                    if (!TryGetWarpReturnPoint(movement, capsule, game, body.position, out returnPoint)
                        || (!TryWarpLanding(point, movement, capsule, game, out var target)
                            && !TryFindWarpLanding(origin, distance, movement, capsule, game, out target)))
                    {
                        RetryWarp();
                        yield break;
                    }
                    point = target;
                }

                var hidden = new List<Renderer>();
                try
                {
                    if (source != null && player.playerRenderer != null)
                    {
                        foreach (var renderer in player.playerRenderer.GetComponentsInChildren<Renderer>(true))
                        {
                            if (renderer == null || renderer.forceRenderingOff)
                                continue;
                            hidden.Add(renderer);
                            renderer.forceRenderingOff = true;
                        }
                    }
                    movement.TeleportPlayer(point);
                    var target = movement.FeetPositionToRb(point);
                    if ((body.position - target).sqrMagnitude > 0.0025f)
                    {
                        RetryWarp();
                        yield break;
                    }

                    _warps.Dequeue();
                    _warpFailures = 0;
                    _warpRetryAt = 0f;
                    _warpRecoveryPlayer = movement;
                    _warpReturnPoint = returnPoint;
                    movement.lastGroundedPosition = returnPoint;
                    ShowTrapScore(distance.ToString() + " units", "Warp", crowd);
                    if (source == null)
                        yield break;

                    var revealBy = MyTime.time + 0.1f;
                    do
                    {
                        yield return null;
                        if (!CanWarp(player))
                            yield break;
                        var offset = player.transform.position - point;
                        offset.y = 0f;
                        if (offset.sqrMagnitude <= 0.25f || IsWarpBlocked(game))
                            break;
                    } while (MyTime.time < revealBy);
                }
                finally
                {
                    foreach (var renderer in hidden)
                        if (renderer != null)
                            renderer.forceRenderingOff = false;
                }

                if (source == null)
                    yield break;
                var laser = source.transform.Find("EndLaser");
                var particles = laser != null ? laser.GetComponent<ParticleSystem>() : null;
                if (particles == null)
                    yield break;

                beam = UnityEngine.Object.Instantiate(particles, point - Vector3.up * 5f, Quaternion.identity);
                beam.transform.localScale = laser.lossyScale;
                beam.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                beam.useAutoRandomSeed = false;
                beam.randomSeed = 1;
                var previous = MyTime.time;
                var beamEnds = previous + 0.35f;
                while (beam != null && CanWarp(player))
                {
                    var now = MyTime.time;
                    if (IsWarpBlocked(game))
                        beamEnds += now - previous;
                    else
                    {
                        if (now >= beamEnds)
                            break;
                        beam.Simulate(1f + (beamEnds - now), true, true, false);
                    }
                    previous = now;
                    yield return null;
                }
            }
            finally
            {
                WarpInput = null;
                if (departure != null)
                    UnityEngine.Object.Destroy(departure);
                if (beam != null)
                    UnityEngine.Object.Destroy(beam.gameObject);
            }
        }

        static bool CanWarp(MyPlayer player)
        {
            return player != null && player == MyPlayer.Instance && !player.isTeleporting && !player.IsDead();
        }

        static bool IsWarpBlocked(GameManager game)
        {
            return !game.IsPlaying() || game.cutscene || MyTime.paused || Time.timeScale <= 0f
                || Rewards.IsBlockingUiOpen();
        }

        static void RetryWarp()
        {
            _warpFailures++;
            if (_warpFailures < 10)
            {
                _warpRetryAt = MyTime.time + 1f;
                return;
            }

            Log.Warning("Random Warp expired without a safe teleport after " + _warpFailures + " attempts.");
            _warps.Dequeue();
            _warpFailures = 0;
            _warpRetryAt = 0f;
        }

        static bool TryGetWarpReturnPoint(PlayerMovement movement, CapsuleCollider capsule, GameManager game,
            Vector3 current, out Vector3 returnPoint)
        {
            if (HasWarpSupport(current, capsule, game))
            {
                returnPoint = current;
                return true;
            }

            returnPoint = _warpRecoveryPlayer == movement ? _warpReturnPoint : movement.lastGroundedPosition;
            return HasWarpSupport(returnPoint, capsule, game);
        }

        static bool TryFindWarpLanding(Vector3 origin, int distance, PlayerMovement movement, CapsuleCollider capsule,
            GameManager game, out Vector3 point)
        {
            var offset = Vector3.zero;
            for (var i = 0; i < 10; i++)
            {
                var angle = UnityEngine.Random.Range(0f, Mathf.PI * 2f);
                offset = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * distance;
                if (TryWarpLanding(origin + offset, movement, capsule, game, out point))
                    return true;
            }

            if (TryWarpLanding(origin - offset, movement, capsule, game, out point))
                return true;

            var center = new Vector3(
                (SpawnPositions.minX + SpawnPositions.maxX) * 0.5f,
                origin.y,
                (SpawnPositions.minZ + SpawnPositions.maxZ) * 0.5f);
            var inward = Vector3.MoveTowards(origin, center, distance);
            return (inward - origin).sqrMagnitude > 0.01f
                && TryWarpLanding(inward, movement, capsule, game, out point);
        }

        static bool TryWarpLanding(Vector3 candidate, PlayerMovement movement, CapsuleCollider capsule, GameManager game, out Vector3 point)
        {
            point = default;
            var solids = game.whatIsGroundAndObjects.value;
            var above = new Vector3(candidate.x, 1000f, candidate.z);
            if (!IsInsideMap(candidate)
                || !Physics.Raycast(above, Vector3.down, out var ground, 2000f, solids, QueryTriggerInteraction.Ignore)
                || ground.normal.y < 0.65f
                || (game.whatIsObjects.value & (1 << ground.collider.gameObject.layer)) != 0)
                return false;

            const float dropHeight = 4.5f;
            var drop = ground.point + Vector3.up * dropHeight;
            GetWarpCapsule(capsule, movement.FeetPositionToRb(drop), out var bottom, out var top, out var radius);
            if (Physics.CheckCapsule(bottom, top, radius, solids | game.whatIsEnemy.value, QueryTriggerInteraction.Ignore))
                return false;

            if (!Physics.CapsuleCast(bottom, top, radius, Vector3.down, out var contact,
                    dropHeight + 0.5f, solids, QueryTriggerInteraction.Ignore)
                || contact.collider != ground.collider || contact.normal.y < 0.65f
                || Mathf.Abs(contact.distance - dropHeight) > 0.5f)
                return false;

            point = drop;
            return true;
        }

        static bool HasWarpSupport(Vector3 position, CapsuleCollider capsule, GameManager game)
        {
            var solids = game.whatIsGroundAndObjects.value;
            GetWarpCapsule(capsule, position, out var bottom, out var top, out var radius);
            var feet = bottom - Vector3.up * radius;
            return IsInsideMap(feet)
                && Physics.Raycast(feet + Vector3.up * 0.5f, Vector3.down, out var ground,
                    1f, solids, QueryTriggerInteraction.Ignore)
                && ground.normal.y >= 0.65f
                && !Physics.CheckCapsule(bottom, top, radius * 0.9f, solids, QueryTriggerInteraction.Ignore);
        }

        static void GetWarpCapsule(CapsuleCollider capsule, Vector3 bodyPosition, out Vector3 bottom, out Vector3 top, out float radius)
        {
            var bounds = capsule.bounds;
            var center = bodyPosition + (bounds.center - capsule.transform.position);
            radius = Mathf.Max(bounds.extents.x, bounds.extents.z);
            var segment = Vector3.up * Mathf.Max(0f, bounds.extents.y - radius);
            bottom = center - segment;
            top = center + segment;
        }

        static bool IsInsideMap(Vector3 point)
        {
            return point.x >= SpawnPositions.minX && point.x <= SpawnPositions.maxX
                && point.z >= SpawnPositions.minZ && point.z <= SpawnPositions.maxZ;
        }

        internal static void KeepWarpReturnPoint(PlayerMovement movement)
        {
            if (_warpRecoveryPlayer != movement)
                return;

            var game = GameManager.Instance;
            if (movement.grounded && game != null)
            {
                var capsule = movement.GetComponent<CapsuleCollider>();
                var body = movement.GetRb();
                if (capsule != null && capsule.enabled && body != null)
                {
                    var current = body.position;
                    if (HasWarpSupport(current, capsule, game))
                    {
                        movement.lastGroundedPosition = current;
                        _warpRecoveryPlayer = null;
                        return;
                    }
                }
            }

            movement.lastGroundedPosition = _warpReturnPoint;
        }

        internal static void ClearWarp()
        {
            StopWarpAnimation();
            _warpRetryAt = 0f;
            _warpRecoveryPlayer = null;
        }

        static void StopWarpAnimation()
        {
            _warp?.Dispose();
            _warp = null;
        }

        static bool StartSwarm(int duration)
        {
            var manager = EnemyManager.Instance;
            var controller = manager != null ? manager.summonerController : null;
            var stage = controller != null ? controller.stageSummoner : null;
            if (stage == null || duration < 1)
                return false;

            var enemies = CopyEnemies(stage.currentEnemies);
            if (enemies.Count == 0 && controller.timeline != null)
                enemies = CopyEnemies(controller.timeline.startEnemies);
            if (enemies.Count == 0)
                return false;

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
            return _trapSwarm != null;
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

        static List<string> RemoveItems(PlayerInventory inventory, int count, bool crowd)
        {
            var removed = new List<string>();
            var items = inventory.itemInventory;
            if (items == null || count < 1)
                return removed;

            Data.Initialize();
            for (var i = 0; i < count; i++)
            {
                var sorted = items.itemsSorted;
                var candidates = crowd ? RemovableItems(items) : null;
                var available = candidates?.Count ?? sorted?.Count ?? 0;
                if (available == 0) break;
                var index = UnityEngine.Random.Range(0, available);
                var pick = crowd ? candidates[index] : sorted[index];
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
                case "chest_price_increase":
                    return "Gold chest price rises one step";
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
            Traps.Flush();
        }
    }

    [HarmonyPatch(typeof(PlayerInput), "MovementInput")]
    internal static class TrapWarpInputPatch
    {
        public static bool Prefix(PlayerInput __instance)
        {
            return Traps.WarpInput != __instance;
        }
    }

    [HarmonyPatch(typeof(PlayerMovement), "VerifyPosition")]
    internal static class TrapWarpReturnPointPatch
    {
        public static void Postfix(PlayerMovement __instance)
        {
            Traps.KeepWarpReturnPoint(__instance);
        }
    }
}