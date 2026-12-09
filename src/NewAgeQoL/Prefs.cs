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

        private static readonly HashSet<string> Skip = new HashSet<string>(StringComparer.Ordinal)
        {
            "Mod/Enabled", "Interface/LanguageAsked", "Hotkeys/SharedReady", "Hotkeys/SkillKeysTaken", "Artifacts/ManikinWorn",
        };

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
                string data = Snapshot();
                if (data.Length == 0) return;
                string mark = Mark(data);
                if (mark == (_last.Value ?? "")) return;
                Plugin.Instance.StartCoroutine(Send(url, box, Chars.Who, data, mark));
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

        private static string Snapshot()
        {
            var all = new SortedDictionary<string, string>(StringComparer.Ordinal);
            Take(all, Plugin.Instance.Config);
            if (Chars.Current != null) Take(all, Chars.Current);
            var text = new StringBuilder();
            foreach (var pair in all) text.Append(pair.Key).Append('=').Append(pair.Value).Append('\n');
            return text.ToString();
        }

        private static void Take(SortedDictionary<string, string> all, ConfigFile file)
        {
            foreach (var pair in file)
            {
                if (all.Count >= Most) return;
                var def = pair.Key;
                if (!Plain(def.Section) || !Plain(def.Key)) continue;
                string key = def.Section + "/" + def.Key;
                if (Skip.Contains(key) || Chars.Marked(def.Section, def.Key)) continue;
                object value = pair.Value != null ? pair.Value.BoxedValue : null;
                if (value is bool on) all[key] = on ? "on" : "off";
                else if (value is float f && !float.IsNaN(f) && !float.IsInfinity(f) && Math.Abs(f) < 1000000f)
                    all[key] = f.ToString("0.##", CultureInfo.InvariantCulture);
            }
        }

        private static bool Plain(string name)
        {
            if (string.IsNullOrEmpty(name) || name.Length > 64) return false;
            foreach (char c in name)
                if (!(c >= 'a' && c <= 'z') && !(c >= 'A' && c <= 'Z') && !(c >= '0' && c <= '9') && c != '_') return false;
            return true;
        }

        private static IEnumerator Send(string url, string box, int who, string data, string mark)
        {
            var form = new WWWForm();
            form.AddField("box", box);
            form.AddField("v", Mail.Version);
            form.AddField("id", who.ToString(CultureInfo.InvariantCulture));
            form.AddField("data", data);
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
