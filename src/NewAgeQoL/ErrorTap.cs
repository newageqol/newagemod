using System;
using System.Text;
using System.Threading;
using UnityEngine;

namespace NewAgeQoL
{
    internal static class ErrorTap
    {
        private static readonly System.Collections.Generic.List<string> Ours = new System.Collections.Generic.List<string> { "NewAgeQoL.", "NewAge2D." };
        private static int _busy;

        internal static void Watch(string prefix)
        {
            if (string.IsNullOrEmpty(prefix)) return;
            lock (Ours) if (!Ours.Contains(prefix)) Ours.Add(prefix);
        }

        internal static void Hook()
        {
            Application.logMessageReceivedThreaded -= Heard;
            Application.logMessageReceivedThreaded += Heard;
        }

        internal static void Unhook()
        {
            Application.logMessageReceivedThreaded -= Heard;
        }

        private static void Heard(string text, string stack, LogType type)
        {
            if (type != LogType.Exception && type != LogType.Error && type != LogType.Assert) return;
            if (string.IsNullOrEmpty(stack) || !Mine(stack)) return;
            if (Interlocked.Exchange(ref _busy, 1) == 1) return;
            try
            {
                Plugin.Fault("[unhandled] " + (text ?? "").Trim() + " | " + Short(stack), "unhandled", Spot(stack));
            }
            catch { }
            finally { Interlocked.Exchange(ref _busy, 0); }
        }

        private static bool Mine(string stack)
        {
            lock (Ours)
                foreach (string one in Ours)
                    if (stack.IndexOf(one, StringComparison.Ordinal) >= 0) return true;
            return false;
        }

        private static int Spot(string stack)
        {
            int at = -1;
            lock (Ours)
            {
                foreach (string one in Ours)
                {
                    int i = stack.IndexOf(one, StringComparison.Ordinal);
                    if (i >= 0 && (at < 0 || i < at)) at = i;
                }
            }
            if (at < 0) return 0;
            int end = stack.IndexOf('\n', at);
            string line = end < 0 ? stack.Substring(at) : stack.Substring(at, end - at);
            return line.GetHashCode() & 0x7fffffff;
        }

        private static string Short(string stack)
        {
            var sb = new StringBuilder();
            int lines = 0;
            foreach (string raw in stack.Split('\n'))
            {
                string line = raw.Trim();
                if (line.Length == 0) continue;
                if (sb.Length > 0) sb.Append(" < ");
                sb.Append(line.Length > 160 ? line.Substring(0, 160) : line);
                if (++lines >= 8) break;
            }
            return sb.ToString();
        }
    }
}
