using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using BepInEx.Logging;

namespace NewAgeQoL
{
    internal static class Journal
    {
        internal static ManualLogSource Log;
        internal static Action<string, string, int> Counted;

        private sealed class Site
        {
            internal DateTime At;
            internal int Hushed;
            internal int Told;
            internal string Last;
        }

        private const int TellPerGap = 10;

        private static readonly Dictionary<(string, int, int), Site> Sites =
            new Dictionary<(string, int, int), Site>();

        private static string Tag(string text)
        {
            if (string.IsNullOrEmpty(text) || text[0] != '[') return "";
            int end = text.IndexOf(']');
            return end > 0 ? text.Substring(0, end + 1) : "";
        }

        private static int Mark(string text)
        {
            if (string.IsNullOrEmpty(text) || text[0] != '[') return 0;
            int mark = 17;
            foreach (char letter in text)
            {
                mark = unchecked(mark * 31 + letter);
                if (letter == ']') return mark;
            }
            return 0;
        }

        private static bool Allow(string text, string who, int line, double gap, out int hushed, int tell = TellPerGap)
        {
            hushed = 0;
            var key = (who, line, Mark(text));
            var now = DateTime.UtcNow;
            lock (Sites)
            {
                Site site;
                if (!Sites.TryGetValue(key, out site)) { Sites[key] = new Site { At = now, Told = 1, Last = text }; return true; }
                if ((now - site.At).TotalSeconds < gap)
                {
                    if (site.Told >= tell || text == site.Last) { site.Hushed++; return false; }
                    site.Told++;
                    site.Last = text;
                    return true;
                }
                hushed = site.Hushed;
                site.Hushed = 0;
                site.At = now;
                site.Told = 1;
                site.Last = text;
                return true;
            }
        }

        private static string Again(int hushed)
        {
            return hushed > 0 ? " (and " + hushed + " more like it)" : "";
        }

        internal static void Trace(string text,
            [CallerMemberName] string who = null,
            [CallerLineNumber] int line = 0)
        {
            if (Options.Verbose == null || !Options.Verbose.Value || Log == null) return;
            int hushed;
            if (!Allow(text, who, line, 2d, out hushed)) return;
            Log.LogDebug(text + Again(hushed));
        }

        internal static void Seldom(string text,
            [CallerMemberName] string who = null,
            [CallerLineNumber] int line = 0)
        {
            if (Options.Verbose == null || !Options.Verbose.Value || Log == null) return;
            int hushed;
            if (!Allow(text, who, line, 600d, out hushed, 1)) return;
            Log.LogDebug(text + Again(hushed));
        }

        private static readonly Dictionary<(string, int), HashSet<string>> Heard =
            new Dictionary<(string, int), HashSet<string>>();
        private static DateTime _heardAt = DateTime.UtcNow;

        internal static void Fresh(string text,
            [CallerMemberName] string who = null,
            [CallerLineNumber] int line = 0)
        {
            if (Options.Verbose == null || !Options.Verbose.Value || Log == null) return;
            lock (Heard)
            {
                var now = DateTime.UtcNow;
                if ((now - _heardAt).TotalMinutes >= 30d) { Heard.Clear(); _heardAt = now; }
                var key = (who, line);
                HashSet<string> seen;
                if (!Heard.TryGetValue(key, out seen)) Heard[key] = seen = new HashSet<string>();
                if (seen.Count >= 300 || !seen.Add(text)) return;
            }
            Log.LogDebug(text);
        }

        internal static void Slip(string where, Exception e,
            [CallerMemberName] string who = null,
            [CallerLineNumber] int line = 0)
        {
            if (Log == null || e == null) return;
            string text = where + " skipped after " + e.GetType().Name + ": " + e.Message;
            int hushed;
            if (!Allow(text, who, line, 600d, out hushed, 3)) return;
            Log.LogDebug(text + " @" + who + ":" + line + Again(hushed));
        }

        internal static void Warn(string text,
            [CallerMemberName] string who = null,
            [CallerLineNumber] int line = 0)
        {
            if (Log == null) return;
            Counted?.Invoke(text, Tag(text) + who, line);
            int hushed;
            if (!Allow(text, who, line, 60d, out hushed)) return;
            Log.LogWarning(text + " @" + who + ":" + line + Again(hushed));
        }

        internal static void Caught(string text,
            [CallerMemberName] string who = null,
            [CallerLineNumber] int line = 0)
        {
            if (Log == null) return;
            Counted?.Invoke(text, Tag(text) + who, line);
            int hushed;
            if (!Allow(text, who, line, 60d, out hushed)) return;
            Log.LogWarning(text + " @" + who + ":" + line + Again(hushed));
        }

        internal static void Fault(string text,
            [CallerMemberName] string who = null,
            [CallerLineNumber] int line = 0)
        {
            if (Log == null) return;
            Counted?.Invoke(text, Tag(text) + who, line);
            int hushed;
            if (!Allow(text, who, line, 60d, out hushed)) return;
            Log.LogError(text + Again(hushed));
        }
    }
}
