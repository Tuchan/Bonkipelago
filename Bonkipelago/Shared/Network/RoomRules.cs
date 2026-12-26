using Archipelago.MultiClient.Net;
using Archipelago.MultiClient.Net.Enums;
using Bonkipelago.UI;

namespace Bonkipelago
{
    internal static class RoomRules
    {
        static readonly Version ProtocolVersion = new(0, 6, 7);
        static readonly Version PreviousProtocolVersion = new(0, 6, 6);
        static readonly HashSet<long> ConfirmedChecks = new();
        static bool? _race;
        static int _locationCount;
        static bool _crowdControlAllowed;
        static bool _newGoal;

        public static bool GoalConfirmed { get; private set; }
        public static bool Casual => Network.RoomConnected && _race == false;
        public static int ConfirmedCheckCount => ConfirmedChecks.Count;

        public static bool AllowsMenuHints => Casual && (Network.session.RoomState.RemainingPermissions switch
        {
            Permissions.Enabled => true,
            Permissions.Goal => GoalConfirmed,
            _ => false,
        });

        public static bool AutomaticRelease => Network.RoomConnected
            && Network.session.RoomState.ReleasePermissions is Permissions.Auto or Permissions.AutoEnabled;

        public static bool AllowsManualRelease => Network.RoomConnected && ConfirmedCheckCount < _locationCount
            && CanUse(Network.session.RoomState.ReleasePermissions);

        public static bool ReleaseSpent => Network.RoomConnected && _locationCount > 0
            && ConfirmedCheckCount >= _locationCount
            && CanUse(Network.session.RoomState.ReleasePermissions);

        public static bool AllowsManualCollect => Network.RoomConnected
            && CanUse(Network.session.RoomState.CollectPermissions);

        public static int HintCost
        {
            get
            {
                var percentage = Network.session?.RoomState.HintCostPercentage ?? 0;
                return percentage == 0 ? 0 : Math.Max(1, (int)(percentage * 0.01 * _locationCount));
            }
        }

        public static async Task<LoginResult> ConnectAndLoginAsync(ArchipelagoSession target, string slot, string password)
        {
            var room = await target.ConnectAsync().WaitAsync(TimeSpan.FromSeconds(4));
            var version = room.Version?.ToVersion() == PreviousProtocolVersion
                ? PreviousProtocolVersion : ProtocolVersion;
            return await target.LoginAsync("Megabonk", slot, ItemsHandlingFlags.AllItems, version, password: password);
        }

        public static void Begin(ArchipelagoSession target)
        {
            target.DataStorage.TrackClientStatus(status =>
                Utils.RunLater(() => ApplyGoalStatus(target, status)), retrieveCurrentClientStatus: false);
            target.DataStorage.GetClientStatusAsync().ContinueWith(task =>
            {
                if (task.IsCompletedSuccessfully)
                    Utils.RunLater(() => ApplyGoalStatus(target, task.Result));
                else if (task.IsFaulted)
                    Log.Warning("Could not read the room's goal status: " + task.Exception.GetBaseException().Message);
            });

            target.DataStorage[Scope.ReadOnly, "race_mode"].GetAsync<int?>().ContinueWith(task =>
            {
                if (task.IsCompletedSuccessfully)
                    Utils.RunLater(() =>
                    {
                        if (!Network.RoomConnected || target != Network.session)
                            return;
                        _race = task.Result.HasValue ? task.Result.Value > 0 : null;
                        Network.MenuRefreshPending = true;
                    });
                else if (task.IsFaulted)
                    Log.Warning("Could not read the room's race mode: " + task.Exception.GetBaseException().Message);
            });
        }

        static void ApplyGoalStatus(ArchipelagoSession target, ArchipelagoClientState status)
        {
            if (!Network.RoomConnected || target != Network.session || status != ArchipelagoClientState.ClientGoal)
                return;
            GoalConfirmed = true;
            if (_newGoal && !AutomaticRelease && AllowsManualRelease)
                CharacterBanner.ShowGameReady();
            _newGoal = false;
            Network.MenuRefreshPending = true;
        }

        internal static void MarkNewGoal() => _newGoal = true;

        public static void StartChecks(long[] checkedLocations, long[] missingLocations)
        {
            _locationCount = (checkedLocations?.Length ?? 0) + (missingLocations?.Length ?? 0);
            if (checkedLocations != null)
                ConfirmedChecks.UnionWith(checkedLocations);
        }

        public static void ConfirmChecks(long[] locations)
        {
            var wasComplete = _locationCount > 0 && ConfirmedCheckCount >= _locationCount;
            if (locations != null)
                ConfirmedChecks.UnionWith(locations);
            if (!wasComplete && _locationCount > 0 && ConfirmedCheckCount >= _locationCount)
                CharacterBanner.ShowGameCleared();
        }

        public static bool IsCheckConfirmed(long id) => ConfirmedChecks.Contains(id);

        public static void Reset()
        {
            _crowdControlAllowed = false;
            _newGoal = false;
            _race = null;
            GoalConfirmed = false;
            _locationCount = 0;
            ConfirmedChecks.Clear();
        }

        static bool CanUse(Permissions permissions)
        {
            switch (permissions)
            {
                case Permissions.Enabled:
                case Permissions.AutoEnabled:
                    return true;
                case Permissions.Goal:
                    return GoalConfirmed;
                default:
                    return false;
            }
        }

        public static bool CanUseCrowdControl()
        {
            return _crowdControlAllowed && Network.RoomConnected;
        }

        public static bool HandleServerChat(string message)
        {
            if (!Network.RoomConnected || string.IsNullOrEmpty(Network.playerName)) return false;
            if (message == "bonkcc approve " + Network.playerName)
                _crowdControlAllowed = true;
            else if (message == "bonkcc revoke " + Network.playerName)
                _crowdControlAllowed = false;
            else
                return false;
            return true;
        }
    }
}
