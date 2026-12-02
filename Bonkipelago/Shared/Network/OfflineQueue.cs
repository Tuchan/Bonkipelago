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
        }

        static FileState _state = new();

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
                }
                loaded.Rooms.RemoveAll(room => room == null);
                _state = loaded;
            }
            catch (Exception e)
            {
                Log.Warning("Could not read saved checks: " + e.Message);
                Quarantine();
                _state = new FileState();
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

        public static void Remember(string host, int port, string username, string password, string seed, int slot)
        {
            _state.Host = host ?? "";
            _state.Port = port;
            _state.Username = username ?? "";
            _state.Password = password ?? "";
            _state.Seed = seed ?? "";
            _state.Slot = slot;
            _state.HasRoom = _state.Seed.Length > 0;
            if (_state.HasRoom)
                FindOrAdd(_state.Seed, slot);
            Save();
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

        static void Save()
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
