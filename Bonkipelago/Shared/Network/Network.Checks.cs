using System.Collections.Generic;
using Bonkipelago.UI;

namespace Bonkipelago
{
    internal partial class Network
    {
        static readonly HashSet<long> _pendingChecks = new();
        static Task _checkSend;
        static float _checkRetryAt;

        public static void CompleteLocationCheck(string archipelagoItemName)
        {
            if (!GameData.LocationIds.TryGetValue(archipelagoItemName, out var locationId))
            {
                Log.Warning($"Unknown location: {archipelagoItemName}");
                return;
            }
            QueueCheck(locationId, archipelagoItemName);
        }

        public static void CompleteLocationId(long locationId)
        {
            QueueCheck(locationId, LocationLabel(locationId));
        }

        internal static void CompleteCharacterChecks(string character, IReadOnlyCollection<long> checks)
        {
            Log.Msg($"Finishing {character} with {checks.Count} remaining checks");
            OfflineQueue.Hold(checks);
            foreach (var id in checks)
            {
                SessionCache.RecordCheck(id);
                _pendingChecks.Add(id);
            }
            MenuRefreshPending = true;
        }

        static void QueueSavedChecks()
        {
            var queued = OfflineQueue.PeekChecks();
            if (queued.Count == 0)
                return;
            foreach (var id in queued)
            {
                SessionCache.RecordCheck(id);
                _pendingChecks.Add(id);
            }
            LogWindow.AppendLine("Sending " + queued.Count + " saved " + (queued.Count == 1 ? "check" : "checks") + ".");
            foreach (var id in queued)
                LogWindow.AppendLine(LocationLabel(id));
        }

        static void QueueCheck(long locationId, string label)
        {
            Log.Msg("Completing location: " + label + " (id: " + locationId + ")");
            SessionCache.RecordCheck(locationId);
            var saved = OfflineQueue.AddCheck(locationId);
            if (!IsSocketOpen())
            {
                if (!saved)
                    Log.Warning("Check was not saved because there is no connected room.");
                else
                    LogWindow.AppendLine("<color=yellow>Saved until reconnect:</color> " + label);
                MenuRefreshPending = true;
                return;
            }
            _pendingChecks.Add(locationId);
            MenuRefreshPending = true;
        }

        static string LocationLabel(long locationId)
        {
            if (session != null)
            {
                var name = session.Locations.GetLocationNameFromId(locationId, "Megabonk");
                if (!string.IsNullOrEmpty(name))
                    return name;
            }
            foreach (var pair in GameData.LocationIds)
            {
                if (pair.Value == locationId)
                    return pair.Key;
            }
            return "location " + locationId;
        }
    }
}
