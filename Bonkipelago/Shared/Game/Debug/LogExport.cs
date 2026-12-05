using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Threading.Tasks;
using Application = UnityEngine.Application;

namespace Bonkipelago
{
    internal static class LogExport
    {
        static bool _exporting;

        internal static void Start()
        {
            if (_exporting)
                return;

            var playerLog = Application.consoleLogPath;
            if (string.IsNullOrEmpty(playerLog))
                playerLog = Path.Combine(Application.persistentDataPath, "Player.log");
            var gameRoot = Loader.GameRoot;
            var debugFolder = PlayDump.Folder();

            _exporting = true;
            Task.Run(() =>
            {
                string path = null;
                bool revealed = false;
                Exception error = null;
                try
                {
                    path = CreateArchive(playerLog, gameRoot, debugFolder);
                    revealed = RevealArchive(path);
                }
                catch (Exception failure)
                {
                    error = failure;
                }
                Utils.RunLater(() =>
                {
                    _exporting = false;
                    if (path == null)
                    {
                        Log.Error("Log export failed: " + error?.Message);
                        Utils.ShowDynamicWindow("Log export failed", error?.Message ?? "The ZIP could not be created.");
                        return;
                    }
                    Log.Msg("Logs exported to " + path);
                    if (!revealed)
                        Utils.ShowDynamicWindow("Logs exported", "The ZIP was saved here:\n" + path);
                });
            });
        }

        internal static string CreateArchive(string playerLog, string gameRoot, string debugFolder)
        {
            var exportFolder = Path.Combine(Path.GetDirectoryName(debugFolder), "Log Exports");
            Directory.CreateDirectory(exportFolder);
            var id = Guid.NewGuid().ToString("N")[..8];
            var path = Path.Combine(exportFolder, $"Bonkipelago-logs-{DateTime.UtcNow:yyyyMMdd-HHmmss}-{id}.zip");
            var temporaryPath = path + ".tmp";
            try
            {
                using (var stream = new FileStream(temporaryPath, FileMode.CreateNew))
                using (var zip = new ZipArchive(stream, ZipArchiveMode.Create))
                {
                    var skipped = new List<string>();
                    AddFile(zip, playerLog, "Player.log", skipped);
                    AddFile(zip, Path.Combine(Path.GetDirectoryName(playerLog), "Player-prev.log"), "Player-prev.log", skipped);

                    var melonFolder = Path.Combine(gameRoot, "MelonLoader");
                    var latestLog = Path.Combine(melonFolder, "Latest.log");
                    AddFile(zip, latestLog, "MelonLoader/Latest.log", skipped);
                    var melonLogs = Path.Combine(melonFolder, "Logs");
                    if (Directory.Exists(melonLogs))
                    {
                        var latestSessions = new DirectoryInfo(melonLogs).EnumerateFiles()
                            .Where(file => file.Extension.Equals(".log", StringComparison.OrdinalIgnoreCase))
                            .OrderByDescending(file => file.LastWriteTimeUtc)
                            .ThenByDescending(file => file.Name, StringComparer.Ordinal)
                            .Take(4)
                            .ToArray();
                        var firstPrevious = latestSessions.Length != 0 && SameSession(latestLog, latestSessions[0].FullName) ? 1 : 0;
                        foreach (var file in latestSessions.Skip(firstPrevious).Take(3))
                            AddFile(zip, file.FullName, "MelonLoader/Logs/" + file.Name, skipped);
                    }
                    AddFile(zip, Path.Combine(gameRoot, "BepInEx", "LogOutput.log"), "BepInEx/LogOutput.log", skipped);

                    if (Directory.Exists(debugFolder))
                    {
                        var options = new EnumerationOptions
                        {
                            RecurseSubdirectories = true,
                            AttributesToSkip = FileAttributes.ReparsePoint,
                        };
                        foreach (var file in Directory.EnumerateFiles(debugFolder, "*", options))
                        {
                            var relativePath = Path.GetRelativePath(debugFolder, file);
                            AddFile(zip, file, "Debug/" + relativePath.Replace(Path.DirectorySeparatorChar, '/'), skipped);
                        }
                    }

                    if (skipped.Count != 0)
                    {
                        using var notes = new StreamWriter(zip.CreateEntry("export-notes.txt").Open());
                        notes.WriteLine("Some logs could not be fully copied.");
                        foreach (var note in skipped)
                            notes.WriteLine(note);
                    }
                }

                File.Move(temporaryPath, path);
                return path;
            }
            finally
            {
                if (File.Exists(temporaryPath))
                    File.Delete(temporaryPath);
            }
        }

        static bool SameSession(string latestLog, string sessionLog)
        {
            const int headerSize = 512;
            try
            {
                using var latest = new BinaryReader(OpenLog(latestLog));
                using var session = new BinaryReader(OpenLog(sessionLog));
                var header = latest.ReadBytes(headerSize);
                return header.Length != 0 && header.AsSpan().SequenceEqual(session.ReadBytes(headerSize));
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                return false;
            }
        }

        static void AddFile(ZipArchive zip, string source, string entryName, List<string> skipped)
        {
            FileStream input;
            try
            {
                input = OpenLog(source);
            }
            catch (FileNotFoundException) { return; }
            catch (DirectoryNotFoundException) { return; }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                skipped.Add(entryName + " — " + error.Message);
                return;
            }

            using (input)
            using (var output = zip.CreateEntry(entryName, CompressionLevel.Fastest).Open())
                input.CopyTo(output);
        }

        static FileStream OpenLog(string path)
            => new(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);

        static bool RevealArchive(string path)
        {
            if (OperatingSystem.IsWindows())
            {
                try
                {
                    using var explorer = Process.Start(new ProcessStartInfo("explorer.exe", $"/select,\"{path}\""));
                    return explorer != null;
                }
                catch (Win32Exception) { return false; }
            }

            if (OperatingSystem.IsMacOS())
                return TryRun("open", "-R", path);

            if (OperatingSystem.IsLinux())
                return TryRun("dbus-send", "--session", "--print-reply", "--reply-timeout=2000",
                        "--dest=org.freedesktop.FileManager1", "/org/freedesktop/FileManager1",
                        "org.freedesktop.FileManager1.ShowItems", "array:string:" + new Uri(path).AbsoluteUri, "string:")
                    || TryRun("xdg-open", Path.GetDirectoryName(path));

            return false;
        }

        static bool TryRun(string command, params string[] arguments)
        {
            try
            {
                var start = new ProcessStartInfo(command);
                foreach (var argument in arguments)
                    start.ArgumentList.Add(argument);
                using var process = Process.Start(start);
                return process != null && (!process.WaitForExit(3000) || process.ExitCode == 0);
            }
            catch (Win32Exception) { return false; }
        }
    }
}
