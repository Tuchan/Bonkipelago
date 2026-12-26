using Archipelago.MultiClient.Net;
using Bonkipelago.UI;

namespace Bonkipelago
{
    internal sealed class CharacterCompletion
    {
        enum State { Playing, Ready, Finishing, Complete }

        const int Quests = 1;
        const int Chests = 2;
        const int Both = 3;
        static int _questPercent;
        static int _chestPercent;
        static readonly Dictionary<string, State> States = new();
        static (int Checks, int Characters, bool Automatic)? _lastProgress;
        static bool Enabled => _questPercent != 0 || _chestPercent != 0;

        readonly ArchipelagoSession _session = Network.session;
        readonly HashSet<long> _remaining = new();
        readonly string _character;
        readonly State _state = State.Playing;

        internal string Progress { get; }
        internal bool CanFinish => _state == State.Ready;

        internal static void Configure(int mode, int quests, int chests)
        {
            _questPercent = mode is Quests or Both ? Math.Clamp(quests, 1, 100) : 0;
            _chestPercent = mode is Chests or Both ? Math.Clamp(chests, 1, 100) : 0;
            _lastProgress = null;
            States.Clear();
        }

        internal static void CheckProgress()
        {
            if (!Enabled || !Network.RoomConnected)
                return;

            var characters = Save.Data.unlockedCharacters;
            var automatic = RoomRules.AutomaticRelease;
            var progress = (RoomRules.ConfirmedCheckCount, characters.Count, automatic);
            if (progress == _lastProgress)
                return;
            _lastProgress = progress;

            foreach (var character in characters)
            {
                var known = States.TryGetValue(character, out var previous);
                if (previous == State.Complete) continue;
                var completion = For(character);
                if (completion == null) continue;
                if (automatic && completion.CanFinish)
                {
                    completion.Send();
                    continue;
                }

                var next = completion._state;
                if (previous == State.Finishing && next != State.Complete) continue;
                States[character] = next;
                if (!known || previous == next) continue;

                if (next == State.Ready)
                    CharacterBanner.ShowReady(character);
                else if (next == State.Complete && (previous == State.Finishing || !Network.IsReleaseBurstActive()))
                    CharacterBanner.ShowCleared(character);
                else if (previous == State.Ready)
                    CharacterBanner.DismissReady(character);
            }
        }

        internal static CharacterCompletion For(string character)
        {
            if (!Enabled || !Network.RoomConnected
                || !CharacterRoster.Includes(character) || !Save.IsCharacterUnlocked(character))
                return null;
            return new CharacterCompletion(character);
        }

        CharacterCompletion(string character)
        {
            _character = character;
            var quests = new HashSet<long>();
            foreach (var quest in GameData.Quests)
            {
                if (quest.Character && quest.Locations != null && quest.TryLocationId(character, out var id)
                    && SessionCache.IsAvailable(id))
                    quests.Add(id);
            }
            var chests = ArchipelagoChests.CharacterCheckIds(character).ToArray();
            var needed = new List<string>(2);
            var pending = false;
            bool CheckTarget(string unit, IReadOnlyCollection<long> ids, int percent)
            {
                var confirmed = 0;
                foreach (var id in ids)
                {
                    if (RoomRules.IsCheckConfirmed(id))
                        confirmed++;
                    else if (SessionCache.IsChecked(id))
                        pending = true;
                    else
                        _remaining.Add(id);
                }
                if (percent == 0)
                    return true;
                var target = (ids.Count * percent + 99) / 100;
                if (target > 0 && confirmed >= target)
                    return true;
                var left = target - confirmed;
                needed.Add(target == 0 ? $"No {unit}s" : $"{left} more {unit}{(left == 1 ? "" : "s")}");
                return false;
            }

            var questsMet = CheckTarget("quest", quests, _questPercent);
            var chestsMet = CheckTarget("chest", chests, _chestPercent);
            if (quests.Count == 0 && chests.Length == 0)
                Progress = "Unavailable";
            else if (_remaining.Count == 0)
            {
                if (!pending) _state = State.Complete;
                Progress = pending ? "Sending..." : "Complete";
            }
            else
            {
                if (questsMet && chestsMet) _state = State.Ready;
                Progress = CanFinish ? "Ready" : string.Join("\n", needed);
            }
        }

        internal void Finish()
        {
            if (!CanFinish || _session != Network.session || RoomRules.AutomaticRelease)
                return;
            var current = For(_character);
            if (current == null || !current.CanFinish || !current._remaining.IsSubsetOf(_remaining))
                return;
            current.Send();
        }

        void Send()
        {
            States[_character] = State.Finishing;
            CharacterBanner.DismissReady(_character);
            Network.CompleteCharacterChecks(_character, _remaining);
        }
    }
}