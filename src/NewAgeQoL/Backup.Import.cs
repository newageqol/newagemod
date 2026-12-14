using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using BepInEx.Configuration;

namespace NewAgeQoL
{
    internal static partial class Backup
    {
        private const long Biggest = 64L * 1024 * 1024;

        private sealed class Step
        {
            internal int Changes;
            internal bool IsFile;
            internal Action Do;
        }

        internal static void Import()
        {
            try
            {
                if (Plugin.Instance == null) return;
                string start = null;
                try { start = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory); } catch { }
                string path = Clipboard.AskOne(
                    Lang.T("Настройки мода") + "\0*.txt\0" + Lang.T("Все файлы") + "\0*.*\0\0",
                    Lang.T("Файл настроек мода"), start);
                if (string.IsNullOrEmpty(path)) return;
                if (!System.IO.File.Exists(path) || new FileInfo(path).Length > Biggest || !Ours(path))
                {
                    Notice.Show(Lang.F("«{0}» — не файл настроек мода", Path.GetFileName(path)), 6f);
                    return;
                }
                var cfgs = new Dictionary<string, Dictionary<string, string>>(StringComparer.Ordinal);
                var files = new Dictionary<string, byte[]>(StringComparer.Ordinal);
                Read(path, cfgs, files);
                foreach (var kept in Files) Quiet(kept.Flush, kept.Name);
                var steps = Plan(cfgs, files);
                int settings = 0, changed = 0;
                foreach (var step in steps)
                {
                    if (step.IsFile) changed += step.Changes;
                    else settings += step.Changes;
                }
                string name = Path.GetFileName(path);
                if (settings + changed == 0)
                {
                    Notice.Show(Lang.F("В «{0}» всё как сейчас, менять нечего", name), 6f);
                    return;
                }
                DialogFactory.ShowConfirmMessageBox(Caption, result =>
                {
                    if (result == EMessageBoxResult.MB_OK) Apply(steps, name, settings, changed);
                }, Lang.F("Загрузить настройки из «{0}»? Изменится настроек: {1}, файлов: {2}. Того, чего нет в файле, загрузка не тронет.", name, settings, changed));
            }
            catch (Exception e)
            {
                Plugin.Warn("[backup] import: " + e.Message);
                Notice.Show(Lang.T("Файл настроек прочитать не удалось"), 6f);
            }
        }

        private static void Apply(List<Step> steps, string name, int settings, int changed)
        {
            bool reopen = Settings.IsOpen;
            Quiet(() => Settings.Close(), "settings window");
            int failed = 0;
            foreach (var step in steps)
            {
                try { step.Do(); }
                catch (Exception e) { failed++; Plugin.Warn("[backup] import step: " + e.Message); }
            }
            Plugin.Trace("[backup] imported from " + name + ": settings " + settings + ", files " + changed + ", failed steps " + failed);
            Notice.Show(failed == 0
                ? Lang.F("Настройки загружены: настроек {0}, файлов {1}", settings, changed)
                : Lang.F("Настройки загружены не полностью, ошибок: {0}", failed), 8f);
            if (reopen) Quiet(Settings.Toggle, "settings window");
        }

        private static bool Ours(string path)
        {
            try
            {
                using (var reader = new StreamReader(path, Encoding.UTF8)) return reader.ReadLine()?.Trim() == Head;
            }
            catch { return false; }
        }

        private static void Read(string path, Dictionary<string, Dictionary<string, string>> cfgs, Dictionary<string, byte[]> files)
        {
            Dictionary<string, string> block = null;
            string file = null;
            foreach (var raw in System.IO.File.ReadAllLines(path, Encoding.UTF8))
            {
                string line = raw.TrimEnd('\r');
                if (line.StartsWith("@cfg "))
                {
                    file = null;
                    string tag = line.Substring(5).Trim();
                    if (!cfgs.TryGetValue(tag, out block)) cfgs[tag] = block = new Dictionary<string, string>(StringComparer.Ordinal);
                    continue;
                }
                if (line.StartsWith("@file "))
                {
                    block = null;
                    file = line.Substring(6).Trim();
                    continue;
                }
                if (file != null)
                {
                    if (line.Trim().Length == 0) continue;
                    try { files[file] = Convert.FromBase64String(line.Trim()); }
                    catch (Exception e) { Plugin.Caught("[backup] file " + file + ": " + e.Message); }
                    file = null;
                    continue;
                }
                if (block == null) continue;
                int eq = line.IndexOf('=');
                if (eq <= 0) continue;
                string key = line.Substring(0, eq);
                int cut = key.IndexOf('/');
                if (cut <= 0 || !Allowed(key.Substring(0, cut), key.Substring(cut + 1))) continue;
                block[key] = line.Substring(eq + 1);
            }
        }

        private static List<Step> Plan(Dictionary<string, Dictionary<string, string>> cfgs, Dictionary<string, byte[]> files)
        {
            var steps = new List<Step>();
            Dictionary<string, string> map;
            if (cfgs.TryGetValue("home", out map)) Add(steps, LiveStep(Plugin.Instance.Config, map));
            foreach (var pair in Configs)
            {
                if (!cfgs.TryGetValue(pair.Key, out map)) continue;
                ConfigFile file = null;
                try { file = pair.Value(); }
                catch (Exception e) { Plugin.Slip("[backup]", e); }
                if (file != null) Add(steps, LiveStep(file, map));
            }
            var done = new HashSet<int>();
            Dictionary<string, string> theirs = null;
            foreach (var pair in cfgs)
            {
                if (!pair.Key.StartsWith("char ")) continue;
                var parts = pair.Key.Split(' ');
                int id;
                if (parts.Length < 2 || !int.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out id) || id <= 0) continue;
                if (parts.Length >= 3 && parts[2] == "current") theirs = pair.Value;
                done.Add(id);
                Add(steps, CharStep(id, pair.Value));
            }
            if (Chars.Who > 0 && !done.Contains(Chars.Who) && theirs != null) Add(steps, CharStep(Chars.Who, theirs));
            foreach (var kept in Files)
            {
                if (kept.PerChar)
                {
                    foreach (var pair in files)
                    {
                        var parts = pair.Key.Split(' ');
                        int id;
                        if (parts.Length == 2 && parts[0] == kept.Name && int.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out id) && id > 0)
                            Add(steps, FileStep(kept, id, pair.Value));
                    }
                }
                else
                {
                    byte[] bytes;
                    if (files.TryGetValue(kept.Name, out bytes)) Add(steps, FileStep(kept, 0, bytes));
                }
            }
            return steps;
        }

        private static void Add(List<Step> steps, Step step)
        {
            if (step != null && step.Changes > 0) steps.Add(step);
        }

        private static Step CharStep(int id, Dictionary<string, string> map)
        {
            if (id == Chars.Who && Chars.Current != null) return LiveStep(Chars.Current, map);
            return DiskStep(CharPath(id), map);
        }

        private static ConfigDefinition Split(string key)
        {
            int cut = key.IndexOf('/');
            return cut > 0 ? new ConfigDefinition(key.Substring(0, cut), key.Substring(cut + 1)) : null;
        }

        private static Step LiveStep(ConfigFile file, Dictionary<string, string> map)
        {
            if (file == null) return null;
            var left = Orphans(file);
            var bound = new List<KeyValuePair<ConfigEntryBase, string>>();
            var loose = new List<KeyValuePair<ConfigDefinition, string>>();
            foreach (var pair in map)
            {
                var def = Split(pair.Key);
                if (def == null) continue;
                if (file.ContainsKey(def))
                {
                    var entry = file[def];
                    string now;
                    try { now = entry.GetSerializedValue(); }
                    catch { continue; }
                    if (now != pair.Value) bound.Add(new KeyValuePair<ConfigEntryBase, string>(entry, pair.Value));
                }
                else if (left != null)
                {
                    string now;
                    if (!left.TryGetValue(def, out now) || now != pair.Value) loose.Add(new KeyValuePair<ConfigDefinition, string>(def, pair.Value));
                }
            }
            return new Step
            {
                Changes = bound.Count + loose.Count,
                Do = () =>
                {
                    bool save = file.SaveOnConfigSet;
                    file.SaveOnConfigSet = false;
                    try
                    {
                        foreach (var pair in loose) left[pair.Key] = pair.Value;
                        foreach (var pair in bound)
                        {
                            try { pair.Key.SetSerializedValue(pair.Value); }
                            catch (Exception e) { Plugin.Caught("[backup] " + pair.Key.Definition.Section + "/" + pair.Key.Definition.Key + ": " + e.Message); }
                        }
                    }
                    finally
                    {
                        file.SaveOnConfigSet = save;
                        file.Save();
                    }
                },
            };
        }

        private static Step DiskStep(string path, Dictionary<string, string> map)
        {
            var now = Disk(path);
            var want = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var pair in map)
            {
                string old;
                if (Split(pair.Key) != null && (!now.TryGetValue(pair.Key, out old) || old != pair.Value)) want[pair.Key] = pair.Value;
            }
            return new Step { Changes = want.Count, Do = () => Patch(path, want) };
        }

        private static void Patch(string path, Dictionary<string, string> want)
        {
            var lines = System.IO.File.Exists(path) ? new List<string>(System.IO.File.ReadAllLines(path, Encoding.UTF8)) : new List<string>();
            var left = new Dictionary<string, string>(want, StringComparer.Ordinal);
            var ends = new Dictionary<string, int>(StringComparer.Ordinal);
            string section = "";
            for (int i = 0; i < lines.Count; i++)
            {
                string line = lines[i].Trim();
                if (line.StartsWith("[") && line.EndsWith("]")) { section = line.Substring(1, line.Length - 2); ends[section] = i; continue; }
                if (line.Length == 0 || line.StartsWith("#")) continue;
                ends[section] = i;
                int eq = line.IndexOf('=');
                if (eq <= 0) continue;
                string key = section + "/" + line.Substring(0, eq).Trim();
                string value;
                if (!left.TryGetValue(key, out value)) continue;
                lines[i] = line.Substring(0, eq).Trim() + " = " + value;
                left.Remove(key);
            }
            var bySection = new SortedDictionary<string, List<string>>(StringComparer.Ordinal);
            foreach (var pair in left)
            {
                var def = Split(pair.Key);
                List<string> list;
                if (!bySection.TryGetValue(def.Section, out list)) bySection[def.Section] = list = new List<string>();
                list.Add(def.Key + " = " + pair.Value);
            }
            var inside = new List<KeyValuePair<int, List<string>>>();
            foreach (var pair in bySection)
            {
                int end;
                if (ends.TryGetValue(pair.Key, out end) && pair.Key.Length > 0) inside.Add(new KeyValuePair<int, List<string>>(end, pair.Value));
                else
                {
                    lines.Add("");
                    lines.Add("[" + pair.Key + "]");
                    lines.AddRange(pair.Value);
                }
            }
            inside.Sort((a, b) => b.Key.CompareTo(a.Key));
            foreach (var pair in inside) lines.InsertRange(pair.Key + 1, pair.Value);
            Write(path, Encoding.UTF8.GetBytes(string.Join(Environment.NewLine, lines) + Environment.NewLine));
        }

        private static Step FileStep(Kept kept, int id, byte[] bytes)
        {
            string path = Folder(kept, id);
            byte[] old = null;
            try { if (System.IO.File.Exists(path)) old = System.IO.File.ReadAllBytes(path); }
            catch (Exception e) { Plugin.Caught("[backup] " + Path.GetFileName(path) + ": " + e.Message); return null; }
            byte[] next = kept.LineKey != null && old != null ? Merge(old, bytes, kept.LineKey) : bytes;
            if (old != null && Same(old, next)) return null;
            return new Step
            {
                Changes = 1,
                IsFile = true,
                Do = () =>
                {
                    Write(path, next);
                    if (kept.Reread != null) kept.Reread(id);
                },
            };
        }

        private static byte[] Merge(byte[] old, byte[] added, Func<string, string> lineKey)
        {
            var mine = Lines(old);
            var theirs = Lines(added);
            var fresh = new Dictionary<string, string>(StringComparer.Ordinal);
            var extra = new List<string>();
            foreach (var line in theirs)
            {
                string key = lineKey(line);
                if (key == null) continue;
                if (!fresh.ContainsKey(key)) extra.Add(key);
                fresh[key] = line;
            }
            var result = new List<string>();
            foreach (var line in mine)
            {
                string key = lineKey(line);
                string other;
                if (key != null && fresh.TryGetValue(key, out other)) { result.Add(other); extra.Remove(key); fresh.Remove(key); }
                else result.Add(line);
            }
            foreach (var key in extra) result.Add(fresh[key]);
            var text = new StringBuilder();
            foreach (var line in result) text.Append(line).Append('\n');
            return new UTF8Encoding(false).GetBytes(text.ToString());
        }

        private static List<string> Lines(byte[] bytes)
        {
            var list = new List<string>();
            foreach (var line in Encoding.UTF8.GetString(bytes).TrimStart('\uFEFF').Split('\n'))
            {
                string clean = line.TrimEnd('\r');
                if (clean.Length > 0) list.Add(clean);
            }
            return list;
        }

        private static bool Same(byte[] a, byte[] b)
        {
            if (a.Length != b.Length) return false;
            for (int i = 0; i < a.Length; i++) if (a[i] != b[i]) return false;
            return true;
        }

        private static void Write(string path, byte[] bytes)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            string temp = path + ".tmp";
            System.IO.File.WriteAllBytes(temp, bytes);
            if (!System.IO.File.Exists(path)) { System.IO.File.Move(temp, path); return; }
            try { System.IO.File.Replace(temp, path, null); }
            catch (Exception e)
            {
                Plugin.Caught("[backup] atomic replace failed, replacing in steps: " + e.Message);
                System.IO.File.Delete(path);
                System.IO.File.Move(temp, path);
            }
        }
    }
}
