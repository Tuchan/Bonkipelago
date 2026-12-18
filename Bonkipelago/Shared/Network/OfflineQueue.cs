using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Bonkipelago
{
    internal static class OfflineQueue
    {
        class FileState
        {
            public string Host { get; set; } = "";
            public int Port { get; set; }
            public string Username { get; set; } = "";
            public string Password { get; set; } = "";
            public string Seed { get; set; } = "";
            public int Slot { get; set; }
            public bool HasRoom { get; set; }
            public List<RoomState> Rooms { get; set; } = new();
        }

        class RoomState
        {
            public string Seed { get; set; } = "";
            public int Slot { get; set; }
            public int ItemIndex { get; set; } = -1;
            public List<long> Checks { get; set; } = new();
            public JObject GoalProgress { get; set; }
            public UnlockState Unlocks { get; set; }
            public HintState Hints { get; set; } = new();
        }

        internal sealed class HintState
        {
            public Dictionary<string, string> Known { get; set; } = new();
            public Dictionary<string, List<string>> Pending { get; set; } = new();
            public Dictionary<string, string> Sources { get; set; } = new();
            public int? Points { get; set; }
            public int Cost { get; set; }
        }

        internal sealed class UnlockState
        {
            public SortedDictionary<string, int> Totals { get; set; }
            public Dictionary<string, int> Received { get; set; } = new();
            public int InventorySize { get; set; }

            internal int Count(string name)
            {
                return Received.TryGetValue(name, out var count) ? count : 0;
            }
        }

        static FileState _state = new();
        internal static HintState Hints { get; private set; } = new();
        internal static UnlockState Unlocks { get; private set; }

        static string FilePath
        {
            get { return Path.Combine(GameSaves.StorageRoot, "offline-queue.json"); }
        }

        public static bool HasCredentials()
        {
            return !string.IsNullOrEmpty(_state.Host) && _state.Port > 0 && !string.IsNullOrEmpty(_state.Username);
        }

        public static bool HasRoom()
        {
            return _state.HasRoom;
        }

        public static string Host
        {
            get { return _state.Host ?? ""; }
        }

        public static int Port
        {
            get { return _state.Port; }
        }

        public static string Username
        {
            get { return _state.Username ?? ""; }
        }

        public static string Password
        {
            get { return _state.Password ?? ""; }
        }

        public static string Seed
        {
            get { return _state.Seed ?? ""; }
        }

        public static int Slot
        {
            get { return _state.Slot; }
        }

        public static void Load()
        {
            try
            {
                var path = FilePath;
                if (!File.Exists(path))
                    return;
                var loaded = JsonConvert.DeserializeObject<FileState>(File.ReadAllText(path));
                if (loaded == null)
                    return;
                loaded.Host ??= "";
                loaded.Username ??= "";
                loaded.Password ??= "";
                loaded.Seed ??= "";
                loaded.Rooms ??= new();
                foreach (var room in loaded.Rooms)
                {
                    if (room == null)
                        continue;
                    room.Seed ??= "";
                    room.Checks ??= new();
                    room.Hints ??= new();
                    room.Hints.Known ??= new();
                    room.Hints.Pending ??= new();
                    room.Hints.Sources ??= new();
                    if (room.Unlocks?.Totals == null || room.Unlocks.Received == null)
                        room.Unlocks = null;
                }
                loaded.Rooms.RemoveAll(room => room == null);
                _state = loaded;
                Unlocks = Current()?.Unlocks;
                Hints = Current()?.Hints ?? new();
            }
            catch (Exception e)
            {
                Log.Warning("Could not read saved checks: " + e.Message);
                Quarantine();
                _state = new FileState();
                Hints = new();
                Unlocks = null;
            }
        }

        static void Quarantine()
        {
            try
            {
                var path = FilePath;
                if (!File.Exists(path))
                    return;
                var bad = path + ".bad";
                if (File.Exists(bad))
                    File.Delete(bad);
                File.Move(path, bad);
            }
            catch (Exception e)
            {
                Log.Warning("Could not move the unreadable checks file: " + e.Message);
            }
        }

        public static void Remember(string host, int port, string username, string password, string seed, int slot, SortedDictionary<string, int> totals)
        {
            _state.Host = host ?? "";
            _state.Port = port;
            _state.Username = username ?? "";
            _state.Password = password ?? "";
            _state.Seed = seed ?? "";
            _state.Slot = slot;
            _state.HasRoom = _state.Seed.Length > 0;
            var room = _state.HasRoom ? FindOrAdd(_state.Seed, slot) : null;
            Unlocks = room?.Unlocks;
            Hints = room?.Hints ?? new();
            if (totals != null)
            {
                if (Unlocks == null || !Unlocks.Totals.SequenceEqual(totals))
                {
                    Unlocks = new UnlockState
                    {
                        Totals = totals,
                        Received = Unlocks?.Received ?? new(),
                        InventorySize = Unlocks?.InventorySize ?? 0
                    };
                }
                if (room != null) room.Unlocks = Unlocks;
            }
            Save();
        }

        internal static void UpdateUnlocks(IReadOnlyDictionary<string, int> items, int inventorySize)
        {
            var state = Unlocks;
            if (state == null || inventorySize < state.InventorySize) return;
            var changed = inventorySize != state.InventorySize;
            state.InventorySize = inventorySize;
            foreach (var name in state.Totals.Keys)
            {
                items.TryGetValue(name, out var count);
                if (state.Count(name) == count) continue;
                if (count == 0) state.Received.Remove(name);
                else state.Received[name] = count;
                changed = true;
            }
            if (changed) Save();
        }

        public static int ItemIndex()
        {
            var room = Current();
            return room == null ? -1 : room.ItemIndex;
        }

        public static void NoteItemIndex(int index)
        {
            if (index < 0)
                return;
            var room = Current();
            if (room == null || room.ItemIndex >= index)
                return;
            room.ItemIndex = index;
            Save();
        }

        public static bool AddCheck(long id)
        {
            var room = Current();
            if (room == null)
                return false;
            if (room.Checks.Contains(id))
                return true;
            room.Checks.Add(id);
            Save();
            return true;
        }

        public static void Hold(IEnumerable<long> ids)
        {
            var room = Current();
            if (room == null)
                return;
            var changed = false;
            foreach (var id in ids)
            {
                if (room.Checks.Contains(id))
                    continue;
                room.Checks.Add(id);
                changed = true;
            }
            if (changed)
                Save();
        }

        public static List<long> PeekChecks()
        {
            var room = Current();
            if (room == null || room.Checks.Count == 0)
                return new List<long>();
            return new List<long>(room.Checks);
        }

        public static bool HasCheck(long id)
        {
            var room = Current();
            return room != null && room.Checks.Contains(id);
        }

        public static JObject GoalProgress(string seed, int slot) => Find(seed, slot)?.GoalProgress;

        public static void NoteGoalProgress(string seed, int slot, JObject progress)
        {
            if (string.IsNullOrEmpty(seed))
                return;
            var room = FindOrAdd(seed, slot);
            if (JToken.DeepEquals(room.GoalProgress, progress))
                return;
            room.GoalProgress = progress;
            Save();
        }

        public static void RemoveChecks(string seed, int slot, ICollection<long> ids)
        {
            if (ids == null || ids.Count == 0)
                return;
            var room = Find(seed, slot);
            if (room == null || room.Checks.Count == 0)
                return;
            var sent = new HashSet<long>(ids);
            if (room.Checks.RemoveAll(sent.Contains) > 0)
                Save();
        }

        static RoomState Current()
        {
            if (!_state.HasRoom)
                return null;
            return Find(_state.Seed, _state.Slot);
        }

        static RoomState Find(string seed, int slot)
        {
            foreach (var room in _state.Rooms)
            {
                if (room.Slot == slot && room.Seed == seed)
                    return room;
            }
            return null;
        }

        static RoomState FindOrAdd(string seed, int slot)
        {
            var room = Find(seed, slot);
            if (room != null)
                return room;
            room = new RoomState { Seed = seed, Slot = slot };
            _state.Rooms.Add(room);
            return room;
        }

        internal static void Save()
        {
            try
            {
                var path = FilePath;
                var dir = Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(dir))
                    Directory.CreateDirectory(dir);
                var json = JsonConvert.SerializeObject(_state, Formatting.Indented);
                var temp = path + ".tmp";
                File.WriteAllText(temp, json);
                if (File.Exists(path))
                    File.Replace(temp, path, null);
                else
                    File.Move(temp, path);
            }
            catch (Exception e)
            {
                Log.Warning("Could not save checks: " + e.Message);
            }
        }
    }
}