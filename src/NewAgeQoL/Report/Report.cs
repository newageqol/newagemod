using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Runtime.InteropServices;
using System.Text;
using BepInEx;
using BepInEx.Configuration;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Networking;
using UnityEngine.UI;

namespace NewAgeQoL
{
    internal static partial class Report
    {
        private const float PanelW = 660f;
        private const float HeadH = 98f;
        private const float FieldH = 230f;
        private const float LineH = 20f;
        private const float TopH = 34f;
        private const float ButtonW = 176f;
        private const float ButtonH = 34f;
        private const int MostFiles = 12;
        private const int OneFileMost = 20 * 1024 * 1024;
        private const int Room = 44 * 1024 * 1024;
        private const int Least = 10;
        private const string BakedUrl = "https://newagemod-report.outerlab.org/report";
        private const string OldUrl = "https://newagemod.outerlab.org/report";
        private const string BakedKey = "";

        private sealed class Item
        {
            internal string Name;
            internal byte[] Data;
        }

        private sealed class Bundle
        {
            internal byte[] Zip;
            internal string File;
            internal string Trouble;
            internal bool Saved;
        }

        private static GameObject _canvasGo;
        private static GameObject _panelGo;

        internal static bool IsOpen => _panelGo != null;

        private static RectTransform _panel;
        private static RectTransform _fieldRt;
        private static RectTransform _listRt;
        private static RectTransform _rowRt;
        private static RectTransform _stateRt;
        private static InputField _told;
        private static Text _state;
        private static ConfigEntry<string> _url;
        private static ConfigEntry<string> _key;
        private static readonly List<Item> Files = new List<Item>();
        private static bool _busy;
        private static int _era;

        private static void Bind()
        {
            var home = Mod.Instance != null ? Mod.Instance.Config : null;
            if (home == null) return;
            if (_url == null)
                _url = home.Bind("Report", "Url", BakedUrl,
                    "Куда уходит отчёт об ошибке: адрес приёмника. Пусто — отчёт только складывается в папку, отправлять его нужно самому.");
            if (string.Equals((_url.Value ?? "").Trim(), OldUrl, StringComparison.OrdinalIgnoreCase)) _url.Value = BakedUrl;
            if (_key == null)
                _key = home.Bind("Report", "Key", BakedKey,
                    "Общий ключ приёмника, чтобы туда не слал кто попало.");
        }

        internal static string Address
        {
            get
            {
                Bind();
                return _url != null && _url.Value != null ? _url.Value.Trim() : "";
            }
        }

        internal static void Open()
        {
            if (_busy)
            {
                try { Notice.Show(Lang.T("Отчёт ещё уходит, подожди пару секунд."), 5f); } catch { }
                return;
            }
            if (_panelGo != null) { Close(); return; }
            Files.Clear();
            Bind();
            try { Settings.Close(); } catch { }
            try
            {
                var setup = UnityEngine.Object.FindObjectOfType<SetupDialog>();
                if (setup != null) setup.Close();
            }
            catch (Exception e) { Journal.Caught("[report] game settings window: " + e.Message); }
            try
            {
                Build();
                Say(Lang.T("Опиши, что случилось. Журналы мода лягут в отчёт сами."));
            }
            catch (Exception e) { Journal.Warn("[report] window: " + e.Message); Close(); }
        }

        internal static bool EscapeClose()
        {
            if (_panelGo == null) return false;
            Close();
            return true;
        }

        internal static void Close()
        {
            _era++;
            Files.Clear();
            try
            {
                if (_panelGo != null) UnityEngine.Object.Destroy(_panelGo);
                if (_canvasGo != null) CanvasFactory.ReleaseCanvas(ECanvasType.UserMenuWindow, _canvasGo);
            }
            catch { if (_canvasGo != null) UnityEngine.Object.Destroy(_canvasGo); }
            _canvasGo = null;
            _panelGo = null;
            _panel = null;
            _fieldRt = null;
            _listRt = null;
            _rowRt = null;
            _stateRt = null;
            _told = null;
            _state = null;
        }

        private static void Focus()
        {
            if (_told == null) return;
            try
            {
                if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(_told.gameObject);
                _told.ActivateInputField();
                _told.caretPosition = _told.text != null ? _told.text.Length : 0;
            }
            catch (Exception e) { Journal.Caught("[report] input field: " + e.Message); }
        }

        internal static void Paste()
        {
            if (_busy || _panelGo == null) return;
            try
            {
                var got = Clipboard.Take();
                if (got == null || got.Count == 0) { Say(Lang.T("В буфере нет ни картинки, ни файла.")); return; }
                foreach (var one in got)
                {
                    if (one.Data != null) Add(one.Name, one.Data);
                    else AddFile(one.Path);
                }
                Marks();
            }
            catch (Exception e) { Journal.Warn("[report] clipboard: " + e.Message); Say(Lang.F("Из буфера взять не вышло: {0}", e.Message)); }
        }

        internal static void Choose()
        {
            if (_busy || _panelGo == null) return;
            try
            {
                var paths = Clipboard.Ask();
                if (paths == null || paths.Count == 0) { Focus(); return; }
                foreach (var path in paths) AddFile(path);
                Marks();
            }
            catch (Exception e) { Journal.Warn("[report] file pick: " + e.Message); Say(Lang.F("Файл взять не вышло: {0}", e.Message)); }
            Focus();
        }

        private static readonly string[] Locked = { ".env", ".cfg", ".pem", ".key", ".ppk" };

        private static readonly string[] LockedNames = { "password.txt", "id_rsa", "device.id" };

        private static bool Secret(string name)
        {
            if (string.IsNullOrEmpty(name)) return false;
            string low = name.ToLowerInvariant();
            foreach (var one in LockedNames) if (low == one) return true;
            if (low.EndsWith(".local.json", StringComparison.Ordinal)) return true;
            foreach (var one in Locked) if (low.EndsWith(one, StringComparison.Ordinal)) return true;
            return low.Contains("password") || low.Contains("passwd") || low.Contains("secret")
                || low.Contains("token") || low.Contains("пароль");
        }

        private static void AddFile(string path)
        {
            try
            {
                if (string.IsNullOrEmpty(path)) return;
                string name = Path.GetFileName(path);
                if (Files.Count >= MostFiles) { Say(Lang.F("Больше {0} вложений не кладу.", MostFiles)); return; }
                if (Secret(name)) { Say(Lang.F("Такое не прикладываю, там могут быть учётные данные: {0}", name)); return; }
                var about = new FileInfo(path);
                if (!about.Exists) { Say(Lang.F("Файла нет: {0}", name)); return; }
                if (about.Length > OneFileMost) { Say(Lang.F("Файл больше {0} МБ не кладу: {1}", OneFileMost / 1024 / 1024, name)); return; }
                var data = Read(path, OneFileMost);
                if (data == null) { Say(Lang.F("Прочитать не вышло: {0}", name)); return; }
                Add(name, data);
            }
            catch (Exception e) { Journal.Warn("[report] attachment: " + e.Message); Say(Lang.F("Файл взять не вышло: {0}", e.Message)); }
        }

        private static byte[] Read(string path, int cap)
        {
            try
            {
                using (var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                {
                    if (file.Length > cap || file.Length <= 0) return null;
                    var data = new byte[file.Length];
                    int done = 0;
                    while (done < data.Length)
                    {
                        int got = file.Read(data, done, data.Length - done);
                        if (got <= 0) break;
                        done += got;
                    }
                    if (done == data.Length) return data;
                    var cut = new byte[done];
                    Buffer.BlockCopy(data, 0, cut, 0, done);
                    return cut;
                }
            }
            catch (Exception e) { Journal.Caught("[report] read " + path + ": " + e.Message); return null; }
        }

        private static void Add(string name, byte[] data)
        {
            if (data == null || data.Length == 0) { Say(Lang.T("Пустой файл не прикладываю.")); return; }
            if (Files.Count >= MostFiles) { Say(Lang.F("Больше {0} вложений не кладу.", MostFiles)); return; }
            if (Secret(name)) { Say(Lang.F("Такое не прикладываю, там могут быть учётные данные: {0}", name)); return; }
            if (data.Length > OneFileMost) { Say(Lang.F("Файл больше {0} МБ не кладу: {1}", OneFileMost / 1024 / 1024, name)); return; }
            string plain = Plain(name);
            int same = 1;
            string want = plain;
            while (Has(want)) { same++; want = same + "-" + plain; }
            Files.Add(new Item { Name = want, Data = data });
            Say(Lang.F("Приложил: {0} ({1})", want, Size(data.Length)));
        }

        private static bool Has(string name)
        {
            foreach (var one in Files)
                if (string.Equals(one.Name, name, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        private static string Plain(string name)
        {
            if (string.IsNullOrEmpty(name)) return "вложение";
            var box = new StringBuilder();
            foreach (char c in name)
                box.Append(Array.IndexOf(Path.GetInvalidFileNameChars(), c) >= 0 ? '_' : c);
            return box.ToString();
        }

        private static string Size(long bytes)
        {
            if (bytes >= 1024L * 1024L) return (bytes / 1024f / 1024f).ToString("0.0") + " МБ";
            return Math.Max(1L, bytes / 1024L) + " КБ";
        }

        private static void Go()
        {
            var host = Mod.Instance;
            if (host == null || _busy) return;
            _busy = true;
            try { host.StartCoroutine(Work()); }
            catch (Exception e) { _busy = false; Journal.Warn("[report] collect: " + e.Message); }
        }

        private static IEnumerator Work()
        {
            int era = _era;
            try
            {
                string told = _told != null ? _told.text.Trim() : "";
                if (told.Length < Least)
                {
                    Say(Lang.T("Напиши хотя бы пару слов, что случилось. Щёлкни по полю и набери текст."));
                    Focus();
                    yield break;
                }

                Say(Lang.T("Собираю отчёт…"));
                yield return null;
                if (era != _era) yield break;
                var head = Encoding.UTF8.GetBytes(told + "\r\n\r\n" + Facts());
                var files = new List<Item>(Files);
                string player = Application.consoleLogPath;
                Bundle box = null;
                var packing = new System.Threading.Thread(() =>
                {
                    try { box = Pack(head, files, player); }
                    catch (Exception e) { box = new Bundle { Trouble = e.Message }; Note("[report] build: " + e); }
                }) { IsBackground = true, Name = "QoL report" };
                packing.Start();
                while (packing.IsAlive) yield return null;
                Flush();
                if (era != _era) yield break;
                if (box == null || box.Zip == null)
                {
                    Say(Lang.F("Отчёт собрать не вышло: {0}", box?.Trouble ?? Lang.T("неизвестно почему")));
                    yield break;
                }
                Journal.Log?.LogInfo("[report] built " + (box.File ?? "no file") + ", " + (box.Zip.Length / 1024)
                                    + " KB, attachments " + Files.Count + ", saved " + (box.Saved ? "yes" : "NO"));

                Bind();
                string url = _url != null && _url.Value != null ? _url.Value.Trim() : "";
                string key = _key != null && _key.Value != null ? _key.Value.Trim() : "";
                if (url.Length == 0 || !url.StartsWith("http", StringComparison.OrdinalIgnoreCase))
                {
                    Keep(box, Lang.T("Отправлять некуда: приёмник не настроен. Отчёт лежит в папке, пришли файл сам."));
                    yield break;
                }
                if (box.Zip.Length > Room)
                {
                    Keep(box, Lang.F("Отчёт вышел большой ({0}), сам он не уйдёт. Пришли файл из папки.", Size(box.Zip.Length)));
                    yield break;
                }

                Say(Lang.F("Отправляю {0}…", Size(box.Zip.Length)));
                var web = Ready(url, key, told, box);
                if (web == null) { Keep(box, Lang.T("Отправку начать не вышло. Отчёт лежит в папке, пришли файл сам.")); yield break; }
                using (web)
                {
                    yield return web.SendWebRequest();
                    string answer = web.downloadHandler != null ? web.downloadHandler.text ?? "" : "";
                    bool taken = web.responseCode >= 200 && web.responseCode < 300 && answer.Replace(" ", "").Contains("\"ok\":true");
                    if (taken)
                    {
                        Journal.Log?.LogInfo("[report] sent, response " + web.responseCode);
                        Say(Lang.T("Отчёт ушёл. Спасибо!"));
                        Thanks();
                        Mail.Wake();
                        yield return new WaitForSecondsRealtime(1.2f);
                        if (era != _era) yield break;
                        Files.Clear();
                        Close();
                        yield break;
                    }
                    string where = web.GetResponseHeader("Location") ?? "";
                    Journal.Warn("[report] not sent: code " + web.responseCode + ", " + (web.error ?? "")
                                + (where.Length > 0 ? ", redirect to " + (where.Length > 80 ? where.Substring(0, 80) : where) : "")
                                + (answer.Length > 0 ? ", response " + (answer.Length > 120 ? answer.Substring(0, 120) : answer).Replace((char)10, ' ') : ""));
                    string why = web.responseCode >= 300 && web.responseCode < 400 ? Lang.T("приёмник закрыт переадресацией")
                        : web.responseCode >= 200 && web.responseCode < 300 ? Lang.T("приёмник ответил не то") : web.responseCode.ToString();
                    Keep(box, Lang.F("Отправить не вышло ({0}). Отчёт лежит в папке, пришли файл сам.", why));
                }
            }
            finally { _busy = false; }
        }

        private static void Thanks()
        {
            try { Notice.Show(Lang.T("Отчёт отправлен. Спасибо!"), 6f); } catch { }
            if (_told != null) _told.text = "";
        }

        private static UnityWebRequest Ready(string url, string key, string told, Bundle box)
        {
            try
            {
                var form = new WWWForm();
                form.AddField("who", GameState.MyLogin(), Encoding.UTF8);
                form.AddField("mod", Badge(), Encoding.UTF8);
                form.AddField("text", Short(told), Encoding.UTF8);
                string mailbox = Mail.Box;
                if (mailbox.Length > 0) form.AddField("box", mailbox, Encoding.UTF8);
                form.AddBinaryData("document", box.Zip, string.IsNullOrEmpty(box.File) ? "report.zip" : Path.GetFileName(box.File), "application/zip");
                var web = UnityWebRequest.Post(url, form);
                web.timeout = 300;
                web.redirectLimit = 0;
                if (key.Length > 0) web.SetRequestHeader("X-Report-Key", key);
                return web;
            }
            catch (Exception e) { Journal.Warn("[report] request not built: " + e.Message); return null; }
        }

        private static string Short(string told)
        {
            string tail = told.Replace("\r", " ").Replace("\n", " ");
            return tail.Length > 700 ? tail.Substring(0, 700) + "…" : tail;
        }

        private static void Keep(Bundle box, string text)
        {
            if (!box.Saved)
            {
                Say(Lang.F("Отчёт на диск не записался: {0}", box.Trouble ?? Lang.T("неизвестно почему")));
                return;
            }
            Say(text);
            try
            {
                string dir = Path.GetDirectoryName(box.File);
                if (!string.IsNullOrEmpty(dir)) Application.OpenURL("file:///" + dir.Replace("\\", "/"));
            }
            catch (Exception e) { Journal.Caught("[report] folder: " + e.Message); }
        }

        private static readonly List<string> Notes = new List<string>();

        private static void Note(string text)
        {
            lock (Notes) Notes.Add(text);
        }

        private static void Flush()
        {
            string[] all;
            lock (Notes) { all = Notes.ToArray(); Notes.Clear(); }
            foreach (var one in all) Journal.Trace(one);
        }

        private static Bundle Pack(byte[] head, List<Item> files, string player)
        {
            var box = new Bundle();
            try
            {
                using (var ms = new MemoryStream())
                {
                    using (var zip = new ZipArchive(ms, ZipArchiveMode.Create, true, Encoding.UTF8))
                    {
                        Put(zip, "описание.txt", head);
                        foreach (var one in files) Put(zip, "вложения/" + one.Name, one.Data);
                        Put(zip, "мод/состояние.txt", Encoding.UTF8.GetBytes(Health.Text()));
                        Logs(zip, player);
                    }
                    box.Zip = ms.ToArray();
                }
            }
            catch (Exception e)
            {
                box.Trouble = e.Message;
                Note("[report] build: " + e);
                return box;
            }

            try
            {
                string dir = Path.Combine(DiskJournal.Folder, "reports");
                Directory.CreateDirectory(dir);
                box.File = Path.Combine(dir, "report_" + DateTime.Now.ToString("yyyy-MM-dd_HH-mm-ss") + ".zip");
                File.WriteAllBytes(box.File, box.Zip);
                box.Saved = true;
            }
            catch (Exception e)
            {
                box.Trouble = e.Message;
                Note("[report] file write: " + e.Message);
            }
            return box;
        }

        private static void Logs(ZipArchive zip, string player)
        {
            DiskJournal.Flush();
            string flash = Path.Combine(Paths.CachePath, "NewAge2D");
            Tail(zip, Path.Combine(DiskJournal.Folder, "qol.log"), "мод/qol.log", 4000000);
            Tail(zip, Path.Combine(DiskJournal.Folder, "qol.old.log"), "мод/qol.old.log", 1500000);
            Tail(zip, RouteLog.File, "мод/routes.log", 8000000);
            Tail(zip, LoadTimer.File, "мод/loads.log", 1000000);
            Maps(zip);
            Tail(zip, Path.Combine(flash, "plugin.log"), "flash/plugin.log", 2000000);
            Tail(zip, Path.Combine(flash, "plugin.log.old"), "flash/plugin.log.old", 1000000);
            foreach (var path in Latest(Path.Combine(flash, "trace"), "*.log", 3))
                Tail(zip, path, "бои/" + Path.GetFileName(path), 3000000);
            Tail(zip, Path.Combine(Paths.BepInExRootPath, "LogOutput.log"), "игра/LogOutput.log", 2000000, true);
            Tail(zip, player, "игра/Player.log", 2000000, true);
            string near = Path.GetDirectoryName(player);
            if (!string.IsNullOrEmpty(near)) Tail(zip, Path.Combine(near, "Player-prev.log"), "игра/Player-prev.log", 1000000, true);
        }

        private static void Maps(ZipArchive zip)
        {
            try
            {
                if (!Directory.Exists(MapDump.Folder)) return;
                long left = 6000000;
                foreach (var path in Directory.GetFiles(MapDump.Folder, "*.xml"))
                {
                    long size = new FileInfo(path).Length;
                    if (size > left) continue;
                    left -= size;
                    Whole(zip, path, "карты/" + Path.GetFileName(path), (int)size + 1);
                }
            }
            catch (Exception e) { Note("[report] maps: " + e.Message); }
        }

        private static void Put(ZipArchive zip, string name, byte[] data)
        {
            Put(zip, name, data, data != null ? data.Length : 0);
        }

        private static void Put(ZipArchive zip, string name, byte[] data, int count)
        {
            if (data == null || count <= 0) return;
            var entry = zip.CreateEntry(name, System.IO.Compression.CompressionLevel.Optimal);
            using (var into = entry.Open()) into.Write(data, 0, count);
        }

        private static void Whole(ZipArchive zip, string path, string name, int cap)
        {
            try
            {
                if (string.IsNullOrEmpty(path) || !File.Exists(path)) return;
                long high = new FileInfo(path).Length;
                if (high > cap)
                {
                    Note("[report] " + Path.GetFileName(path) + " is " + Size(high) + " - does not fit whole and cannot be trimmed, skipping");
                    return;
                }
                var data = Read(path, cap);
                if (data == null) return;
                Put(zip, name, data);
            }
            catch (Exception e) { Note("[report] file " + name + ": " + e.Message); }
        }

        private static void Tail(ZipArchive zip, string path, string name, long cap, bool engine = false)
        {
            try
            {
                if (string.IsNullOrEmpty(path) || !File.Exists(path)) return;
                using (var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                {
                    long from = Math.Max(0L, file.Length - cap);
                    file.Seek(from, SeekOrigin.Begin);
                    var buf = new byte[file.Length - from];
                    int got = file.Read(buf, 0, buf.Length);
                    if (engine) Put(zip, name, LogMask.Clean(buf, got, from > 0));
                    else Put(zip, name, buf, got);
                }
            }
            catch (Exception e) { Note("[report] log " + name + ": " + e.Message); }
        }

        private static List<string> Latest(string dir, string mask, int count)
        {
            var got = new List<string>();
            try
            {
                if (!Directory.Exists(dir)) return got;
                var all = new List<string>(Directory.GetFiles(dir, mask));
                all.Sort((a, b) => File.GetLastWriteTimeUtc(b).CompareTo(File.GetLastWriteTimeUtc(a)));
                for (int i = 0; i < all.Count && i < count; i++) got.Add(all[i]);
            }
            catch (Exception e) { Note("[report] folder " + dir + ": " + e.Message); }
            return got;
        }

        private static string Badge()
        {
            string mod = Mod.Instance != null ? Mod.Instance.Info.Metadata.Name : "New Age QoL";
            return mod + " " + Plugin.Version;
        }

        private static string Who()
        {
            string login = GameState.MyLogin();
            return (login.Length > 0 ? login + " — " : "") + Badge();
        }

        private static string Facts()
        {
            var box = new StringBuilder();
            try
            {
                box.Append("мод: ").Append(Who()).Append("\r\n");
                box.Append("игра: ").Append(Application.version).Append(", Unity ").Append(Application.unityVersion).Append("\r\n");
                box.Append("экран: ").Append(Screen.width).Append('×').Append(Screen.height)
                   .Append(Screen.fullScreen ? ", во весь экран" : ", в окне").Append("\r\n");
                box.Append("время: ").Append(DateTime.UtcNow.ToString("dd.MM.yyyy HH:mm:ss", System.Globalization.CultureInfo.InvariantCulture))
                   .Append(" UTC, по Киеву ").Append(Kyiv.Now.ToString("HH:mm:ss", System.Globalization.CultureInfo.InvariantCulture)).Append("\r\n");
                try
                {
                    var user = Controllers.User;
                    if (user != null)
                        box.Append("персонаж: ").Append(user.UserInfo != null ? user.UserInfo.Login : "?")
                           .Append(" (").Append(user.UserInfo != null ? user.UserInfo.UserId : 0).Append(')')
                           .Append(", локация ").Append(user.CurrentLocationId).Append(", карта ").Append(user.MapId).Append("\r\n");
                }
                catch (System.Exception slip) { Journal.Slip("[Report]", slip); }
                box.Append("в бою: ").Append(GameState.InCombat() ? "да" : "нет").Append("\r\n");
                box.Append("вложений: ").Append(Files.Count).Append("\r\n");
                box.Append("плагины: ").Append(Plugins()).Append("\r\n");
                box.Append("\r\nНастройки и пароли в отчёт не кладутся.\r\n");
            }
            catch (Exception e) { box.Append("сведения собрать не вышло: ").Append(e.Message); }
            return box.ToString();
        }

        private static string Plugins()
        {
            try
            {
                var names = new List<string>();
                foreach (var path in Directory.GetFiles(Paths.PluginPath, "*.dll", SearchOption.AllDirectories))
                    names.Add(Path.GetFileName(path));
                names.Sort(StringComparer.OrdinalIgnoreCase);
                return string.Join(", ", names.ToArray());
            }
            catch { return "?"; }
        }
    }
}
