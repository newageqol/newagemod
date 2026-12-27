using System;
using System.Globalization;
using System.IO;
using BepInEx;
using BepInEx.Logging;
using NewAgeShared;

namespace NewAgeQoL
{
    internal static class DiskJournal
    {
        private const long Limit = 10000000;
        private const string TwoD = "New Age 2D";

        private static Tape _tape;
        private static Tap _tap;

        internal static string Folder => Path.Combine(Paths.CachePath, "NewAgeQoL");

        private static string Current => Path.Combine(Folder, "qol.log");

        private static string Previous => Path.Combine(Folder, "qol.old.log");

        internal static void Attach(ManualLogSource source)
        {
            if (_tape != null) return;
            try
            {
                string first = "===== start " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture) + ", mod version " + Plugin.Version + " =====";
                _tape = new Tape(Current, Previous, Limit, first, why => source.LogWarning("[journal] " + why));
                source.LogEvent += OnLog;
                _tap = new Tap();
                Logger.Listeners.Add(_tap);
            }
            catch (Exception e) { source.LogWarning("disk log did not open: " + e.Message); }
        }

        internal static void Detach(ManualLogSource source)
        {
            source.LogEvent -= OnLog;
            if (_tap != null) Logger.Listeners.Remove(_tap);
            _tap = null;
            _tape?.Dispose();
            _tape = null;
        }

        internal static void Nudge() => _tape?.Nudge();

        internal static void Flush() => _tape?.Flush();

        private static void OnLog(object sender, LogEventArgs e) => _tape?.Add(e.Level, Text(e));

        private static string Text(LogEventArgs e) => e.Data as string ?? e.Data?.ToString();

        private sealed class Tap : ILogListener
        {
            public void LogEvent(object sender, LogEventArgs e)
            {
                if (e.Source?.SourceName != TwoD) return;
                if ((e.Level & LogLevel.Error) != 0) Health.Heard("NewAge2D", e.Data as string);
                if (Tape.Important(e.Level)) _tape?.Add(e.Level, "[2D] " + Text(e));
            }

            public void Dispose() { }
        }
    }
}
