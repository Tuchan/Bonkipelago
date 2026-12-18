using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Bonkipelago
{
    internal static class DebugLogHistory
    {
        const int KeepCopies = 10;
        const string HistoryName = "History";
        const string RunReportPattern = "run-start-*.txt";

        static readonly EnumerationOptions TopLevel = new() { AttributesToSkip = FileAttributes.ReparsePoint };
        static readonly EnumerationOptions Recursive = new()
        {
            AttributesToSkip = FileAttributes.ReparsePoint,
            RecurseSubdirectories = true,
        };

        internal static void StartSession(string folder)
        {
            TryMaintainHistory(() =>
            {
                if (!Directory.Exists(folder))
                    return;

                var previousFiles = Directory.EnumerateFiles(folder, "*", TopLevel)
                    .Concat(Directory.EnumerateDirectories(folder, "*", TopLevel)
                        .Where(dir => !string.Equals(Path.GetFileName(dir), HistoryName, StringComparison.OrdinalIgnoreCase))
                        .SelectMany(dir => Directory.EnumerateFiles(dir, "*", Recursive)))
                    .ToArray();
                var affectedGroups = new Dictionary<string, string>(StringComparer.Ordinal);
                foreach (var path in previousFiles)
                {
                    TryMaintainHistory(() =>
                    {
                        var history = ArchiveFolder(folder, path);
                        affectedGroups[history] = path;
                        ArchiveFile(folder, path);
                    });
                }

                foreach (var path in affectedGroups.Values)
                    TryMaintainHistory(() => Prune(folder, path));
            });
        }

        internal static string Write(string folder, string name, string text, bool archiveExisting = false, bool append = false)
        {
            Directory.CreateDirectory(folder);
            var path = Path.Combine(folder, name);
            var existed = File.Exists(path);
            if (existed && archiveExisting)
                ArchiveFile(folder, path);

            if (append)
                File.AppendAllText(path, text);
            else
                File.WriteAllText(path, text);

            if (!existed || archiveExisting)
                TryMaintainHistory(() => Prune(folder, path));
            return path;
        }

        static void ArchiveFile(string folder, string path)
        {
            var history = ArchiveFolder(folder, path);
            Directory.CreateDirectory(history);
            var stamp = File.GetLastWriteTimeUtc(path);
            var suffix = Guid.NewGuid().ToString("N")[..8];
            var name = IsRunReport(folder, path)
                ? Path.GetFileNameWithoutExtension(path) + "-" + suffix + Path.GetExtension(path)
                : $"{stamp:yyyyMMdd-HHmmssfff}-{suffix}{Path.GetExtension(path)}";
            File.Move(path, Path.Combine(history, name));
        }

        static string ArchiveFolder(string folder, string path)
        {
            var history = Path.Combine(folder, HistoryName);
            return IsRunReport(folder, path)
                ? Path.Combine(history, "Run Startup")
                : Path.Combine(history, "Files", Path.GetRelativePath(folder, path));
        }

        static bool IsRunReport(string folder, string path)
        {
            var name = Path.GetRelativePath(folder, path);
            return name.IndexOf(Path.DirectorySeparatorChar) < 0
                && name.StartsWith("run-start-", StringComparison.Ordinal)
                && name.EndsWith(".txt", StringComparison.Ordinal);
        }

        static void Prune(string folder, string path)
        {
            var history = ArchiveFolder(folder, path);
            var archived = Directory.Exists(history)
                ? new DirectoryInfo(history).EnumerateFiles("*", TopLevel)
                : Enumerable.Empty<FileInfo>();

            var keep = KeepCopies;
            if (IsRunReport(folder, path))
                archived = archived.Concat(new DirectoryInfo(folder).EnumerateFiles(RunReportPattern, TopLevel));
            else if (File.Exists(path))
                keep--;

            var oldest = archived.OrderByDescending(file => file.LastWriteTimeUtc)
                .ThenByDescending(file => file.Name, StringComparer.Ordinal)
                .Skip(keep)
                .ToArray();
            foreach (var file in oldest)
                file.Delete();
        }

        static void TryMaintainHistory(Action action)
        {
            try { action(); }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                Log.Warning("Could not rotate debug logs: " + error.Message);
            }
        }
    }
}
