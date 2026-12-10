using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using BepInEx.Configuration;
using UnityEngine;
using UnityEngine.Networking;

namespace NewAgeQoL
{
    internal static class Prefs
    {
        private const int Most = 400;

        private static readonly List<KeyValuePair<string, Func<ConfigEntryBase>>> Extra = new List<KeyValuePair<string, Func<ConfigEntryBase>>>
        {
            new KeyValuePair<string, Func<ConfigEntryBase>>("Пить банку жизни после боя", () => Plugin.CfgVitalAfterFight[0]),
            new KeyValuePair<string, Func<ConfigEntryBase>>("Пить банку маны после боя", () => Plugin.CfgVitalAfterFight[1]),
            new KeyValuePair<string, Func<ConfigEntryBase>>("Пить банку энергии после боя", () => Plugin.CfgVitalAfterFight[2]),
            new KeyValuePair<string, Func<ConfigEntryBase>>("Пополнять заряды после боя", () => Plugin.CfgChargesAfterFight),
            new KeyValuePair<string, Func<ConfigEntryBase>>("«Кто в игре»: по кланам", () => Plugin.CfgOnlineByClan),
        };

        private static readonly List<string> Sections = new List<string>();

        internal static void Also(string title, Func<ConfigEntryBase> entry)
        {
            if (!string.IsNullOrEmpty(title) && entry != null) Extra.Add(new KeyValuePair<string, Func<ConfigEntryBase>>(title, entry));
        }

        internal static void AlsoSection(string section)
        {
            if (!string.IsNullOrEmpty(section) && !Sections.Contains(section)) Sections.Add(section);
        }

        private static ConfigEntry<string> _last;
        private static bool _done;
        private static float _at = -1f;

        internal static void Tick()
        {
            if (_done) return;
            try
            {
                if (Plugin.CfgSharePrefs == null || !Plugin.CfgSharePrefs.Value) return;
                if (Plugin.Instance == null || Chars.Who <= 0 || !SideButtons.InWorld()) return;
                if (_at < 0f) _at = Time.unscaledTime + 20f;
                if (Time.unscaledTime < _at) return;
                _done = true;
                if (_last == null)
                    _last = Plugin.Instance.Config.Bind("Report", "PrefsSent", "",
                        "Отпечаток настроек мода, которые в последний раз ушли разработчику. Заполняется сам.");
                string url = Mail.Where("/prefs");
                string box = Mail.Box;
                if (url.Length == 0 || box.Length == 0) return;
                var names = new SortedDictionary<string, string>(StringComparer.Ordinal);
                string data = Snapshot(names);
                if (data.Length == 0) return;
                string named = Lines(names);
                string mark = Mark(data + "\n" + named);
                if (mark == (_last.Value ?? "")) return;
                Plugin.Instance.StartCoroutine(Send(url, box, Chars.Who, data, named, mark));
            }
            catch (Exception e) { Plugin.Caught("[prefs] " + e.Message); }
        }

        private static string Mark(string data)
        {
            using (var sha = System.Security.Cryptography.SHA1.Create())
            {
                var hash = sha.ComputeHash(Encoding.UTF8.GetBytes(data));
                var text = new StringBuilder(hash.Length * 2);
                foreach (byte b in hash) text.Append(b.ToString("x2"));
                return text.ToString();
            }
        }

        private static string Snapshot(SortedDictionary<string, string> names)
        {
            var all = new SortedDictionary<string, string>(StringComparer.Ordinal);
            foreach (var pair in Settings.Shared()) Put(all, names, pair.Key, pair.Value);
            foreach (var pair in Extra)
            {
                ConfigEntryBase entry = null;
                try { entry = pair.Value(); }
                catch { entry = null; }
                Put(all, names, pair.Key, entry);
            }
            if (Chars.Current != null)
                foreach (var pair in Chars.Current)
                    if (pair.Value != null && Sections.Contains(pair.Key.Section)) Put(all, names, Title(pair.Value), pair.Value);
            return Lines(all);
        }

        private static string Lines(SortedDictionary<string, string> map)
        {
            var text = new StringBuilder();
            foreach (var pair in map) text.Append(pair.Key).Append('=').Append(pair.Value).Append('\n');
            return text.ToString();
        }

        private static string Title(ConfigEntryBase entry)
        {
            string text = entry.Description != null ? entry.Description.Description ?? "" : "";
            int end = text.IndexOfAny(new[] { '.', '\n' });
            if (end > 0) text = text.Substring(0, end);
            text = text.Trim();
            return text.Length > 90 ? text.Substring(0, 90).TrimEnd() + "…" : text;
        }

        private static void Put(SortedDictionary<string, string> all, SortedDictionary<string, string> names, string title, ConfigEntryBase entry)
        {
            if (entry == null || all.Count >= Most) return;
            var def = entry.Definition;
            if (!Plain(def.Section) || !Plain(def.Key) || Chars.Marked(def.Section, def.Key)) return;
            string key = def.Section + "/" + def.Key;
            if (all.ContainsKey(key)) return;
            object value = entry.BoxedValue;
            string text = null;
            if (value is bool on) text = on ? "on" : "off";
            else if (value is int n && Math.Abs(n) < 10000000) text = n.ToString(CultureInfo.InvariantCulture);
            else if (value is float f && !float.IsNaN(f) && !float.IsInfinity(f) && Math.Abs(f) < 1000000f)
                text = f.ToString("0.##", CultureInfo.InvariantCulture);
            if (text == null) return;
            all[key] = text;
            string label = (title ?? "").Replace('\n', ' ').Replace('\r', ' ').Replace('=', '-').Trim();
            if (label.Length > 120) label = label.Substring(0, 120);
            if (label.Length > 0) names[key] = label;
        }

        private static bool Plain(string name)
        {
            if (string.IsNullOrEmpty(name) || name.Length > 64) return false;
            foreach (char c in name)
                if (!(c >= 'a' && c <= 'z') && !(c >= 'A' && c <= 'Z') && !(c >= '0' && c <= '9') && c != '_') return false;
            return true;
        }

        private static IEnumerator Send(string url, string box, int who, string data, string named, string mark)
        {
            var form = new WWWForm();
            form.AddField("box", box);
            form.AddField("v", Mail.Version);
            form.AddField("id", who.ToString(CultureInfo.InvariantCulture));
            form.AddField("data", data);
            form.AddField("names", named);
            var req = UnityWebRequest.Post(url, form);
            req.timeout = 15;
            req.redirectLimit = 0;
            req.SetRequestHeader("User-Agent", "NewAgeQoL");
            yield return req.SendWebRequest();
            long code = req.responseCode;
            req.Dispose();
            if (code == 200 && _last != null) _last.Value = mark;
            else Plugin.Trace("[prefs] server answered " + code);
        }
    }
}
