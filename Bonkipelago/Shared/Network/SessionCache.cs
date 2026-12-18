using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Threading;
using Archipelago.MultiClient.Net;

namespace Bonkipelago
{
    internal static class SessionCache
    {
        static ArchipelagoSession _session;
        static object _itemSnapshot;
        static int _checksVersion, _builtChecksVersion = -1, _locationCount = -1;
        static readonly Dictionary<string, int> Items = new(StringComparer.Ordinal);
        static readonly HashSet<long> Checked = new();
        static readonly HashSet<long> LocalChecks = new();
        static readonly HashSet<long> Locations = new();
        static int _characters;
        static int _revision;

        static void EnsureSession()
        {
            if (ReferenceEquals(_session, Network.session)) return;
            if (_session != null) _session.Locations.CheckedLocationsUpdated -= ChecksChanged;
            _session = Network.session;
            if (_session != null) _session.Locations.CheckedLocationsUpdated += ChecksChanged;
            _itemSnapshot = null;
            _builtChecksVersion = _locationCount = -1;
            Items.Clear();
            Checked.Clear();
            LocalChecks.Clear();
            Locations.Clear();
            _characters = 0;
            _revision++;
        }

        static void ChecksChanged(ReadOnlyCollection<long> locations)
        {
            Interlocked.Increment(ref _checksVersion);
        }

        static void EnsureItems()
        {
            EnsureSession();
            if (_session == null) return;
            var received = _session.Items.AllItemsReceived;
            if (ReferenceEquals(_itemSnapshot, received)) return;
            Items.Clear();
            _characters = 0;
            foreach (var item in received)
            {
                var name = item.ItemName ?? _session.Items.GetItemName(item.ItemId);
                if (string.IsNullOrEmpty(name)) continue;
                Items.TryGetValue(name, out var count);
                Items[name] = count + 1;
                if (count == 0 && name.StartsWith("Character - ", StringComparison.Ordinal)
                    && CharacterRoster.Includes(ItemNames.Resolve("characters", name.Substring("Character - ".Length))))
                    _characters++;
            }
            _itemSnapshot = received;
            _revision++;
        }

        internal static void SaveUnlocks()
        {
            try
            {
                EnsureItems();
                if (_session == null) return;
                OfflineQueue.UpdateUnlocks(Items, Items.Values.Sum());
                HintCache.SyncDetails(_session, _revision);
            }
            catch (Exception error)
            {
                Log.Warning("Could not sync Other unlocks: " + error.Message);
            }
        }

        public static int ItemRevision { get { EnsureItems(); return _revision; } }
        public static int Characters { get { EnsureItems(); return _characters; } }
        public static int ItemCount(string name)
        {
            EnsureItems();
            return Items.TryGetValue(name, out var count) ? count : 0;
        }

        public static void RecordCheck(long id)
        {
            EnsureSession();
            if (_session != null) LocalChecks.Add(id);
        }

        public static bool IsChecked(long id)
        {
            if (OfflineQueue.HasCheck(id))
                return true;
            EnsureSession();
            if (_session == null) return false;
            if (LocalChecks.Contains(id)) return true;
            var version = Volatile.Read(ref _checksVersion);
            if (_builtChecksVersion != version)
            {
                Checked.Clear();
                Checked.UnionWith(_session.Locations.AllLocationsChecked);
                _builtChecksVersion = version;
            }
            return Checked.Contains(id);
        }

        public static bool IsAvailable(long id)
        {
            EnsureSession();
            if (_session == null) return false;
            if (_locationCount <= 0)
            {
                var snapshot = _session.Locations.AllLocations;
                Locations.Clear();
                Locations.UnionWith(snapshot);
                _locationCount = snapshot.Count;
            }
            return Locations.Contains(id);
        }
    }
}