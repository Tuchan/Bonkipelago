#if MELONLOADER
using Il2Cpp;
#endif
using System;
using System.Collections;
using System.IO;
using System.IO.Compression;
using System.Linq;
using Bonkipelago.UI;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.Networking;

namespace Bonkipelago
{
    internal static class Update
    {
        private static bool checkedForUpdates;
        private static bool checking;
        private static bool downloading;
        private static bool _checkPending;
        private static bool _waitingForCheck;
        private static float _nextCheckAt;
        private const float CheckCooldown = 10f;
        private const string ReleasesUrl = "https://api.github.com/repos/Tuchan/Bonkipelago/releases";
        private const string ThunderstorePackageUrl = "https://thunderstore.io/api/experimental/package/Tuchan/Bonkipelago/";
        private const string VersionsUrl = "https://bonkipelago.tuchan.fun/versions.json";

        private sealed class RequestHandle : IDisposable
        {
            public readonly UnityWebRequest Request;
            public RequestHandle(string url) { Request = UnityWebRequest.Get(url); }
            public void Dispose() { Request.Dispose(); }
        }

        public static void CheckForUpdates()
        {
            if (checkedForUpdates) return;
            checkedForUpdates = true;
            RemoveOldVersions();
            BeginCheck(false);
        }

        public static void CheckForUpdatesManually()
        {
            BeginCheck(true);
        }

        public static void RecheckForUpdates()
        {
            BeginCheck(false);
        }

        private static void BeginCheck(bool manual)
        {
            if (checking || downloading || Time.unscaledTime < _nextCheckAt)
            {
                if (manual && (checking || downloading))
                    Utils.ShowDynamicWindow("Updates", "An update check or download is already in progress.");
                else if (manual)
                    Utils.ShowDynamicWindow("Updates", "Please wait a few seconds before checking again.");
                else
                    QueueCheck();
                return;
            }
            StartCheck(manual);
        }

        private static void QueueCheck()
        {
            _checkPending = true;
            if (!_waitingForCheck)
                Loader.StartCoroutine(RunPendingCheck());
        }

        private static void StartCheck(bool manual)
        {
            _nextCheckAt = Time.unscaledTime + CheckCooldown;
            _checkPending = false;
            checking = true;
            Loader.StartCoroutine(CheckForUpdatesCoroutine(manual));
        }

        private static IEnumerator RunPendingCheck()
        {
            _waitingForCheck = true;
            while (checking || downloading || Time.unscaledTime < _nextCheckAt)
                yield return null;
            _waitingForCheck = false;
            if (!_checkPending)
                yield break;
            _checkPending = false;
            BeginCheck(false);
        }

        private static IEnumerator CheckForUpdatesCoroutine(bool manual)
        {
            try
            {
                JObject metadata = null;
                using (var handle = new RequestHandle(VersionsUrl))
                {
                    var request = handle.Request;
                    request.timeout = 5;
                    request.SendWebRequest();
                    while (!request.isDone) yield return null;
                    if (request.result == UnityWebRequest.Result.Success)
                    {
                        try { metadata = JObject.Parse(request.downloadHandler.text ?? ""); }
                        catch (Newtonsoft.Json.JsonException error) { Log.Warning("Invalid version metadata: " + error.Message); }
                    }
                }
                if (!manual && metadata != null && !IsVersionCompatible(metadata, Utils.GetModVersion(), Utils.GetGameVersion()))
                {
                    Utils.ShowDynamicWindow("Version Mismatch", $"Bonkipelago {Utils.GetModVersion()} is not compatible with Megabonk {Utils.GetGameVersion()}. Please install the correct game version.");
                    Utils.RunLater(() => Loader.StartCoroutine(AttachQuitOnDestroyCoroutine()));
                    yield break;
                }

                var messages = metadata?["update_messages"] as JObject;
                if (Loader.UpdatesViaModManager)
                {
                    using var packageHandle = new RequestHandle(ThunderstorePackageUrl);
                    var package = packageHandle.Request;
                    package.SendWebRequest();
                    while (!package.isDone) yield return null;
                    ShowThunderstoreUpdateStatus(package, manual, messages);
                    yield break;
                }

                var releases = new System.Collections.Generic.List<JObject>();
                for (var page = 1; ; page++)
                {
                    using var requestHandle = new RequestHandle($"{ReleasesUrl}?per_page=100&page={page}");
                    var request = requestHandle.Request;
                    request.SendWebRequest();
                    while (!request.isDone) yield return null;
                    if (request.result != UnityWebRequest.Result.Success)
                    {
                        Log.Warning($"Update check failed: {request.error}");
                        if (manual) Utils.ShowDynamicWindow("Update check failed", "Could not check GitHub releases. Please try again later.");
                        yield break;
                    }
                    JArray batch = null;
                    try { batch = JArray.Parse(request.downloadHandler.text); }
                    catch (Exception error) { Log.Error("Invalid release response: " + error.Message); }
                    if (batch == null)
                    {
                        if (manual) Utils.ShowDynamicWindow("Update check failed", "GitHub returned an invalid release response.");
                        yield break;
                    }
                    releases.AddRange(batch.OfType<JObject>());
                    if (batch.Count < 100) break;
                }

                var release = ReleaseUpdates.Select(releases, Utils.GetModVersion(), BonkipelagoSettings.BetaUpdatesEnabled, Loader.UpdateZipName);
                if (release == null)
                {
                    if (manual) Utils.ShowDynamicWindow("No updates available", BonkipelagoSettings.BetaUpdatesEnabled
                        ? "No newer stable or beta release is available for your mod loader."
                        : "No newer stable release is available for your mod loader.");
                    yield break;
                }
                ShowUpdateAvailable(release, messages);
            }
            finally { checking = false; }
        }

        private static void ShowThunderstoreUpdateStatus(UnityWebRequest request, bool manual, JObject messages)
        {
            if (request.result != UnityWebRequest.Result.Success)
            {
                Log.Warning($"Thunderstore update check failed: {request.error}");
                if (manual) Utils.ShowDynamicWindow("Update check failed", "Could not check Thunderstore for updates. Please try again later.");
                return;
            }

            string latestVersion = null;
            try { latestVersion = JObject.Parse(request.downloadHandler.text).SelectToken("latest.version_number")?.ToString(); }
            catch (Newtonsoft.Json.JsonException error) { Log.Warning("Invalid Thunderstore package response: " + error.Message); }

            var installedVersion = Utils.GetModVersion();
            if (!ReleaseVersion.TryParse(latestVersion, out var latest) || !ReleaseVersion.TryParse(installedVersion, out var installed))
            {
                Log.Warning("Could not compare the installed Bonkipelago version with Thunderstore.");
                if (manual) Utils.ShowDynamicWindow("Update check failed", "Could not compare your version with the latest version on Thunderstore.");
                return;
            }

            if (latest.CompareTo(installed) > 0)
                ShowUpdateAvailable(new UpdateRelease { Tag = latestVersion, ParsedVersion = latest }, messages);
            else if (manual)
                Utils.ShowDynamicWindow("No updates available", "No newer version of Bonkipelago is available on Thunderstore.");
        }

        private static void ShowUpdateAvailable(UpdateRelease release, JObject messages)
        {
            var title = release.IsBeta ? "Beta update available" : "New version available";
            var message = $"Bonkipelago {release.Version} is available. You have {Utils.GetModVersion()}.";
            if (release.IsBeta) message += " This is a beta release.";
            var note = messages?[release.Version] is JValue { Value: string text } ? text.Trim() : null;
            var managed = Loader.UpdatesViaModManager;
            var instructions = managed ? "Close Megabonk and install the update through your mod manager."
                : release.IsBeta ? "Install this beta version?" : "Install this version?";
            Utils.ShowChoiceWindow(title, message,
                "Yes", Color.green, managed ? null : () => StartDownloadAndInstall(release),
                managed ? "Close" : "No", Color.red, () => { },
                update: new UpdatePrompt(note, instructions, () => Application.OpenURL(release.ReleaseUrl)));
        }

        private static void StartDownloadAndInstall(UpdateRelease release)
        {
            if (downloading) return;
            downloading = true;
            Loader.StartCoroutine(DownloadAndInstallCoroutine(release));
        }

        private static IEnumerator DownloadAndInstallCoroutine(UpdateRelease release)
        {
            try
            {
                using var downloadHandle = new RequestHandle(release.DownloadUrl);
                var download = downloadHandle.Request;
                download.SendWebRequest();
                while (!download.isDone) yield return null;
                if (download.result != UnityWebRequest.Result.Success)
                {
                    Utils.ShowDynamicWindow("Update failed", "The update could not be downloaded. Please try again later.");
                    yield break;
                }
                try
                {
                    if (release.IsZip)
                    {
                        var path = Path.Combine(Path.GetTempPath(), "bonkipelago_update_" + Guid.NewGuid() + ".zip");
                        try
                        {
                            File.WriteAllBytes(path, download.downloadHandler.data);
                            InstallUpdate(path);
                        }
                        finally { if (File.Exists(path)) File.Delete(path); }
                    }
                    else
                    {
                        var target = InstalledModPath();
                        var staged = target + ".download";
                        var previous = target + ".oldversion";
                        var movedAside = false;
                        try
                        {
                            File.WriteAllBytes(staged, download.downloadHandler.data);
                            RemoveOldVersions();
                            if (File.Exists(previous))
                                previous = target + ".oldversion-" + Guid.NewGuid().ToString("N");
                            if (File.Exists(target))
                            {
                                File.Move(target, previous);
                                movedAside = true;
                            }
                            File.Move(staged, target);
                            movedAside = false;
                        }
                        catch
                        {
                            if (movedAside && !File.Exists(target) && File.Exists(previous))
                                File.Move(previous, target);
                            throw;
                        }
                        finally { if (File.Exists(staged)) File.Delete(staged); }
                    }
                    Utils.ShowDynamicWindow("Update installed", $"Bonkipelago {release.Version} has been installed. Restart Megabonk to load it.");
                }
                catch (Exception error)
                {
                    Log.Error("Update installation failed: " + error);
                    Utils.ShowDynamicWindow("Update failed", "The update could not be installed. Close the game and install the update manually.");
                }
            }
            finally { downloading = false; }
        }

        private static bool IsVersionCompatible(JObject root, string modVersion, string gameVersion)
        {
            Log.Msg($"Checking if version {modVersion} is compatible with game version {gameVersion}");
            try
            {
                var versions = root["versions"] as JArray;
                if (versions == null) return true;

                JObject entry = null;
                foreach (var v in versions)
                {
                    if (v is not JObject jo || !MatchesModVersionEntry(jo, modVersion)) continue;
                    entry = jo;
                    break;
                }

                if (entry == null) return true;

                var allowed = entry["allowed"] as JArray;
                var disabled = entry["disabled"] as JArray;

                if (disabled != null)
                {
                    foreach (var constraint in disabled)
                    {
                        var s = constraint?.ToString();
                        if (!string.IsNullOrEmpty(s) && MatchesVersionConstraint(gameVersion, s.Trim()))
                            return false;
                    }
                }

                if (allowed != null && allowed.Count > 0)
                {
                    var inAllowed = allowed.Any(a => (a?.ToString()) == gameVersion);
                    if (!inAllowed) return false;
                }

                return true;
            }
            catch
            {
                return true;
            }
        }

        private static bool MatchesModVersionEntry(JObject entry, string modVersion)
        {
            var verToken = entry["version"];
            if (verToken is JArray verArray)
            {
                if (verArray.Count == 0) return false;
                foreach (var v in verArray)
                {
                    var s = v?.ToString()?.Trim();
                    if (string.IsNullOrEmpty(s) || !MatchesVersionConstraint(modVersion, s))
                        return false;
                }

                return true;
            }

            return (verToken?.ToString()) == modVersion;
        }

        private static bool MatchesVersionConstraint(string actualVersion, string constraint)
        {
            if (string.IsNullOrEmpty(constraint)) return false;
            if (!Version.TryParse(actualVersion, out var gv)) return false;

            if (constraint.StartsWith("<="))
            {
                if (Version.TryParse(constraint.Substring(2).Trim(), out var cv))
                    return gv <= cv;
            }
            else if (constraint.StartsWith(">="))
            {
                if (Version.TryParse(constraint.Substring(2).Trim(), out var cv))
                    return gv >= cv;
            }
            else if (constraint.StartsWith("<"))
            {
                if (Version.TryParse(constraint.Substring(1).Trim(), out var cv))
                    return gv < cv;
            }
            else if (constraint.StartsWith(">"))
            {
                if (Version.TryParse(constraint.Substring(1).Trim(), out var cv))
                    return gv > cv;
            }
            else if (Version.TryParse(constraint, out var cv))
            {
                return gv == cv;
            }

            return false;
        }

        private static void InstallUpdate(string zipPath)
        {
            var gameRoot = Loader.GameRoot;
            using (var fs = File.OpenRead(zipPath))
            using (var archive = new ZipArchive(fs, ZipArchiveMode.Read))
            {
                foreach (var entry in archive.Entries)
                {
                    var destPath = Path.GetFullPath(Path.Combine(gameRoot, entry.FullName));
                    var root = Path.GetFullPath(gameRoot).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
                    if (!destPath.StartsWith(root, StringComparison.OrdinalIgnoreCase))
                        throw new InvalidDataException("Update archive contains a path outside the game directory.");
                    if (string.IsNullOrEmpty(entry.Name))
                        Directory.CreateDirectory(destPath);
                    else
                    {
                        Directory.CreateDirectory(Path.GetDirectoryName(destPath));
                        entry.ExtractToFile(destPath, true);
                    }
                }
            }
            File.Delete(zipPath);
        }

        private static IEnumerator AttachQuitOnDestroyCoroutine()
        {
            var ui = Cache.GetGameObject("AlwaysManagers/AlwaysUI");
            if (ui == null) yield break;
            var dynamicWindows = Cache.GetComponent<DynamicWindows>(ui);
            if (dynamicWindows == null) yield break;

            while (dynamicWindows.HasWindows() == true)
            {
                yield return new WaitForSeconds(1f);
            }
            Log.Warning("Window is closed, quitting. This is not a bug. You shouldn't play with an incompatible version of the game.");
            Application.Quit();
        }

        private static string InstalledModPath()
        {
            if (Loader.UpdateZipName == "Bonkipelago-BepInEx.zip")
                return Path.Combine(Loader.ModDirectory, "Bonkipelago.dll");
            return Path.Combine(Loader.GameRoot, "Mods", "Bonkipelago.dll");
        }

        private static void RemoveOldVersions()
        {
            var directory = Path.GetDirectoryName(InstalledModPath());
            if (!Directory.Exists(directory)) return;
            foreach (var path in Directory.GetFiles(directory, Path.GetFileName(InstalledModPath()) + ".oldversion*"))
            {
                try { File.Delete(path); }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
        }
    }
}
