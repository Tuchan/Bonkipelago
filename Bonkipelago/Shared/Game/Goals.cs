#if MELONLOADER
using Il2Cpp;
using Il2CppAssets.Scripts._Data.MapsAndStages;
using Il2CppAssets.Scripts.Actors;
using Il2CppAssets.Scripts.Actors.Player;
using Il2CppAssets.Scripts.Managers;
using Il2CppAssets.Scripts.Saves___Serialization.Progression;
using GameEnemy = Il2CppAssets.Scripts.Actors.Enemies.Enemy;
#else
using Assets.Scripts._Data.MapsAndStages;
using Assets.Scripts.Actors;
using Assets.Scripts.Actors.Player;
using Assets.Scripts.Managers;
using Assets.Scripts.Saves___Serialization.Progression;
using GameEnemy = Assets.Scripts.Actors.Enemies.Enemy;
#endif
using System.Collections.Generic;
using Archipelago.MultiClient.Net.Enums;
using Archipelago.MultiClient.Net.Packets;
using HarmonyLib;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace Bonkipelago
{
    internal static class Goals
    {
        const string Key = "bonkipelago_goal";
        const int TrackOff = 0;
        const int TrackSeparate = 1;
        const int TrackProgress = 2;
        const int CharactersOff = 0;
        const int CharactersAll = 1;
        const int CharactersPercent = 2;
        const int CharactersAmount = 3;
        const int CharactersSpecific = 4;
        const int ModeEvery = 0;
        const int ModePer = 1;
        const int ModeOff = 2;
        const int ModeTotal = 3;
        const int ModeAnyCharacters = 3;

        static int _characterMode = CharactersAll;
        static int _characterPercent = 50;
        static int _characterAmount = 10;
        static readonly List<string> _characterList = new();
        static int _track = TrackOff;
        static int _checks = 50;
        static int _items = 50;
        static int _progress = 50;
        static int _itemTotal;
        static int _checkTotal;
        static int _stageMode = ModeEvery;
        static int _stageWins = 1;
        internal static bool UniqueStageWins { get; private set; }
        static IReadOnlyList<string> _stageTiers = Array.Empty<string>();
        static IReadOnlyList<string> _winTiers = Array.Empty<string>();
        static string _stageTierLabel;
        internal static string WinTierLabel { get; private set; }
        static readonly Dictionary<string, int> _stageNeeds = new();
        static int _winMode = ModeEvery;
        static bool _everyCharacterWins = true;
        static int _characterWins = 1;
        static readonly Dictionary<string, int> _winNeeds = new();
        static int _winSize;
        internal static int WinTarget { get; private set; }
        static readonly Dictionary<(string tier, string character), int> _tierWinNeeds = new();
        static int _levelMode = ModeEvery;
        static int _rankSize;
        internal static int RankTarget { get; private set; }
        static bool _everyCharacterLevels = true;
        static int _characterLevels = 1;
        static readonly Dictionary<string, int> _levelNeeds = new();
        static bool _ready;
        static bool _finished;
        static string _seed;
        static int _slot;
        static Task _reportSend;
        static float _reportAfter;
        static int _generation;
        static int _run = -1;
        static int _countedRun = int.MinValue;
        static string _runTier;
        static readonly List<(string tier, string character)> _pending = new();

        static void Reset()
        {
            _generation++;
            _characterMode = CharactersAll;
            _characterPercent = 50;
            _characterAmount = 10;
            _characterList.Clear();
            _track = TrackOff;
            _ready = false;
            _finished = false;
            _reportSend = null;
            _reportAfter = 0;
            _countedRun = int.MinValue;
            _runTier = null;
            _pending.Clear();
            UniqueStageWins = false;
            _stageTiers = _winTiers = QuestTiers.Names;
            _stageTierLabel = WinTierLabel = null;
            _stageNeeds.Clear();
            _winNeeds.Clear();
            _levelNeeds.Clear();
            _tierWinNeeds.Clear();
            Save.Data.characterTierWins.Clear();
            Save.Data.stageWins.Clear();
            Save.Data.characterWins.Clear();
        }

        public static void Configure(object slotData)
        {
            var seed = Network.session.RoomState.Seed;
            var slotId = Network.currentLogin.Slot;
            var sameRoom = _seed == seed && _slot == slotId;
            var pending = sameRoom ? _pending.ToArray() : Array.Empty<(string tier, string character)>();
            var countedRun = _countedRun;
            var runTier = _runTier;
            Reset();
            _seed = seed;
            _slot = slotId;
            if (sameRoom)
            {
                _pending.AddRange(pending);
                _countedRun = countedRun;
                _runTier = runTier;
            }
            JToken token = slotData as JToken;
            if (token == null && slotData != null)
                token = JToken.FromObject(slotData);
            if (token is not JObject slot)
                return;

            _characterMode = CharacterMode(slot);
            _characterPercent = Clamp(Number(slot, "goal_character_percent", 50), 1, 100);
            _characterAmount = Clamp(Number(slot, "goal_character_amount", 10), 1, 999);
            ReadCharacterList(slot["goal_character_list"]);
            _track = Clamp(Number(slot, "goal_track", TrackOff), TrackOff, TrackProgress);
            _checks = Clamp(Number(slot, "goal_checks", 50), 1, 100);
            _items = Clamp(Number(slot, "goal_items", 50), 1, 100);
            _progress = Clamp(Number(slot, "goal_progress", 50), 1, 100);
            _itemTotal = Number(slot, "goal_item_total", 0);
            _checkTotal = Number(slot, "goal_check_total", 0);
            _stageMode = Clamp(Number(slot, "goal_stage_mode", ModeEvery), ModeEvery, ModeTotal);
            _stageWins = Clamp(Number(slot, "goal_stage_wins", 0), 0, 999);
            UniqueStageWins = _stageMode != ModeOff && On(slot, "goal_stage_unique", false);
            _stageTiers = ReadTiers(slot["goal_stage_tier"]);
            _winTiers = ReadTiers(slot["goal_win_tier"]);
            _stageTierLabel = TierLabel(_stageTiers) ?? "any tier";
            WinTierLabel = TierLabel(_winTiers);
            _stageNeeds["Forest 1"] = Clamp(Number(slot, "goal_forest_tier_1", 0), 0, 999);
            _stageNeeds["Forest 2"] = Clamp(Number(slot, "goal_forest_tier_2", 0), 0, 999);
            _stageNeeds["Forest 3"] = Clamp(Number(slot, "goal_forest_tier_3", 0), 0, 999);
            _stageNeeds["Desert 1"] = Clamp(Number(slot, "goal_desert_tier_1", 0), 0, 999);
            _stageNeeds["Desert 2"] = Clamp(Number(slot, "goal_desert_tier_2", 0), 0, 999);
            _stageNeeds["Desert 3"] = Clamp(Number(slot, "goal_desert_tier_3", 0), 0, 999);
            _stageNeeds["Graveyard"] = Clamp(Number(slot, "goal_graveyard_wins", 0), 0, 999);
            _winMode = Clamp(Number(slot, "goal_win_mode", ModeEvery), ModeEvery, ModeAnyCharacters);
            _winSize = Number(slot, "goal_win_size", 0);
            WinTarget = Number(slot, "goal_win_target", 0);
            if (slot["goal_tier_wins"] is JObject tierWins)
            {
                foreach (var tier in tierWins.Properties())
                {
                    if (tier.Value is not JObject counts) continue;
                    foreach (var pair in counts.Properties())
                    {
                        var count = Number(counts, pair.Name, 0);
                        if (count > 0)
                            _tierWinNeeds[(tier.Name, pair.Name)] = count;
                    }
                }
            }
            _everyCharacterWins = _winMode == ModeEvery;
            _characterWins = Clamp(Number(slot, "goal_character_wins", 0), 0, 999);
            ReadCounts(slot["goal_wins"] as JObject, _winNeeds);
            _levelMode = Clamp(Number(slot, "goal_level_mode", ModeEvery), ModeEvery, ModeAnyCharacters);
            _rankSize = Number(slot, "goal_level_size", 0);
            RankTarget = Number(slot, "goal_level_target", 0);
            _everyCharacterLevels = _levelMode == ModeEvery;
            _characterLevels = Clamp(Number(slot, "goal_character_levels", 0), 0, 999);
            ReadCounts(slot["goal_levels"] as JObject, _levelNeeds);
            if (slot["goal_characters"] == null && slot["goal_track"] == null && slot["goal"] != null)
                ApplyLegacy(Number(slot, "goal", 0));
            Log.Msg("Goal: " + Describe());
        }

        static void ApplyLegacy(int goal)
        {
            _characterMode = goal == 0 ? CharactersAll : CharactersOff;
            _track = goal == 1 || goal == 2 ? TrackSeparate : goal == 3 ? TrackProgress : TrackOff;
            if (goal != 4)
            {
                _stageWins = 0;
                foreach (var tier in _stageTiers)
                    _stageNeeds[tier] = 0;
            }
            if (goal != 5)
            {
                _characterWins = 0;
                _winNeeds.Clear();
            }
            if (goal != 6)
            {
                _characterLevels = 0;
                _levelNeeds.Clear();
            }
        }

        public static void BeginLoad()
        {
            var session = Network.session;
            if (session == null)
                return;
            var generation = _generation;
            var task = session.DataStorage[Scope.Slot, Key].GetAsync();
            task.ContinueWith(loaded =>
            {
                JToken token = null;
                if (loaded.Status == System.Threading.Tasks.TaskStatus.RanToCompletion)
                    token = loaded.Result;
                else if (loaded.IsFaulted)
                    Log.Error("Goal progress: " + loaded.Exception.GetBaseException().Message);
                var saved = token;
                Utils.RunLater(() => FinishLoad(saved, generation));
            });
        }

        public static void NoteWin()
        {
            if (string.IsNullOrEmpty(_seed) || _countedRun == _run)
                return;
            var tier = CurrentTier() ?? _runTier;
            var character = CurrentCharacter();
            if (tier == null && string.IsNullOrEmpty(character))
                return;
            _countedRun = _run;
            if (!_ready)
            {
                _pending.Add((tier, character));
                return;
            }
            ApplyWin(tier, character);
            Store();
            Check();
        }

        static void NoteStageBoss(GameEnemy enemy)
        {
            var tier = CurrentTier() ?? _runTier;
            if (tier == "Graveyard" || !enemy.IsStageBoss() || !MapController.IsTierFinalStage())
                return;
            NoteWin();
        }

        public static void Check()
        {
            if (!_ready || !Network.RoomConnected || RoomRules.GoalConfirmed || _finished || !Met())
                return;
            _finished = true;
            RoomRules.MarkNewGoal();
            Store();
            TickReport();
        }

        public static void TickReport()
        {
            if (!_ready || !_finished || !Network.RoomConnected || RoomRules.GoalConfirmed
                || Time.unscaledTime < _reportAfter || _reportSend is { IsCompleted: false })
                return;
            var target = Network.session;
            _reportAfter = Time.unscaledTime + 3f;
            _reportSend = target.Socket.SendPacketAsync(new StatusUpdatePacket { Status = ArchipelagoClientState.ClientGoal });
            _reportSend.ContinueWith(task =>
            {
                if (task.IsFaulted)
                    Log.Warning("Goal report failed: " + task.Exception.GetBaseException().Message);
            });
        }

        static void FinishLoad(JToken token, int generation)
        {
            if (generation != _generation)
                return;
            if (token is JObject saved)
            {
                _finished = Flag(saved["finished"]);
                ReadCounts(saved["stage_wins"] as JObject, Save.Data.stageWins);
                ReadCounts(saved["character_wins"] as JObject, Save.Data.characterWins);
                ReadCounts(saved["character_tier_wins"] as JObject, Save.Data.characterTierWins);
            }
            var local = OfflineQueue.GoalProgress(_seed, _slot);
            if (local != null)
            {
                _finished |= Flag(local["finished"]);
                MergeWins(local["stage_wins"] as JObject, Save.Data.stageWins);
                MergeWins(local["character_wins"] as JObject, Save.Data.characterWins);
                MergeWins(local["character_tier_wins"] as JObject, Save.Data.characterTierWins);
            }
            _ready = true;
            Network.MenuRefreshPending = true;
            var added = _pending.Count > 0;
            foreach (var win in _pending)
                ApplyWin(win.tier, win.character);
            _pending.Clear();
            if (added || (local != null && !JToken.DeepEquals(token, Snapshot())))
                Store();
            Check();
        }

        static void ApplyWin(string tier, string character)
        {
            if (!string.IsNullOrEmpty(tier))
            {
                Save.Data.stageWins.TryGetValue(tier, out var stages);
                Save.Data.stageWins[tier] = stages + 1;
            }
            if (!string.IsNullOrEmpty(character))
            {
                Save.Data.characterWins.TryGetValue(character, out var wins);
                Save.Data.characterWins[character] = wins + 1;
                if (!string.IsNullOrEmpty(tier) && ((UniqueStageWins && _stageTiers.Contains(tier))
                    || (_winMode != ModeOff && _winTiers.Count < QuestTiers.Names.Count && _winTiers.Contains(tier))
                    || _tierWinNeeds.ContainsKey((tier, character))))
                {
                    var key = $"{tier}/{character}";
                    Save.Data.characterTierWins[key] = Need(Save.Data.characterTierWins, key) + 1;
                }
            }
            Network.MenuRefreshPending = true;
            Log.Msg($"Win: {tier} {character}");
        }

        internal enum Kind { Unlock, Checks, Items, Progress, Stages, Wins, TierWins, Rank }

        internal readonly record struct Target(Kind Kind, int Current, int Required, string Subject = null, int Percent = 0, string Tier = null)
        {
            internal bool Complete => Required > 0 && Current >= Required;
        }

        internal static IEnumerable<Target> Targets()
        {
            if (!_ready || !Network.RoomConnected)
                yield break;

            if (_characterMode == CharactersSpecific)
            {
                Data.Initialize();
                foreach (var name in _characterList)
                    yield return CharacterUnlock(name);
                if (_characterList.Count == 0)
                    yield return new Target(Kind.Unlock, 0, 0);
            }
            else if (_characterMode != CharactersOff)
                yield return UnlockTarget();

            if (_track == TrackSeparate)
            {
                yield return new Target(Kind.Checks, Checked(), RequiredCount(CheckTotal(), _checks), Percent: _checks);
                yield return new Target(Kind.Items, ReceivedItems(), RequiredCount(_itemTotal, _items), Percent: _items);
            }
            if (_track == TrackProgress)
                yield return new Target(Kind.Progress, ProgressPercent(), _progress);

            if (StageActive())
            {
                if (_stageMode == ModeTotal)
                    yield return StageTarget(_stageTiers.Count == 1 ? _stageTiers[0] : null, _stageWins);
                else
                {
                    if (_stageTiers.Count == 0)
                        yield return new Target(Kind.Stages, 0, 0);
                    foreach (var tier in _stageTiers)
                    {
                        var need = _stageMode == ModeEvery ? _stageWins : Need(_stageNeeds, tier);
                        if (need > 0)
                            yield return StageTarget(tier, need);
                    }
                }
            }
            if (_winMode == ModeAnyCharacters)
                yield return new Target(Kind.Wins, ChoiceTargets(Kind.Wins).Count(target => target.Complete), _winSize);
            else if (CountActive(_winMode, _characterWins, _winNeeds))
                foreach (var target in CharacterTargets(Kind.Wins, _everyCharacterWins, _characterWins, _winNeeds, CharacterWinCount))
                    yield return target;
            foreach (var (pair, required) in _tierWinNeeds)
            {
                var wins = Need(Save.Data.characterTierWins, $"{pair.tier}/{pair.character}");
                yield return new Target(Kind.TierWins, wins, required, pair.character, Tier: pair.tier);
            }
            if (_levelMode == ModeAnyCharacters)
                yield return new Target(Kind.Rank, ChoiceTargets(Kind.Rank).Count(target => target.Complete), _rankSize);
            else if (CountActive(_levelMode, _characterLevels, _levelNeeds))
                foreach (var target in CharacterTargets(Kind.Rank, _everyCharacterLevels, _characterLevels, _levelNeeds, CharacterLevel))
                    yield return target;
        }

        static bool Met()
        {
            var any = false;
            foreach (var target in Targets())
            {
                if (!target.Complete)
                    return false;
                any = true;
            }
            return any;
        }

        static IReadOnlyList<string> ReadTiers(JToken value)
        {
            if (value is JArray list)
            {
                var selected = list.Values<string>().ToHashSet();
                return QuestTiers.Names.Where(selected.Contains).ToArray();
            }
            var tier = value?.Value<string>();
            return string.IsNullOrEmpty(tier) || tier == "any" ? QuestTiers.Names : new[] { tier };
        }

        static string TierLabel(IReadOnlyList<string> tiers)
        {
            if (tiers.Count == QuestTiers.Names.Count)
                return null;
            if (tiers.Count <= 2)
                return string.Join(" or ", tiers);
            return string.Join("/", tiers.Select(tier => tier == "Graveyard" ? "GY" : $"{tier[0]}{tier[^1]}"));
        }

        static Target StageTarget(string tier, int need)
        {
            int count;
            if (UniqueStageWins)
                count = StageWinners(tier).Count(t => t.Complete);
            else if (tier != null)
                count = Need(Save.Data.stageWins, tier);
            else
                count = _stageTiers.Sum(name => Need(Save.Data.stageWins, name));
            return new Target(Kind.Stages, count, need, tier, Tier: tier ?? _stageTierLabel);
        }

        internal static IEnumerable<Target> StageWinners(string tier)
        {
            foreach (var name in CharacterRoster.Names())
            {
                var won = tier == null
                    ? _stageTiers.Any(stage => Need(Save.Data.characterTierWins, $"{stage}/{name}") > 0)
                    : Need(Save.Data.characterTierWins, $"{tier}/{name}") > 0;
                yield return new Target(Kind.TierWins, won ? 1 : 0, 1, name, Tier: tier ?? _stageTierLabel);
            }
        }

        static bool StageActive()
        {
            if (_stageMode == ModeOff)
                return false;
            if (_stageMode == ModeEvery || _stageMode == ModeTotal)
                return _stageWins > 0;
            foreach (var tier in _stageTiers)
            {
                if (Need(_stageNeeds, tier) > 0)
                    return true;
            }
            return false;
        }

        static bool CountActive(int mode, int amount, Dictionary<string, int> needs)
        {
            if (mode == ModeOff)
                return false;
            if (mode == ModeEvery)
                return amount > 0;
            foreach (var count in needs.Values)
            {
                if (count > 0)
                    return true;
            }
            return false;
        }

        static int CharacterMode(JObject slot)
        {
            var value = slot["goal_characters"];
            if (value == null || value.Type == JTokenType.Null)
                return CharactersAll;
            if (value.Type == JTokenType.Boolean)
                return value.Value<bool>() ? CharactersAll : CharactersOff;
            if (value.Type == JTokenType.Integer)
                return Clamp(value.Value<int>(), CharactersOff, CharactersSpecific);
            if (value.Type == JTokenType.String)
            {
                switch (value.Value<string>())
                {
                    case "off":
                    case "false":
                        return CharactersOff;
                    case "percent":
                        return CharactersPercent;
                    case "amount":
                        return CharactersAmount;
                    case "specific":
                        return CharactersSpecific;
                    case "all":
                    case "true":
                        return CharactersAll;
                }
            }
            return CharactersAll;
        }

        static void ReadCharacterList(JToken token)
        {
            _characterList.Clear();
            if (token is not JArray list)
                return;
            foreach (var entry in list)
            {
                if (entry.Type != JTokenType.String)
                    continue;
                var name = entry.Value<string>();
                if (string.IsNullOrEmpty(name) || _characterList.Contains(name))
                    continue;
                _characterList.Add(name);
            }
        }

        internal static Target CharacterUnlock(string name) =>
            new(Kind.Unlock, Save.IsCharacterUnlocked(name) ? 1 : 0, 1, name);

        static Target UnlockTarget()
        {
            var total = 0;
            var unlocked = 0;
            foreach (var name in CharacterRoster.Names())
            {
                total++;
                if (Save.IsCharacterUnlocked(name))
                    unlocked++;
            }
            var required = _characterMode switch
            {
                CharactersAll => total,
                CharactersPercent => RequiredCount(total, _characterPercent),
                CharactersAmount => _characterAmount,
                _ => 0
            };
            return new Target(Kind.Unlock, unlocked, required);
        }

        static IEnumerable<Target> CharacterTargets(Kind kind, bool every, int amount, Dictionary<string, int> needs, Func<string, int> have)
        {
            var any = false;
            foreach (var name in CharacterRoster.Names())
            {
                var need = every ? amount : Need(needs, name);
                if (need <= 0)
                    continue;
                any = true;
                yield return new Target(kind, have(name), need, name);
            }
            if (!any)
                yield return new Target(kind, 0, 0);
        }

        internal static IEnumerable<Target> ChoiceTargets(Kind kind)
        {
            foreach (var name in CharacterRoster.Names())
            {
                yield return kind switch
                {
                    Kind.Wins => new Target(kind, CharacterWinCount(name), WinTarget, name),
                    Kind.Rank => new Target(kind, CharacterLevel(name), RankTarget, name),
                    _ => throw new ArgumentOutOfRangeException(nameof(kind))
                };
            }
        }

        static int CharacterWinCount(string name)
        {
            if (_winTiers.Count < QuestTiers.Names.Count)
                return _winTiers.Sum(tier => Need(Save.Data.characterTierWins, $"{tier}/{name}"));
            Save.Data.characterWins.TryGetValue(name, out var count);
            return count;
        }

        internal static int CharacterLevel(string name)
        {
            if (!System.Enum.TryParse(name, out ECharacter character))
                return 0;
            var progression = SaveManager.Instance != null ? SaveManager.Instance.progression : null;
            if (progression == null)
                return 0;
            var entry = progression.GetCharacterProgression(character);
            if (entry == null)
                return 0;
            return entry.GetRank();
        }

        static int Checked()
        {
            var session = Network.session;
            if (session == null)
                return 0;
            return RoomRules.ConfirmedCheckCount;
        }

        static int CheckTotal()
        {
            var session = Network.session;
            if (session != null && session.Locations.AllLocations.Count > 0)
                return session.Locations.AllLocations.Count;
            return _checkTotal;
        }

        static int ReceivedItems()
        {
            var session = Network.session;
            if (session == null)
                return 0;
            var count = 0;
            foreach (var item in session.Items.AllItemsReceived)
            {
                if (item.LocationId < 0)
                    continue;
                if (item.Flags.HasFlag(ItemFlags.Trap))
                    continue;
                count++;
            }
            return count;
        }

        static int RequiredCount(int total, int percent)
        {
            return (int)(((long)total * percent + 99) / 100);
        }

        static int PercentOf(int have, int total)
        {
            return total <= 0 ? 0 : (int)((long)have * 100 / total);
        }

        public static int ProgressPercent()
        {
            var checks = PercentOf(Checked(), CheckTotal());
            var items = PercentOf(ReceivedItems(), _itemTotal);
            return (checks + items) / 2;
        }

        internal static string CurrentTier()
        {
            var config = MapController.runConfig;
            if (config == null || config.mapData == null)
                return null;
            if (!QuestTiers.ByMap.TryGetValue(config.mapData.eMap.ToString(), out var tiers))
                return null;
            var index = config.mapTierIndex;
            if (index < 0 || index >= tiers.Length)
                return null;
            return tiers[index];
        }

        static string CurrentCharacter()
        {
            if (MyPlayer.Instance == null)
                return null;
            return MyPlayer.Instance.character.ToString();
        }

        static void Store()
        {
            if (!_ready)
                return;
            var progress = Snapshot();
            OfflineQueue.NoteGoalProgress(_seed, _slot, progress);
            if (Network.RoomConnected)
                Network.session.DataStorage[Scope.Slot, Key] = progress;
        }

        static JObject Snapshot()
        {
            var stages = new JObject();
            foreach (var pair in Save.Data.stageWins)
                stages[pair.Key] = pair.Value;
            var characters = new JObject();
            foreach (var pair in Save.Data.characterWins)
                characters[pair.Key] = pair.Value;
            return new JObject
            {
                ["finished"] = _finished,
                ["stage_wins"] = stages,
                ["character_wins"] = characters,
                ["character_tier_wins"] = JObject.FromObject(Save.Data.characterTierWins),
            };
        }

        static void ReadCounts(JObject source, Dictionary<string, int> target)
        {
            target.Clear();
            if (source == null)
                return;
            foreach (var pair in source.Properties())
            {
                if (pair.Value.Type == JTokenType.Integer)
                    target[pair.Name] = pair.Value.Value<int>();
            }
        }

        static void MergeWins(JObject source, Dictionary<string, int> target)
        {
            if (source == null)
                return;
            foreach (var pair in source.Properties())
            {
                if (pair.Value.Type == JTokenType.Integer && pair.Value.Value<int>() > Need(target, pair.Name))
                    target[pair.Name] = pair.Value.Value<int>();
            }
        }

        static int Need(Dictionary<string, int> counts, string name)
        {
            return counts.TryGetValue(name, out var count) ? count : 0;
        }

        static int Number(JObject slot, string key, int fallback)
        {
            var value = slot[key];
            if (value == null || value.Type == JTokenType.Null)
                return fallback;
            if (value.Type == JTokenType.Integer)
                return value.Value<int>();
            return fallback;
        }

        static int Clamp(int value, int min, int max)
        {
            if (value < min)
                return min;
            if (value > max)
                return max;
            return value;
        }

        static bool On(JObject slot, string key, bool fallback)
        {
            var value = slot[key];
            if (value == null || value.Type == JTokenType.Null)
                return fallback;
            if (value.Type == JTokenType.Boolean)
                return value.Value<bool>();
            if (value.Type == JTokenType.Integer)
                return value.Value<int>() != 0;
            return fallback;
        }

        static bool Flag(JToken value)
        {
            return value != null && value.Type == JTokenType.Boolean && value.Value<bool>();
        }

        static string Describe()
        {
            var parts = new List<string>();
            if (_characterMode == CharactersAll)
                parts.Add("all characters");
            else if (_characterMode == CharactersPercent)
                parts.Add(_characterPercent + "% of characters");
            else if (_characterMode == CharactersAmount)
                parts.Add(_characterAmount == 1 ? "1 character" : _characterAmount + " characters");
            else if (_characterMode == CharactersSpecific)
                parts.Add(_characterList.Count == 0 ? "no characters" : string.Join(", ", _characterList));
            if (_track == TrackSeparate)
                parts.Add(_checks + "% of checks and " + _items + "% of items");
            if (_track == TrackProgress)
                parts.Add(_progress + "% of the run");
            if (StageActive())
                parts.Add((_stageMode switch
                {
                    ModeTotal => $"{_stageWins} total wins on {_stageTierLabel}",
                    ModeEvery => $"{_stageWins} wins on each of {string.Join(", ", _stageTiers)}",
                    _ => "wins per tier on " + string.Join(", ", _stageTiers)
                }) + (UniqueStageWins ? " (one per character)" : ""));
            var winScope = WinTierLabel == null ? "" : " on " + string.Join(", ", _winTiers);
            if (_winMode == ModeAnyCharacters)
                parts.Add($"{WinTarget} wins each with any {_winSize} characters{winScope}");
            else if (CountActive(_winMode, _characterWins, _winNeeds))
                parts.Add((_everyCharacterWins ? _characterWins + " wins on every character" : "wins per character") + winScope);
            foreach (var (pair, required) in _tierWinNeeds)
                parts.Add($"{required} wins with {pair.character} on {pair.tier}");
            if (_levelMode == ModeAnyCharacters)
                parts.Add($"rank {RankTarget} with any {_rankSize} characters");
            else if (CountActive(_levelMode, _characterLevels, _levelNeeds))
                parts.Add(_everyCharacterLevels ? "rank " + _characterLevels + " on every character" : "ranks per character");
            return parts.Count == 0 ? "nothing" : string.Join(", ", parts);
        }

        [HarmonyPatch(typeof(GameManager), "StartPlaying")]
        static class GoalRunPatch
        {
            public static void Postfix()
            {
                _run++;
                _runTier = CurrentTier();
            }
        }

        [HarmonyPatch(typeof(GameEnemy), "EnemyDied", new System.Type[] { typeof(DamageContainer) })]
        static class GoalStageBossPatch
        {
            public static void Postfix(GameEnemy __instance)
            {
                NoteStageBoss(__instance);
            }
        }

        [HarmonyPatch(typeof(GameEnemy), "EnemyDied", new System.Type[0])]
        static class GoalStageBossPlainPatch
        {
            public static void Postfix(GameEnemy __instance)
            {
                NoteStageBoss(__instance);
            }
        }

        [HarmonyPatch(typeof(GraveyardBossRoom), "BossFightOver")]
        static class GoalGraveyardBossPatch
        {
            public static void Postfix()
            {
                NoteWin();
            }
        }

        [HarmonyPatch(typeof(Il2CppAssets.Scripts.Saves___Serialization.SaveFiles.ProgressionSaveFile), "OnGameOver")]
        static class GoalLevelPatch
        {
            public static void Postfix()
            {
                Check();
                Objectives.OnCharacterLevels();
            }
        }
    }
}
