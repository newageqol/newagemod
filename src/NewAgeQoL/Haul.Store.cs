using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;

namespace NewAgeQoL
{
    internal static partial class Haul
    {
        private const float SaveEvery = 15f;
        private static int _owner;
        private static bool _hooked;
        private static bool _dirty;
        private static float _saveAt;

        private static string Folder => Path.Combine(BepInEx.Paths.CachePath, "NewAgeQoL");

        private static string Legacy => Path.Combine(Folder, "haul.txt");

        private static string Store => Path.Combine(Folder, "haul_" + _owner.ToString(CultureInfo.InvariantCulture) + ".txt");

        private static int Owner()
        {
            try
            {
                var info = Controllers.User?.UserInfo;
                return info != null ? info.UserId : 0;
            }
            catch { return 0; }
        }

        private static void Forget()
        {
            Slots.Clear();
            Duels.Clear();
            Met.Clear();
            _fight = null;
            _fightAt = 0;
            LastItems.Clear();
            LastAt = 0;
            _dirty = false;
            Version++;
        }

        private static void Dirty()
        {
            if (_dirty) return;
            _dirty = true;
            _saveAt = Time.unscaledTime + SaveEvery;
        }

        private static void Flush()
        {
            if (_dirty && Time.unscaledTime >= _saveAt) Save();
        }

        internal static void SaveNow()
        {
            if (_dirty && _owner != 0) Save();
        }

        internal static void Reread(int id)
        {
            if (id == 0 || id != _owner) return;
            Forget();
            _owner = 0;
        }

        private static void Load()
        {
            int id = Owner();
            if (id == 0 || id == _owner) return;
            SaveNow();
            Forget();
            _owner = id;
            if (!_hooked) { _hooked = true; Application.quitting += SaveNow; }
            try
            {
                if (!System.IO.File.Exists(Store) && System.IO.File.Exists(Legacy))
                {
                    System.IO.File.Move(Legacy, Store);
                    Plugin.Trace("[haul] old shared stats given to the current character");
                }
                if (!System.IO.File.Exists(Store)) { Dirty(); return; }
                Pair bucket = null;
                foreach (var line in System.IO.File.ReadAllLines(Store, Encoding.UTF8))
                {
                    var c = line.Split('\t');
                    try { bucket = Read(c, bucket); }
                    catch (Exception slip) { Plugin.Slip("[haul]", slip); }
                }
                Trim(SlotOf(DateTime.UtcNow.Ticks));
                Version++;
                Plugin.Trace("[haul] loaded: " + Slots.Count + " slots");
            }
            catch (Exception e) { Plugin.Caught("[haul] load: " + e.Message); }
        }

        private static Pair Read(string[] c, Pair bucket)
        {
            if (c.Length < 2) return bucket;
            switch (c[0])
            {
                case "N":
                    Names[(int)L(c[1])] = c[2];
                    return bucket;
                case "D":
                    Duels.Add(new Duel { At = L(c[1]), Win = c[2] == "1" });
                    return bucket;
                case "B":
                    long slot = L(c[1]);
                    if (slot < 0) return null;
                    Pair one;
                    if (!Slots.TryGetValue(slot, out one)) Slots[slot] = one = new Pair();
                    return one;
            }
            if (bucket == null) return null;
            var sum = bucket.Side(c[1] == "1");
            switch (c[0])
            {
                case "F":
                    sum.Fights = (int)L(c[2]);
                    sum.Wins = (int)L(c[3]);
                    sum.Exp = L(c[4]);
                    sum.Cash = double.Parse(c[5], CultureInfo.InvariantCulture);
                    sum.Kills = L(c[6]);
                    sum.Fell = L(c[7]);
                    sum.Slots = (int)L(c[8]);
                    sum.Played = c.Length > 9 ? L(c[9]) : SlotStart(sum.Slots);
                    break;
                case "I":
                    if (Shard((int)L(c[2]))) break;
                    sum.Item((int)L(c[2]), L(c[3]), (int)L(c[4]), c.Length > 5 ? c[5] : null);
                    break;
                case "M":
                    sum.Monster(c[2], L(c[3]));
                    break;
                case "R":
                    sum.Face(c[2], (int)L(c[3]), (int)L(c[4]), (int)L(c[5]));
                    break;
            }
            return bucket;
        }

        private static long L(string text) => long.Parse(text, CultureInfo.InvariantCulture);

        private static void Save()
        {
            _dirty = false;
            if (_owner == 0) return;
            try
            {
                var ci = CultureInfo.InvariantCulture;
                var text = new StringBuilder();
                text.Append("V\t1\n");
                foreach (var pair in Names) text.Append("N\t").Append(pair.Key.ToString(ci)).Append('\t').Append(Clean(pair.Value)).Append('\n');
                foreach (var one in Duels) text.Append("D\t").Append(one.At.ToString(ci)).Append('\t').Append(one.Win ? "1" : "0").Append('\n');
                foreach (var pair in Slots) Write(text, pair.Key, pair.Value);
                string path = Store;
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                string temp = path + ".tmp";
                System.IO.File.WriteAllText(temp, text.ToString(), new UTF8Encoding(false));
                if (System.IO.File.Exists(path)) System.IO.File.Delete(path);
                System.IO.File.Move(temp, path);
            }
            catch (Exception e) { Plugin.Caught("[haul] save: " + e.Message); }
        }

        private static void Write(StringBuilder text, long slot, Pair pair)
        {
            var ci = CultureInfo.InvariantCulture;
            text.Append("B\t").Append(slot.ToString(ci)).Append('\n');
            for (int side = 0; side < 2; side++)
            {
                var sum = pair.Side(side == 1);
                if (sum.Fights == 0) continue;
                string s = side.ToString(ci);
                text.Append("F\t").Append(s).Append('\t').Append(sum.Fights.ToString(ci)).Append('\t').Append(sum.Wins.ToString(ci))
                    .Append('\t').Append(sum.Exp.ToString(ci)).Append('\t').Append(sum.Cash.ToString("0.##", ci))
                    .Append('\t').Append(sum.Kills.ToString(ci)).Append('\t').Append(sum.Fell.ToString(ci))
                    .Append('\t').Append(sum.Slots.ToString(ci)).Append('\t').Append(sum.Played.ToString(ci)).Append('\n');
                foreach (var one in sum.Items.Values)
                    text.Append("I\t").Append(s).Append('\t').Append(one.Id.ToString(ci)).Append('\t').Append(one.Count.ToString(ci))
                        .Append('\t').Append(one.Rarity.ToString(ci)).Append('\t').Append(Clean(one.Image)).Append('\n');
                foreach (var mob in sum.Mobs)
                    text.Append("M\t").Append(s).Append('\t').Append(Clean(mob.Key)).Append('\t').Append(mob.Value.ToString(ci)).Append('\n');
                foreach (var one in sum.Rivals.Values)
                    text.Append("R\t").Append(s).Append('\t').Append(Clean(one.Name)).Append('\t').Append(one.Level.ToString(ci))
                        .Append('\t').Append(one.Won.ToString(ci)).Append('\t').Append(one.Lost.ToString(ci)).Append('\n');
            }
        }

        private static string Clean(string text) => (text ?? "").Replace('\t', ' ').Replace('\n', ' ').Replace('\r', ' ');
    }
}
