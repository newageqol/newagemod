using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using BepInEx.Configuration;
using HarmonyLib;

namespace NewAgeQoL
{
    internal static partial class Backup
    {
        private const string Head = "NewAgeQoL settings 1";
        private const string Prefix = "NewAge настройки";
        private const string Caption = "dialogs.artworkshop.confirm.caption";

        private sealed class Kept
        {
            internal string Name;
            internal Func<string> Folder;
            internal string File;
            internal bool PerChar;
            internal Func<string, string> LineKey;
            internal Action Flush;
            internal Action<int> Reread;
        }

        private static readonly List<Kept> Files = new List<Kept>
        {
            new Kept
            {
                Name = "notes", Folder = Own, File = "notes.txt",
                LineKey = line => { int tab = line.IndexOf('\t'); return tab > 0 ? line.Substring(0, tab) : null; },
                Flush = Notes.Flush, Reread = id => Notes.Reread(),
            },
            new Kept
            {
                Name = "manikins", Folder = Own, File = "manikins.txt",
                LineKey = ManikinKey,
                Flush = () => WardrobeStore.Flush(), Reread = id => Wardrobe.Reread(),
            },
            new Kept
            {
                Name = "craftcart", Folder = Own, File = "craftcart.txt",
                Flush = CraftCalc.SaveCart, Reread = id => CraftCalc.RereadCart(),
            },
            new Kept
            {
                Name = "haul", Folder = Cache, File = "haul_{0}.txt", PerChar = true,
                Flush = Haul.SaveNow, Reread = Haul.Reread,
            },
        };

        private static readonly List<KeyValuePair<string, Func<ConfigFile>>> Configs = new List<KeyValuePair<string, Func<ConfigFile>>>();

        private static readonly string[] Shut = { "Report", "Launch" };

        private static readonly string[] Open = { "Report/SharePrefs" };

        private static readonly string[] Whole = { "Online/FlashVersion", "Mod/FlashLookWasOn", "Hotkeys/Seeded", "Haul/Button", "Combat/PickedEffectsColumn" };

        private static readonly string[] Bits = { "login", "password", "token", "telegram", "cache", "seen", "sent" };

        internal static void Config(string tag, Func<ConfigFile> file)
        {
            if (string.IsNullOrEmpty(tag) || file == null || tag == "home" || tag.IndexOf(' ') >= 0) return;
            foreach (var pair in Configs) if (pair.Key == tag) return;
            Configs.Add(new KeyValuePair<string, Func<ConfigFile>>(tag, file));
        }

        internal static void File(string name, Func<string> folder, string file, Action flush, Action reread)
        {
            if (string.IsNullOrEmpty(name) || folder == null || string.IsNullOrEmpty(file) || name.IndexOf(' ') >= 0) return;
            foreach (var kept in Files) if (kept.Name == name) return;
            Files.Add(new Kept { Name = name, Folder = folder, File = file, Flush = flush, Reread = reread == null ? (Action<int>)null : id => reread() });
        }

        private static string Own() => Path.Combine(BepInEx.Paths.ConfigPath, "newage.qol");

        private static string Cache() => Path.Combine(BepInEx.Paths.CachePath, "NewAgeQoL");

        private static string ManikinKey(string line)
        {
            var cell = line.Split('\t');
            if (cell.Length >= 1 && cell[0] == "A") return "A";
            return cell.Length >= 2 && (cell[0] == "M" || cell[0] == "R") ? "M\t" + cell[1] : null;
        }

        private static bool Allowed(string section, string key)
        {
            if (string.IsNullOrEmpty(section) || string.IsNullOrEmpty(key)) return false;
            if (Array.IndexOf(Open, section + "/" + key) >= 0) return true;
            if (Array.IndexOf(Shut, section) >= 0) return false;
            if (Array.IndexOf(Whole, section + "/" + key) >= 0) return false;
            if (Chars.Marked(section, key)) return false;
            string low = (section + "/" + key).ToLowerInvariant();
            foreach (var bit in Bits) if (low.Contains(bit)) return false;
            return section.IndexOf('\n') < 0 && key.IndexOf('=') < 0 && key.IndexOf('\n') < 0;
        }

        private static Dictionary<ConfigDefinition, string> Orphans(ConfigFile file)
        {
            try { return AccessTools.Property(typeof(ConfigFile), "OrphanedEntries")?.GetValue(file, null) as Dictionary<ConfigDefinition, string>; }
            catch (Exception e) { Plugin.Caught("[backup] orphans: " + e.Message); return null; }
        }

        private static string CharPath(int id) => Path.Combine(Own(), id.ToString(CultureInfo.InvariantCulture) + ".cfg");

        private static List<int> Ids()
        {
            var ids = new List<int>();
            try
            {
                if (Directory.Exists(Own()))
                    foreach (var path in Directory.GetFiles(Own(), "*.cfg"))
                    {
                        int id;
                        if (int.TryParse(Path.GetFileNameWithoutExtension(path), NumberStyles.None, CultureInfo.InvariantCulture, out id) && id > 0 && !ids.Contains(id)) ids.Add(id);
                    }
            }
            catch (Exception e) { Plugin.Caught("[backup] characters: " + e.Message); }
            if (Chars.Who > 0 && !ids.Contains(Chars.Who)) ids.Add(Chars.Who);
            ids.Sort();
            return ids;
        }

        private static SortedDictionary<string, string> Live(ConfigFile file)
        {
            var all = new SortedDictionary<string, string>(StringComparer.Ordinal);
            if (file == null) return all;
            var left = Orphans(file);
            if (left != null)
                foreach (var pair in left)
                    if (Allowed(pair.Key.Section, pair.Key.Key) && (pair.Value ?? "").IndexOf('\n') < 0) all[pair.Key.Section + "/" + pair.Key.Key] = pair.Value ?? "";
            foreach (var pair in file)
            {
                if (pair.Value == null || !Allowed(pair.Key.Section, pair.Key.Key)) continue;
                string text;
                try { text = pair.Value.GetSerializedValue() ?? ""; }
                catch (Exception e) { Plugin.Slip("[backup]", e); continue; }
                if (text.IndexOf('\n') < 0) all[pair.Key.Section + "/" + pair.Key.Key] = text;
            }
            return all;
        }

        private static SortedDictionary<string, string> Disk(string path)
        {
            var all = new SortedDictionary<string, string>(StringComparer.Ordinal);
            if (!System.IO.File.Exists(path)) return all;
            string section = "";
            foreach (var raw in System.IO.File.ReadAllLines(path, Encoding.UTF8))
            {
                string line = raw.Trim();
                if (line.Length == 0 || line.StartsWith("#")) continue;
                if (line.StartsWith("[") && line.EndsWith("]")) { section = line.Substring(1, line.Length - 2); continue; }
                int eq = line.IndexOf('=');
                if (eq <= 0) continue;
                string key = line.Substring(0, eq).Trim();
                if (Allowed(section, key)) all[section + "/" + key] = line.Substring(eq + 1).Trim();
            }
            return all;
        }

        private static string Folder(Kept kept, int id) =>
            Path.Combine(kept.Folder(), kept.PerChar ? string.Format(CultureInfo.InvariantCulture, kept.File, id) : kept.File);

        private static void Quiet(Action act, string what)
        {
            if (act == null) return;
            try { act(); }
            catch (Exception e) { Plugin.Caught("[backup] " + what + ": " + e.Message); }
        }

        internal static void Export()
        {
            try
            {
                if (Plugin.Instance == null) return;
                string desk = null;
                try { desk = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory); } catch { }
                string path = Clipboard.AskSave(
                    Lang.T("Настройки мода") + "\0*.txt\0\0", Lang.T("Куда сохранить настройки мода"), desk,
                    Prefix + " " + Kyiv.Now.ToString("yyyy-MM-dd HH-mm", CultureInfo.InvariantCulture) + ".txt", "txt");
                if (string.IsNullOrEmpty(path)) return;
                foreach (var kept in Files) Quiet(kept.Flush, kept.Name);
                var text = new StringBuilder();
                text.Append(Head).Append('\n');
                int count = 0;
                count += Block(text, "home", Live(Plugin.Instance.Config));
                foreach (var pair in Configs)
                {
                    ConfigFile file = null;
                    try { file = pair.Value(); }
                    catch (Exception e) { Plugin.Slip("[backup]", e); }
                    if (file != null) count += Block(text, pair.Key, Live(file));
                }
                var ids = Ids();
                foreach (int id in ids)
                {
                    bool current = id == Chars.Who && Chars.Current != null;
                    string tag = "char " + id.ToString(CultureInfo.InvariantCulture) + (current ? " current" : "");
                    count += Block(text, tag, current ? Live(Chars.Current) : Disk(CharPath(id)));
                }
                int files = 0;
                foreach (var kept in Files)
                {
                    if (kept.PerChar) { foreach (int id in ids) files += Pack(text, kept.Name + " " + id.ToString(CultureInfo.InvariantCulture), Folder(kept, id)); }
                    else files += Pack(text, kept.Name, Folder(kept, 0));
                }
                string name = Path.GetFileName(path);
                System.IO.File.WriteAllText(path, text.ToString(), new UTF8Encoding(false));
                Plugin.Trace("[backup] exported " + count + " settings and " + files + " files to " + path);
                Notice.Show(Lang.F("Настройки сохранены: {0} (настроек {1}, файлов {2})", name, count, files), 8f);
            }
            catch (Exception e)
            {
                Plugin.Warn("[backup] export: " + e.Message);
                Notice.Show(Lang.T("Настройки сохранить не удалось"), 6f);
            }
        }

        private static int Block(StringBuilder text, string tag, SortedDictionary<string, string> all)
        {
            if (all.Count == 0) return 0;
            text.Append("@cfg ").Append(tag).Append('\n');
            foreach (var pair in all) text.Append(pair.Key).Append('=').Append(pair.Value).Append('\n');
            return all.Count;
        }

        private static int Pack(StringBuilder text, string tag, string path)
        {
            try
            {
                if (!System.IO.File.Exists(path)) return 0;
                var bytes = System.IO.File.ReadAllBytes(path);
                text.Append("@file ").Append(tag).Append('\n').Append(Convert.ToBase64String(bytes)).Append('\n');
                return 1;
            }
            catch (Exception e) { Plugin.Caught("[backup] " + Path.GetFileName(path) + ": " + e.Message); return 0; }
        }
    }
}
