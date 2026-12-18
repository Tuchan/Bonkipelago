using Archipelago.MultiClient.Net;
using Archipelago.MultiClient.Net.Enums;

namespace Bonkipelago
{
    internal sealed class CharacterCompletion
    {
        const int Quests = 1;
        const int Chests = 2;
        const int Both = 3;
        static int _questPercent;
        static int _chestPercent;

        readonly ArchipelagoSession _session = Network.session;
        readonly HashSet<long> _remaining = new();
        readonly string _character;

        internal int Remaining => _remaining.Count;
        internal string Progress { get; }
        internal bool CanFinish { get; }

        internal static void Configure(int mode, int quests, int chests)
        {
            _questPercent = mode is Quests or Both ? Math.Clamp(quests, 1, 100) : 0;
            _chestPercent = mode is Chests or Both ? Math.Clamp(chests, 1, 100) : 0;
        }

        internal static CharacterCompletion For(string character)
        {
            if ((_questPercent == 0 && _chestPercent == 0) || !Network.RoomConnected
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
            var targets = new List<string>();
            var pending = false;
            bool CheckTarget(string label, IReadOnlyCollection<long> ids, int percent)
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
                var need = (ids.Count * percent + 99) / 100;
                targets.Add(need == 0 ? $"No {label.ToLowerInvariant()}" : $"{label} {Math.Min(confirmed, need)}/{need}");
                return need > 0 && confirmed >= need;
            }

            var questsMet = CheckTarget("Quests", quests, _questPercent);
            var chestsMet = CheckTarget("Chests", chests, _chestPercent);
            if (quests.Count == 0 && chests.Length == 0)
                Progress = "No character checks";
            else if (Remaining == 0)
                Progress = pending ? "Sending checks..." : "All character checks complete";
            else
            {
                Progress = string.Join("   ", targets);
                if (!questsMet || !chestsMet)
                    return;
                CanFinish = RoomRules.AllowsManualRelease;
                if (!CanFinish)
                    Progress += _session.RoomState.ReleasePermissions == Permissions.Goal
                        ? "   Release locked until victory" : "   Release locked by room";
            }
        }

        internal void Finish()
        {
            if (!CanFinish || _session != Network.session)
                return;
            var current = For(_character);
            if (current == null || !current.CanFinish || !current._remaining.IsSubsetOf(_remaining))
                return;
            Network.CompleteCharacterChecks(_character, current._remaining);
        }
    }
}
