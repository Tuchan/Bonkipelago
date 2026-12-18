using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Newtonsoft.Json.Linq;

namespace Bonkipelago
{
    internal sealed class ReleaseVersion : IComparable<ReleaseVersion>
    {
        private readonly long[] numbers;
        private readonly string[] prerelease;
        public bool IsPrerelease => prerelease.Length > 0;

        private ReleaseVersion(long[] numbers, string[] prerelease)
        {
            this.numbers = numbers;
            this.prerelease = prerelease;
        }

        public static bool TryParse(string text, out ReleaseVersion version)
        {
            version = null;
            var match = Regex.Match((text ?? "").Trim().TrimStart('v'),
                @"^(?<core>[0-9]+(?:\.[0-9]+){1,3})(?:-(?<pre>[0-9A-Za-z-]+(?:\.[0-9A-Za-z-]+)*))?(?:\+[0-9A-Za-z.-]+)?$");
            if (!match.Success) return false;
            var numbers = new long[4];
            var parts = match.Groups["core"].Value.Split('.');
            for (var i = 0; i < parts.Length; i++)
                if (!long.TryParse(parts[i], out numbers[i])) return false;
            var pre = match.Groups["pre"].Value;
            version = new ReleaseVersion(numbers, pre.Length == 0 ? Array.Empty<string>() : pre.Split('.'));
            return true;
        }

        public int CompareTo(ReleaseVersion other)
        {
            for (var i = 0; i < numbers.Length; i++)
            {
                var comparison = numbers[i].CompareTo(other.numbers[i]);
                if (comparison != 0) return comparison;
            }
            if (!IsPrerelease || !other.IsPrerelease)
                return other.IsPrerelease.CompareTo(IsPrerelease);
            for (var i = 0; i < Math.Min(prerelease.Length, other.prerelease.Length); i++)
            {
                var leftNumeric = long.TryParse(prerelease[i], out var left);
                var rightNumeric = long.TryParse(other.prerelease[i], out var right);
                var comparison = leftNumeric && rightNumeric ? left.CompareTo(right)
                    : leftNumeric != rightNumeric ? (leftNumeric ? -1 : 1)
                    : string.CompareOrdinal(prerelease[i], other.prerelease[i]);
                if (comparison != 0) return comparison;
            }
            return prerelease.Length.CompareTo(other.prerelease.Length);
        }
    }

    internal sealed class UpdateRelease
    {
        public string Tag;
        public string Version => Tag.TrimStart('v');
        public string ReleaseUrl => "https://github.com/Tuchan/Bonkipelago/releases/tag/" + Uri.EscapeDataString(Tag);
        public ReleaseVersion ParsedVersion;
        public bool IsBeta;
        public string DownloadUrl;
        public bool IsZip;
    }

    internal static class ReleaseUpdates
    {
        public static UpdateRelease Select(IEnumerable<JObject> releases, string installedVersion,
            bool includeBetas, string zipName)
        {
            if (!ReleaseVersion.TryParse(installedVersion, out var installed)) return null;
            var loader = zipName == "Bonkipelago-BepInEx.zip" ? "BepInEx" : "MelonLoader";
            UpdateRelease best = null;
            foreach (var release in releases)
            {
                var tag = release["tag_name"]?.ToString();
                if (release.Value<bool?>("draft") == true || !ReleaseVersion.TryParse(tag, out var version)) continue;
                var beta = release.Value<bool?>("prerelease") == true || version.IsPrerelease;
                if ((!includeBetas && beta) || version.CompareTo(installed) <= 0) continue;
                var normalized = tag.TrimStart('v');
                var assets = release["assets"] as JArray;
                if (assets == null) continue;
                var dllName = $"Bonkipelago-{loader}-{normalized}.dll";
                var asset = assets.OfType<JObject>().FirstOrDefault(a =>
                    a.Value<string>("name") == dllName &&
                    Uri.TryCreate(a.Value<string>("browser_download_url"), UriKind.Absolute, out var uri) && uri.Scheme == "https");
                if (asset == null) continue;
                var url = asset.Value<string>("browser_download_url");
                var comparison = best == null ? 1 : version.CompareTo(best.ParsedVersion);
                if (comparison < 0 || (comparison == 0 && (!best.IsBeta || beta))) continue;
                best = new UpdateRelease { Tag = tag, ParsedVersion = version, IsBeta = beta,
                    DownloadUrl = url, IsZip = false };
            }
            return best;
        }
    }
}