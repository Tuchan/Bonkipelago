using System;
using System.Collections;

namespace Bonkipelago
{
    internal static class Loader
    {
        public static string ModDirectory { get; private set; }
        public static string GameRoot { get; private set; }
        public static string Version { get; private set; }
        public static string UpdateZipName { get; private set; }
        public static bool UpdatesViaModManager { get; private set; }

        private static Func<IEnumerator, object> _startCoroutine;
        private static Action<object> _stopCoroutine;

        public static void Configure(
            string modDirectory,
            string gameRoot,
            string version,
            string updateZipName,
            Func<IEnumerator, object> startCoroutine,
            Action<object> stopCoroutine,
            bool updatesViaModManager = false)
        {
            ModDirectory = modDirectory;
            GameRoot = gameRoot;
            Version = version;
            UpdateZipName = updateZipName;
            UpdatesViaModManager = updatesViaModManager;
            _startCoroutine = startCoroutine;
            _stopCoroutine = stopCoroutine;
        }

        public static object StartCoroutine(IEnumerator routine)
        {
            return _startCoroutine(routine);
        }

        public static void StopCoroutine(object routine)
        {
            _stopCoroutine(routine);
        }
    }
}
