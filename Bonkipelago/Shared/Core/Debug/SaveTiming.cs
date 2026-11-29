using System;
using System.Diagnostics;
using System.Globalization;

namespace Bonkipelago
{
    internal static class SaveTiming
    {
        [ThreadStatic] internal static Stats Current;
        [ThreadStatic] static string _reason;

        internal sealed class Stats
        {
            internal Stats Previous;
            internal string Reason;
            internal long Started, FirstTemp, TempTicks, EncryptTicks, EncryptInTempTicks, Characters;
            internal int TempCalls, TempDepth;
        }

        internal readonly struct ReasonScope : IDisposable
        {
            readonly string _previous;
            internal readonly long Started;
            internal ReasonScope(string reason)
            {
                _previous = _reason;
                _reason = string.IsNullOrEmpty(_reason) ? reason : _reason + " -> " + reason;
                Started = Stopwatch.GetTimestamp();
            }
            public void Dispose()
            {
                _reason = _previous;
            }
        }

        internal static ReasonScope WithReason(string reason)
        {
            if (!BonkipelagoSettings.DebugLoggingEnabled)
                return default;
            return new ReasonScope(reason);
        }

        internal static Stats Begin()
        {
            var stats = new Stats { Previous = Current, Reason = _reason ?? "other/native", Started = Stopwatch.GetTimestamp() };
            Current = stats;
            return stats;
        }

        internal static void End(Stats stats, Exception error)
        {
            if (stats == null) return;
            var finished = Stopwatch.GetTimestamp();
            Current = stats.Previous;
            var before = stats.FirstTemp == 0 ? "not observed" : Ms(stats.FirstTemp - stats.Started);
            Log.Warning("[Performance] SaveStats took " + Ms(finished - stats.Started)
                + "; reason=" + stats.Reason
                + "; beforeSaveTemp=" + before
                + "; SaveTemp=" + Ms(stats.TempTicks)
                + "; encryption=" + Ms(stats.EncryptTicks)
                + "; SaveTempOther=" + Ms(Math.Max(0, stats.TempTicks - stats.EncryptInTempTicks))
                + "; tempCalls=" + stats.TempCalls
                + "; jsonChars=" + stats.Characters
                + (error == null ? "" : "; error=" + error.GetType().Name));
        }

        static string Ms(long ticks)
        {
            return (ticks * 1000.0 / Stopwatch.Frequency).ToString("F1", CultureInfo.InvariantCulture) + " ms";
        }
    }
}