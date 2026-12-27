using Archipelago.MultiClient.Net.Enums;
using System.Text;

namespace Bonkipelago
{
    public enum LogColorPreset { Archipelago, Bonkipelago, Custom }
    public enum LogColorRole { Progression, Useful, Filler, Trap, Self, Other, Location, Text }

    internal sealed class LogPalette
    {
        internal static readonly LogPalette Archipelago = new(new()
        {
            [LogColorRole.Progression] = "#AF99EF",
            [LogColorRole.Useful] = "#6D8BE8",
            [LogColorRole.Filler] = "#00EEEE",
            [LogColorRole.Trap] = "#FA8072",
            [LogColorRole.Self] = "#EE00EE",
            [LogColorRole.Other] = "#FAFAD2",
            [LogColorRole.Location] = "#00FF7F",
            [LogColorRole.Text] = "#888888"
        });

        internal static readonly LogPalette Classic = new(new()
        {
            [LogColorRole.Progression] = "#00BFFF",
            [LogColorRole.Useful] = "#00BFFF",
            [LogColorRole.Filler] = "#00BFFF",
            [LogColorRole.Trap] = "#00BFFF",
            [LogColorRole.Self] = "#FFD700",
            [LogColorRole.Other] = "#FFD700",
            [LogColorRole.Location] = "#888888",
            [LogColorRole.Text] = "#888888"
        });

        readonly Dictionary<LogColorRole, string> _colors;

        private LogPalette(Dictionary<LogColorRole, string> colors) => _colors = colors;

        internal string this[LogColorRole role] => _colors[role];

        internal Dictionary<LogColorRole, string> Copy() => new(_colors);

        internal static LogPalette Custom(Dictionary<LogColorRole, string> colors)
        {
            var result = Archipelago.Copy();
            if (colors != null)
                foreach (var (role, value) in colors)
                    if (result.ContainsKey(role) && Normalize(value) is string hex)
                        result[role] = hex;
            return new LogPalette(result);
        }

        internal static string Normalize(string input)
        {
            var hex = input?.Trim();
            if (hex == null) return null;
            if (hex.StartsWith('#')) hex = hex.Substring(1);
            return hex.Length == 6 && hex.All(Uri.IsHexDigit) ? "#" + hex.ToUpperInvariant() : null;
        }

        internal static LogPalette Select(LogColorPreset preset, LogPalette custom) => preset switch
        {
            LogColorPreset.Bonkipelago => Classic,
            LogColorPreset.Custom => custom,
            _ => Archipelago
        };

        internal static LogColorRole ItemRole(ItemFlags flags)
        {
            if ((flags & ItemFlags.Advancement) != 0) return LogColorRole.Progression;
            if ((flags & ItemFlags.NeverExclude) != 0) return LogColorRole.Useful;
            if ((flags & ItemFlags.Trap) != 0) return LogColorRole.Trap;
            return LogColorRole.Filler;
        }
    }

    internal sealed class LogLine
    {
        readonly (LogColorRole Role, string Text)[] _parts;
        LogPalette _palette;
        string _rendered;

        internal LogLine(params (LogColorRole, string)[] parts) => _parts = parts;

        internal static LogLine Send(string sender, LogColorRole from, string item, ItemFlags flags,
            string receiver, LogColorRole to, string location) =>
            new((from, sender), (LogColorRole.Text, " sent "), (LogPalette.ItemRole(flags), item),
                (LogColorRole.Text, " to "), (to, receiver), (LogColorRole.Text, " ("),
                (LogColorRole.Location, location), (LogColorRole.Text, ")"));

        internal string Render(LogPalette palette)
        {
            if (_palette == palette) return _rendered;
            var text = new StringBuilder();
            foreach (var (role, value) in _parts)
            {
                if (role == LogColorRole.Text)
                    text.Append(value);
                else
                    text.Append("<color=").Append(palette[role]).Append('>').Append(value).Append("</color>");
            }
            _rendered = $"<color={palette[LogColorRole.Text]}>{text}</color>";
            _palette = palette;
            return _rendered;
        }
    }
}
