using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace NewAgeQoL
{
    internal static partial class Hotkeys
    {
        internal sealed class Act
        {
            internal string Key;
            internal string Group;
            internal string Title;
            internal string Fallback;
            internal Action Do;
        }

        private const char PairSplit = '|';
        private const char NameSplit = '~';

        private static readonly Dictionary<string, string> Bound = new Dictionary<string, string>();
        private static readonly Dictionary<string, string> Learned = new Dictionary<string, string>();
        private static bool _read;
        private static bool _knownRead;

        private static void Read()
        {
            if (_read) return;
            _read = true;
            Bound.Clear();
            string mine = Options.Hotkeys != null ? Options.Hotkeys.Value : "";
            string all = Options.HotkeysAll != null ? Options.HotkeysAll.Value : "";
            bool moved = false;
            var done = Options.HotkeysDone;
            if (done != null && !done.Value)
            {
                done.Value = true;
                string seeded = Options.HotkeySeededOwn != null ? Options.HotkeySeededOwn.Value : "";
                if (!string.IsNullOrEmpty(seeded) && Options.HotkeySeeded != null && string.IsNullOrEmpty(Options.HotkeySeeded.Value))
                {
                    Options.HotkeySeeded.Value = seeded;
                    Journal.Trace("[hotkeys] default key marks moved to the shared file");
                }
                if (Options.HotkeysAll != null && string.IsNullOrEmpty(all) && !string.IsNullOrEmpty(mine))
                {
                    all = OnlyCommon(mine);
                    if (!string.IsNullOrEmpty(all))
                    {
                        Options.HotkeysAll.Value = all;
                        moved = true;
                        Journal.Trace("[hotkeys] account-wide keys taken from this character");
                    }
                }
            }
            all = Unstash(all);
            string common = OnlyCommon(all);
            if (common != all)
            {
                Stash(all);
                if (Options.HotkeysAll != null) Options.HotkeysAll.Value = common;
                all = common;
                moved = true;
            }
            Fill(all, false);
            Fill(mine, true);
            bool tidy = moved;
            if (Adopt()) tidy = true;
            foreach (string key in Gone) if (Bound.Remove(key)) tidy = true;
            bool fresh = Seed(!string.IsNullOrEmpty(mine) || !string.IsNullOrEmpty(all));
            if (fresh || tidy) Save();
            Untangle();
        }

        private static string Unstash(string all)
        {
            var old = Options.HotkeyOld;
            if (old == null || string.IsNullOrEmpty(old.Value)) return all;
            var keep = new StringBuilder();
            var back = new StringBuilder(all ?? "");
            int moved = 0;
            foreach (string part in old.Value.Split(PairSplit))
            {
                if (string.IsNullOrEmpty(part)) continue;
                int at = part.IndexOf('=');
                if (at <= 0) continue;
                string key = part.Substring(0, at);
                if (Skilly(key))
                {
                    if (keep.Length > 0) keep.Append(PairSplit);
                    keep.Append(part);
                    continue;
                }
                moved++;
                if (Has(back.ToString(), key)) continue;
                if (back.Length > 0) back.Append(PairSplit);
                back.Append(part);
            }
            if (moved == 0) return all;
            old.Value = keep.ToString();
            if (Options.HotkeysAll != null) Options.HotkeysAll.Value = back.ToString();
            Journal.Trace("[hotkeys] dodge keys returned to the account list: " + moved);
            return back.ToString();
        }

        private static bool Has(string saved, string key)
        {
            if (string.IsNullOrEmpty(saved)) return false;
            foreach (string part in saved.Split(PairSplit))
            {
                int at = part.IndexOf('=');
                if (at > 0 && part.Substring(0, at) == key) return true;
            }
            return false;
        }

        private static void Stash(string all)
        {
            var old = Options.HotkeyOld;
            if (old == null) return;
            var order = new List<string>();
            var map = new Dictionary<string, string>();
            foreach (string part in (old.Value ?? "").Split(PairSplit))
            {
                if (string.IsNullOrEmpty(part)) continue;
                int at = part.IndexOf('=');
                if (at <= 0) continue;
                string key = part.Substring(0, at);
                if (map.ContainsKey(key)) continue;
                order.Add(key);
                map[key] = part.Substring(at + 1);
            }
            int added = 0;
            foreach (string part in (all ?? "").Split(PairSplit))
            {
                if (string.IsNullOrEmpty(part)) continue;
                int at = part.IndexOf('=');
                if (at <= 0) continue;
                string key = part.Substring(0, at);
                if (!Skilly(key) || map.ContainsKey(key)) continue;
                order.Add(key);
                map[key] = part.Substring(at + 1);
                added++;
            }
            if (added == 0) return;
            var text = new StringBuilder();
            foreach (string key in order)
            {
                if (text.Length > 0) text.Append(PairSplit);
                text.Append(key).Append('=').Append(map[key]);
            }
            old.Value = text.ToString();
            Journal.Trace("[hotkeys] spell keys taken out of the account list: " + added);
        }

        private static bool Adopt()
        {
            var done = Options.HotkeyOldTaken;
            var old = Options.HotkeyOld;
            if (done == null || done.Value || old == null || string.IsNullOrEmpty(old.Value)) return false;
            Known();
            if (Learned.Count == 0) return false;
            int took = 0;
            foreach (string part in old.Value.Split(PairSplit))
            {
                if (string.IsNullOrEmpty(part)) continue;
                int at = part.IndexOf('=');
                if (at <= 0) continue;
                string key = part.Substring(0, at);
                if (!Learned.ContainsKey(key) || Bound.ContainsKey(key)) continue;
                Bound[key] = part.Substring(at + 1);
                took++;
            }
            done.Value = true;
            Journal.Trace("[hotkeys] character got its old spell keys: " + took);
            return took > 0;
        }

        private static void Untangle()
        {
            var clash = new List<string>();
            foreach (var pair in new List<KeyValuePair<string, string>>(Bound))
            {
                if (!Skilly(pair.Key) || string.IsNullOrEmpty(pair.Value)) continue;
                foreach (var other in Bound)
                {
                    if (Skilly(other.Key) || other.Value != pair.Value) continue;
                    if (Shared(pair.Key, other.Key)) continue;
                    clash.Add(pair.Key);
                    break;
                }
            }
            if (clash.Count == 0) return;
            foreach (string key in clash)
            {
                Journal.Trace("[hotkeys] skill " + key + " key " + Bound[key] + " is taken by a shared action, removed");
                Bound.Remove(key);
            }
            Save();
            try { Notice.Show(Lang.F("Снято клавиш у умений и заклинаний: {0}. Эти клавиши заняты общими для аккаунта, назначь им другие", clash.Count), 7f); }
            catch (Exception e) { Journal.Caught("[hotkeys] busy keys notice: " + e.Message); }
        }

        private static void Fill(string saved, bool own)
        {
            if (string.IsNullOrEmpty(saved)) return;
            foreach (string part in saved.Split(PairSplit))
            {
                if (string.IsNullOrEmpty(part)) continue;
                int at = part.IndexOf('=');
                if (at <= 0) continue;
                string key = part.Substring(0, at);
                if (own ? !Owned(key) : Skilly(key)) continue;
                Bound[key] = part.Substring(at + 1);
            }
        }

        private static readonly string[] Gone =
        {
            "fight:hexup", "fight:hexdown", "fight:hexleft", "fight:hexright", "fight:hexgo", "win:tapes",
            "fight:effects", "fight:zones",
        };

        private static readonly string[] Older = { "win:inventory", "win:online", "fight:phase", "fight:strike" };

        private static bool Seed(bool lived)
        {
            var seen = new List<string>();
            string was = Options.HotkeySeeded != null ? Options.HotkeySeeded.Value : "";
            foreach (string part in was.Split(PairSplit))
                if (!string.IsNullOrEmpty(part)) seen.Add(part);
            if (seen.Count == 0 && lived)
                foreach (string key in Older) seen.Add(key);

            bool fresh = false;
            bool grown = false;
            foreach (var act in Fixed())
            {
                if (string.IsNullOrEmpty(act.Fallback) || seen.Contains(act.Key)) continue;
                seen.Add(act.Key);
                grown = true;
                if (Bound.ContainsKey(act.Key)) continue;
                if (Taken(act.Fallback, act.Key, true) != null) continue;
                Bound[act.Key] = act.Fallback;
                fresh = true;
            }
            if (grown && Options.HotkeySeeded != null)
                Options.HotkeySeeded.Value = string.Join(PairSplit.ToString(), seen.ToArray());
            return fresh;
        }

        private static void Save()
        {
            var mine = new StringBuilder();
            var all = new StringBuilder();
            foreach (var pair in Bound)
            {
                if (string.IsNullOrEmpty(pair.Value)) continue;
                var text = Skilly(pair.Key) ? mine : all;
                if (text.Length > 0) text.Append(PairSplit);
                text.Append(pair.Key).Append('=').Append(pair.Value);
            }
            if (Options.Hotkeys != null) Options.Hotkeys.Value = mine.ToString();
            if (Options.HotkeysAll != null) Options.HotkeysAll.Value = all.ToString();
            _parsed = false;
        }

        internal static bool Skilly(string key)
        {
            if (string.IsNullOrEmpty(key)) return false;
            return key.StartsWith("skill:", StringComparison.Ordinal)
                || key.StartsWith("spell:", StringComparison.Ordinal);
        }

        private static bool Owned(string key)
        {
            return Skilly(key) || (!string.IsNullOrEmpty(key) && key.StartsWith("trick:", StringComparison.Ordinal));
        }

        internal static string OnlyCommon(string saved)
        {
            if (string.IsNullOrEmpty(saved)) return saved;
            var text = new StringBuilder();
            foreach (string part in saved.Split(PairSplit))
            {
                if (string.IsNullOrEmpty(part)) continue;
                int at = part.IndexOf('=');
                if (at <= 0 || Skilly(part.Substring(0, at))) continue;
                if (text.Length > 0) text.Append(PairSplit);
                text.Append(part);
            }
            return text.ToString();
        }

        internal static void Forget()
        {
            Stop();
            Bound.Clear();
            Learned.Clear();
            Live.Clear();
            _read = false;
            _knownRead = false;
            _parsed = false;
            _listAt = 0f;
            _heard = 0;
            _tries = 0;
        }

        internal static KeyCode KeyFor(string key) => KeyOf(Of(key));

        internal static string Of(string key)
        {
            Read();
            return Bound.TryGetValue(key, out var value) ? value : "";
        }

        internal static void Set(string key, string binding)
        {
            Read();
            if (string.IsNullOrEmpty(binding)) Bound.Remove(key);
            else Bound[key] = binding;
            Save();
        }

        internal static string Taken(string binding, string except)
        {
            return Taken(binding, except, false);
        }

        private static bool Flask(string key)
        {
            return !string.IsNullOrEmpty(key) && key.StartsWith("flask:", StringComparison.Ordinal);
        }

        private static bool World(string key)
        {
            return !string.IsNullOrEmpty(key) && key.StartsWith("world:", StringComparison.Ordinal);
        }

        private static bool Shared(string one, string two)
        {
            return (Fighty(one) && (Flask(two) || World(two))) || (Fighty(two) && (Flask(one) || World(one)));
        }

        internal static bool Fighty(string key)
        {
            if (string.IsNullOrEmpty(key)) return false;
            return key.StartsWith("fight:", StringComparison.Ordinal)
                || key.StartsWith("trick:", StringComparison.Ordinal)
                || key.StartsWith("spell:", StringComparison.Ordinal)
                || key.StartsWith("skill:", StringComparison.Ordinal);
        }

        private static string Taken(string binding, string except, bool sameSide)
        {
            if (string.IsNullOrEmpty(binding)) return null;
            Read();
            var acts = All();
            foreach (var pair in Bound)
            {
                if (pair.Key == except || pair.Value != binding) continue;
                if (sameSide && Shared(except, pair.Key)) continue;
                foreach (var act in acts)
                    if (act.Key == pair.Key) return act.Title;
                if (Skilly(pair.Key)) continue;
                return pair.Key;
            }
            return null;
        }

        private static void Revive(string key)
        {
            Read();
            string binding;
            if (!Bound.TryGetValue(key, out binding) || string.IsNullOrEmpty(binding)) return;
            string busy = Taken(binding, key, true);
            if (busy == null) return;
            Bound.Remove(key);
            Save();
            Journal.Trace("[hotkeys] " + key + " is back, its old key " + binding + " now belongs to " + busy + ", removed");
        }

        internal static string Tail(string key)
        {
            string binding = Of(key);
            if (string.IsNullOrEmpty(binding)) return "";
            return " (" + Text(binding) + ")";
        }

        internal static string Text(string binding)
        {
            var key = KeyOf(binding);
            return key == KeyCode.None ? "—" : Name(key);
        }

        private static string Name(KeyCode key)
        {
            string text = key.ToString();
            if (text.StartsWith("Alpha", StringComparison.Ordinal)) return text.Substring(5);
            if (text.StartsWith("Keypad", StringComparison.Ordinal)) return "Num " + text.Substring(6);
            switch (key)
            {
                case KeyCode.LeftControl: return "Ctrl";
                case KeyCode.RightControl: return Lang.T("Ctrl (правый)");
                case KeyCode.LeftShift: return "Shift";
                case KeyCode.RightShift: return Lang.T("Shift (правый)");
                case KeyCode.LeftAlt: return "Alt";
                case KeyCode.RightAlt: return Lang.T("Alt (правый)");
                case KeyCode.Space: return Lang.T("Пробел");
                case KeyCode.Return: return "Enter";
                default: return text;
            }
        }

        private static KeyCode KeyOf(string binding)
        {
            if (string.IsNullOrEmpty(binding)) return KeyCode.None;
            KeyCode key;
            return Enum.TryParse(binding, true, out key) ? key : KeyCode.None;
        }

        private static readonly List<KeyValuePair<KeyCode, Act>> Live = new List<KeyValuePair<KeyCode, Act>>();
        private static bool _parsed;
        private static float _listAt;

        private static KeyCode[] _keys;

        private static string _capKey;
        private static Text _capText;
        private static Color _capHome;
        private static float _capMsgUntil;
        private static float _hushUntil;

        private static float _muteAt;

        private static float _learnAt;
        private static float _askAt;
        private static bool _boundMastery;
        private static string _seenButtons;
        private static int _heard;
        private static int _tries;
        private const int Dodges = 4;
        private static readonly int[] Schools = { 1, 2, 3 };
        private const int HeardAll = (1 << 5) - 1;
    }
}
