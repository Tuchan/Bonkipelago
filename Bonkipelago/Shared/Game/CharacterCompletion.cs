using Archipelago.MultiClient.Net;

namespace Bonkipelago
{
    internal sealed class CharacterCompletion
    {
        const int Quests = 1;
        const int Chests = 2;
        const int Both = 3;
        static int _questPercent;
        static int _chestPercent;
        static (int Checks, int Characters)? _lastAutomaticProgress;
        static bool Enabled => _questPercent != 0 || _chestPercent != 0;

        readonly ArchipelagoSession _session = Network.session;
        readonly HashSet<long> _remaining = new();
        readonly string _character;

        internal string Progress { get; }
        internal bool CanFinish { get; }

        internal static void Configure(int mode, int quests, int chests)
        {
            _questPercent = mode is Quests or Both ? Math.Clamp(quests, 1, 100) : 0;
            _chestPercent = mode is Chests or Both ? Math.Clamp(chests, 1, 100) : 0;
            _lastAutomaticProgress = null;
        }

        internal static void CheckAutomatic()
        {
            if (!Enabled || !RoomRules.AutomaticRelease)
            {
                _lastAutomaticProgress = null;
                return;
            }

            var characters = Save.Data.unlockedCharacters;
            var progress = (RoomRules.ConfirmedCheckCount, characters.Count);
            if (progress == _lastAutomaticProgress)
                return;
            _lastAutomaticProgress = progress;

            foreach (var character in characters)
            {
                var completion = For(character);
                if (completion?.CanFinish == true && RoomRules.AutomaticRelease)
                    Network.CompleteCharacterChecks(character, completion._remaining);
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
                Progress = pending ? "Sending..." : "Complete";
            else
            {
                CanFinish = questsMet && chestsMet;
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
            Network.CompleteCharacterChecks(_character, current._remaining);
        }
    }
}
