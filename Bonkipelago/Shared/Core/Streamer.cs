using System;
using System.Diagnostics;
using System.Linq;

namespace Bonkipelago
{
    internal static class Streamer
    {
        private static bool _reminderPending;

        private static readonly string[] StreamingProcessNames =
        {
            "obs",
            "obs32",
            "obs64",
            "OBS",
            "Streamlabs OBS",
            "Streamlabs Desktop",
            "XSplit.Core",
            "XSplitBroadcaster",
            "TwitchStudio",
            "Twitch Studio",
            "Streamer.bot"
        };


        private static readonly string[] StreamingKeywords =
        {
            "obs",
            "streamlabs",
            "xsplit",
            "streamer.bot"
        };

        public static bool IsDetectedStreamer()
        {
            foreach (var name in StreamingProcessNames)
            {
                if (Process.GetProcessesByName(name).Length > 0)
                    return true;
            }

            try
            {
                foreach (var process in Process.GetProcesses())
                {
                    using (process)
                    {
                        var processName = process.ProcessName;
                        if (string.IsNullOrEmpty(processName))
                            continue;

                        var lower = processName.ToLowerInvariant();
                        if (StreamingKeywords.Any(keyword => lower.Contains(keyword)))
                            return true;
                    }
                }
            }
            catch (Exception e)
            {
                Log.Warning($"Failed to scan processes for streaming software: {e.Message}");
            }

            return false;
        }

        public static void ApplyAutoStreamerMode()
        {
            if (!IsDetectedStreamer() || BonkipelagoSettings.StreamerModeEnabled)
                return;

            BonkipelagoSettings.SetStreamerModeEnabled(true, true);
            UI.ArchipelagoWindow.RefreshStreamerFieldPrivacy();
            _reminderPending = true;
            Log.Msg("Streaming software detected, streamer mode enabled.");
        }

        public static void ShowAutoStreamerModeReminder()
        {
            if (!_reminderPending) return;

            _reminderPending = false;
            Utils.ShowDynamicWindow("Streamer Mode Enabled", "Streaming software was detected, so Streamer Mode was automatically enabled. You can turn it off in settings.");
        }
    }
}