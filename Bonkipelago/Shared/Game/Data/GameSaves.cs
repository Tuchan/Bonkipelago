#if MELONLOADER
using Il2Cpp;
#endif
using System.Text;
using System.Reflection;
using HarmonyLib;
using Il2CppInterop.Runtime;
using Il2CppInterop.Runtime.InteropTypes;

namespace Bonkipelago
{
    internal static class GameSaves
    {
        const string ProgressionType = "Il2CppAssets.Scripts.Saves___Serialization.SaveFiles.ProgressionSaveFile";
        const string StatsType = "Il2CppAssets.Scripts.Saves___Serialization.SaveFiles.StatsSaveFile";

        internal static string StorageRoot { get; private set; }

        internal static void InitializeStorage()
        {
            StorageRoot = Path.Combine(UnityEngine.Application.persistentDataPath, "Bonkipelago", "Saves");
            MigrateDirectory(Path.Combine(Loader.ModDirectory, "Saves"), StorageRoot);
            System.IO.Directory.CreateDirectory(StorageRoot);
            Log.Warning("Bonkipelago saves: " + StorageRoot);
        }

        static void MigrateDirectory(string source, string destination)
        {
            if (System.IO.Directory.Exists(destination) || !System.IO.Directory.Exists(source)) return;
            var parent = Path.GetDirectoryName(destination);
            System.IO.Directory.CreateDirectory(parent);
            var staging = destination + ".migration-" + Guid.NewGuid().ToString("N");
            try
            {
                CopySaveDirectory(source, staging);
                System.IO.Directory.Move(staging, destination);
                Log.Warning("Copied existing Bonkipelago saves to: " + destination);
            }
            catch
            {
                if (System.IO.Directory.Exists(staging)) System.IO.Directory.Delete(staging, true);
                throw;
            }
        }

        static void CopySaveDirectory(string source, string destination)
        {
            System.IO.Directory.CreateDirectory(destination);
            foreach (var file in System.IO.Directory.GetFiles(source))
            {
                if (file.EndsWith(".tmp", StringComparison.OrdinalIgnoreCase)) continue;
                File.Copy(file, Path.Combine(destination, Path.GetFileName(file)));
            }
            foreach (var child in System.IO.Directory.GetDirectories(source))
                CopySaveDirectory(child, Path.Combine(destination, Path.GetFileName(child)));
        }

        public static void UseSession(string seed, int slot)
        {
            using var saveReason = SaveTiming.WithReason("session setup");
            var manager = SaveManager.Instance;
            manager.SaveProgression();
            manager.SaveStats();

            var previous = SaveManagerGetProgressionPathPatch.Directory;
            var sessionFolder = Sanitize(seed) + "_" + slot;
            var directory = Path.Combine(StorageRoot, "sessions", sessionFolder);
            try
            {
                MigrateDirectory(Path.Combine(Loader.ModDirectory, "Saves", "sessions", sessionFolder), directory);
                System.IO.Directory.CreateDirectory(directory);
                var progressionPath = Path.Combine(directory, "progression.json");
                var statsPath = Path.Combine(directory, "stats.json");
                if (File.Exists(progressionPath) != File.Exists(statsPath))
                    throw new IOException("Session save is incomplete; refusing to replace existing progress: " + directory);
                var fresh = !File.Exists(progressionPath);

                var progression = fresh ? Create(ProgressionType) : Read(progressionPath, ProgressionType);
                var stats = fresh ? Create(StatsType) : Read(statsPath, StatsType);

                manager.progression.OnDestroy();
                SaveManagerGetProgressionPathPatch.Directory = directory;
                Set(manager, "progression", progression);
                Set(manager, "stats", stats);
                if (!fresh)
                    GameManager.A_GameOver += (Il2CppSystem.Action)manager.progression.OnGameOver;
                if (fresh)
                {
                    manager.SaveProgression();
                    manager.SaveStats();
                }
                RefreshSilver(manager.progression.silver);
                Log.Msg("Game save: " + directory);
            }
            catch (Exception e)
            {
                SaveManagerGetProgressionPathPatch.Directory = previous;
                Log.Error("Game save: " + e);
            }
        }

        static void RefreshSilver(int silver)
        {
            var label = "<sprite name=silver> " + silver.ToString("N0");
            foreach (var counter in Cache.FindObjects<GoldCounter>(true))
            {
                counter.gameObject.SetActive(true);
                counter.t_silver.text = label;
            }
            foreach (var counter in Cache.FindObjects<KillsAndGoldCounter>(true))
                counter.t_silver.text = label;
        }

        public static void HideMenuSilver()
        {
            foreach (var counter in Cache.FindObjects<GoldCounter>(true))
                counter.gameObject.SetActive(false);
        }

        static object Create(string typeName)
        {
            var type = FindGameType(typeName);
            var save = Activator.CreateInstance(type);
            type.GetMethod("Init", Type.EmptyTypes).Invoke(save, null);
            return save;
        }

        static object Read(string path, string typeName)
        {
            var saveType = FindGameType(typeName);
            var json = (string)FindGameType("Il2Cpp.SimpleEncryptor").GetMethod("Decrypt").Invoke(null, new object[] { File.ReadAllText(path) });
            var nativeJsonReference = typeof(SaveManager).Assembly.GetReferencedAssemblies()
                .First(name => name.Name == "Il2CppNewtonsoft.Json" || name.Name == "Newtonsoft.Json");
            var nativeJson = Assembly.Load(nativeJsonReference);
            var convert = nativeJson.GetType("Il2CppNewtonsoft.Json.JsonConvert")
                ?? nativeJson.GetType("Newtonsoft.Json.JsonConvert")
                ?? throw new TypeLoadException("Native JsonConvert");
            var deserialize = convert.GetMethods().First(m =>
            {
                if (m.Name != "DeserializeObject" || m.IsGenericMethod)
                    return false;
                var parameters = m.GetParameters();
                return parameters.Length == 2
                    && parameters[0].ParameterType == typeof(string)
                    && parameters[1].ParameterType.FullName == "Il2CppSystem.Type";
            });
            return deserialize.Invoke(null, new object[] { json, Il2CppType.From(saveType) });
        }

        static void Set(SaveManager manager, string name, object value)
        {
            var property = typeof(SaveManager).GetProperty(name);
            if (value is Il2CppObjectBase && !property.PropertyType.IsInstanceOfType(value))
                value = typeof(Il2CppObjectBase).GetMethod("Cast").MakeGenericMethod(property.PropertyType).Invoke(value, null);
            property.SetValue(manager, value);
        }

        static Type FindGameType(string fullName)
        {
            var assembly = typeof(SaveManager).Assembly;
            return assembly.GetType(fullName)
                ?? assembly.GetType(fullName.StartsWith("Il2Cpp.") ? fullName.Substring(7) : fullName.Substring(6))
                ?? throw new TypeLoadException(fullName);
        }

        static string Sanitize(string seed)
        {
            if (string.IsNullOrWhiteSpace(seed))
                return "unknown";

            var invalid = Path.GetInvalidFileNameChars();
            var builder = new StringBuilder(seed.Length);
            foreach (var c in seed.Trim())
                builder.Append(Array.IndexOf(invalid, c) >= 0 ? '_' : c);

            var name = builder.ToString().Trim().TrimEnd('.', ' ');
            if (name.Length == 0 || name == "." || name == "..")
                return "unknown";
            return name;
        }
    }

    [HarmonyPatch(typeof(SaveManager), "GetProgressionPath")]
    internal static class SaveManagerGetProgressionPathPatch
    {
        public static string Directory;

        public static bool Prefix(ref string __result)
        {
            __result = Path.Combine(Folder(), "progression.json");
            return false;
        }

        public static string Folder()
        {
            if (string.IsNullOrEmpty(Directory))
                return GameSaves.StorageRoot;
            return Directory;
        }
    }

    [HarmonyPatch(typeof(SaveManager), "GetStatsPath")]
    internal static class SaveManagerGetStatsPathPatch
    {
        public static bool Prefix(ref string __result)
        {
            __result = Path.Combine(SaveManagerGetProgressionPathPatch.Folder(), "stats.json");
            return false;
        }
    }

    [HarmonyPatch(typeof(GoldCounter), "Start")]
    internal static class GoldCounterStartPatch
    {
        public static void Postfix()
        {
            if (!Network.IsConnectionActive())
                GameSaves.HideMenuSilver();
        }
    }
}