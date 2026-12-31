using System;
using System.IO;
using System.Text;
using UnityEngine;

namespace NewAgeQoL
{
    internal static class WardrobeCheck
    {
        internal enum Verdict { Broken, Older, Same, Newer }

        private const float Settle = 15f;
        private const float Gap = 300f;
        private const int Enough = 500;

        private static bool _inside;
        private static float _due = -1f;
        private static float _asked = float.NegativeInfinity;

        internal static bool Passed;

        internal static string TagFile => WardrobeData.CacheFile + ".tag";

        internal static void Tick()
        {
            if (Due(GameState.InWorld(), GameState.InCombat(), Time.unscaledTime)) _ = Run();
        }

        internal static bool Due(bool inside, bool fighting, float now)
        {
            if (inside != _inside)
            {
                _inside = inside;
                _due = inside ? Math.Max(now + Settle, _asked + Gap) : -1f;
                if (inside)
                {
                    Passed = false;
                    WardrobeUpdate.Again();
                }
            }
            if (_due < 0f || now < _due || fighting || WardrobeUpdate.Busy) return false;
            _due = -1f;
            if (Passed) return false;
            _asked = now;
            return true;
        }

        private static async Awaitable Run()
        {
            try { await Look(); }
            catch (Exception e) { Journal.Caught("[wardrobe] quiet check: " + e.Message); }
        }

        private static async Awaitable Look()
        {
            var reply = await WardrobeUpdate.Get(WardrobeUpdate.BaseUrl, Tag());
            if (WardrobeUpdate.Busy || Passed) return;
            if (reply.Code == 304)
            {
                Passed = true;
                Touch();
                Journal.Trace("[wardrobe] base on GitHub has not changed");
                return;
            }
            if (reply.Code != 200 || reply.Error.Length > 0)
            {
                Journal.Trace("[wardrobe] quiet check failed: " + WardrobeUpdate.Why(reply));
                return;
            }
            Journal.Trace("[wardrobe] base from GitHub: " + Take(reply.Body, reply.Tag));
        }

        internal static Verdict Take(string text, string tag)
        {
            var verdict = Weigh(Cached(), text);
            if (verdict == Verdict.Broken) return verdict;
            if (verdict == Verdict.Newer)
            {
                bool live = WardrobeData.Loaded;
                if (live && !WardrobeData.Apply(text, Lang.F("обновлены с сайта {0}", DateTime.Now.ToString("dd.MM.yyyy")))) return Verdict.Broken;
                Keep(text, tag);
                if (live) Wardrobe.Reloaded();
            }
            else
            {
                Touch();
                Mark(tag);
            }
            Passed = true;
            return verdict;
        }

        internal static Verdict Weigh(string mine, string fresh)
        {
            if (Count(fresh) < Enough || Stamp(fresh).Length == 0) return Verdict.Broken;
            if (Count(mine) < Enough) return Verdict.Newer;
            if (mine == fresh) return Verdict.Same;
            return string.CompareOrdinal(Stamp(fresh), Stamp(mine)) < 0 ? Verdict.Older : Verdict.Newer;
        }

        internal static void Keep(string text, string tag)
        {
            try
            {
                string file = WardrobeData.CacheFile;
                Directory.CreateDirectory(Path.GetDirectoryName(file));
                string temp = file + ".new";
                File.WriteAllText(temp, text, new UTF8Encoding(false));
                if (File.Exists(file)) File.Delete(file);
                File.Move(temp, file);
                Mark(tag);
            }
            catch (Exception e) { Journal.Warn("[wardrobe] item cache not written: " + e.Message); }
        }

        internal static string Tag()
        {
            try
            {
                if (WardrobeData.Loaded && WardrobeData.Things.Count == 0) return null;
                var cache = new FileInfo(WardrobeData.CacheFile);
                if (!cache.Exists || !File.Exists(TagFile)) return null;
                var cell = File.ReadAllText(TagFile, Encoding.UTF8).Split('\t');
                return cell.Length == 2 && cell[0] == cache.Length.ToString() && cell[1].Length > 0 ? cell[1] : null;
            }
            catch (Exception e)
            {
                Journal.Caught("[wardrobe] base tag not read: " + e.Message);
                return null;
            }
        }

        private static void Mark(string tag)
        {
            try
            {
                if (string.IsNullOrEmpty(tag)) File.Delete(TagFile);
                else File.WriteAllText(TagFile, new FileInfo(WardrobeData.CacheFile).Length + "\t" + tag, new UTF8Encoding(false));
            }
            catch (Exception e) { Journal.Caught("[wardrobe] base tag not written: " + e.Message); }
        }

        private static void Touch()
        {
            try { File.SetLastWriteTime(WardrobeData.CacheFile, DateTime.Now); }
            catch (Exception e) { Journal.Caught("[wardrobe] base date not set: " + e.Message); }
        }

        private static string Cached()
        {
            try { return File.Exists(WardrobeData.CacheFile) ? File.ReadAllText(WardrobeData.CacheFile, Encoding.UTF8) : null; }
            catch (Exception e)
            {
                Journal.Caught("[wardrobe] item cache not read: " + e.Message);
                return null;
            }
        }

        private static int Count(string text)
        {
            if (string.IsNullOrEmpty(text)) return 0;
            int found = 0;
            for (int at = text.IndexOf("\nI\t", StringComparison.Ordinal); at >= 0; at = text.IndexOf("\nI\t", at + 1, StringComparison.Ordinal)) found++;
            return found;
        }

        private static string Stamp(string text)
        {
            if (!text.StartsWith("V\t", StringComparison.Ordinal)) return "";
            int end = text.IndexOf('\n');
            return end < 0 ? "" : text.Substring(2, end - 2).Trim();
        }
    }
}
