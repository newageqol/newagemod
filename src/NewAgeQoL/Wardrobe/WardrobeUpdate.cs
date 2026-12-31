using System;
using System.IO;
using System.IO.Compression;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

namespace NewAgeQoL
{
    internal static class WardrobeUpdate
    {
        internal const string BaseUrl = "https://raw.githubusercontent.com/newageqol/newagemod/main/data/wardrobe.txt";

        internal static bool Busy;
        internal static string Status = "";

        internal sealed class Reply
        {
            internal string Body = "";
            internal string Error = "";
            internal string Tag = "";
            internal long Code;
        }

        private static bool _autoTried;

        internal static void Again() => _autoTried = false;

        internal static void Auto(bool need)
        {
            if (Busy || _autoTried) return;
            bool stale = true;
            try
            {
                string file = WardrobeData.CacheFile;
                stale = !WardrobeCheck.Passed || !File.Exists(file) || (DateTime.Now - File.GetLastWriteTime(file)).TotalDays >= 3 || WardrobeData.Unnumbered;
            }
            catch (System.Exception slip) { Journal.Slip("[WardrobeUpdate]", slip); }
            if (!need && !stale) return;
            _autoTried = true;
            Journal.Trace("[wardrobe] updating the base on my own: " + (need ? "manikin has items not in the base" : "not checked since login or older than three days"));
            Start();
        }

        internal static void Start()
        {
            if (Busy) return;
            if (Mod.Instance == null) { Status = Lang.T("мод ещё не готов"); return; }
            Busy = true;
            Status = Lang.T("Обновляю вещи…");
            _ = Run();
        }

        private static async Awaitable Run()
        {
            try { await Work(); }
            catch (Exception e)
            {
                await Awaitable.MainThreadAsync();
                Fail(Lang.F("вещи не разобрались: {0}", e.Message));
            }
        }

        private static async Awaitable Work()
        {
            Status = Lang.T("Качаю базу вещей");
            var db = await Get(BaseUrl + "?t=" + DateTime.UtcNow.Ticks);
            string baseText = db.Code == 200 && string.IsNullOrEmpty(db.Error) && db.Body.IndexOf("\nI\t", StringComparison.Ordinal) >= 0 ? db.Body : null;
            if (baseText == null)
            {
                Journal.Warn("[wardrobe] item base not received: " + Why(db));
                if (WardrobeData.Current == null)
                {
                    Fail(Lang.F("база вещей не скачалась ({0})", Why(db)));
                    return;
                }
                Done(Lang.T("Вещей ") + WardrobeData.Things.Count + Lang.T(". Базу скачать не вышло, оставлена прежняя"));
                return;
            }

            int was = WardrobeData.Things.Count;
            if (WardrobeData.Current != null && WardrobeCheck.Weigh(WardrobeData.Current, baseText) == WardrobeCheck.Verdict.Older)
            {
                WardrobeCheck.Passed = true;
                Journal.Trace("[wardrobe] base on GitHub is older than mine, keeping mine");
                Done(Lang.T("Вещей ") + was + Lang.T(", новых нет"));
                return;
            }
            if (!WardrobeData.Apply(baseText, Lang.T("база") + ", " + DateTime.Now.ToString("dd.MM.yyyy")))
            {
                Fail(Lang.T("вещей пришло слишком мало, оставил прежние"));
                return;
            }
            WardrobeCheck.Keep(baseText, db.Tag);
            WardrobeCheck.Passed = true;

            int now = WardrobeData.Things.Count;
            var status = new StringBuilder(Lang.T("Вещей ")).Append(now);
            if (was > 0 && now > was) status.Append(Lang.T(", новых ")).Append(now - was);
            else if (was > 0 && now == was) status.Append(Lang.T(", новых нет"));
            Done(status.ToString());
        }

        private static void Done(string text)
        {
            Status = text;
            Journal.Trace("[wardrobe] " + Status);
            Busy = false;
            Wardrobe.Reloaded();
        }

        private static void Fail(string text)
        {
            Status = Lang.F("Не обновилось: {0}", text);
            Journal.Warn("[wardrobe] " + Status);
            Busy = false;
            Wardrobe.Reloaded();
        }

        internal static string Why(Reply reply) => reply.Error.Length > 0 ? reply.Error : Lang.F("код {0}", reply.Code);

        internal static async Awaitable<Reply> Get(string url, string tag = null)
        {
            using (var req = UnityWebRequest.Get(url))
            {
                req.timeout = 90;
                Head(req, "User-Agent", "Mozilla/5.0 NewAgeQoL");
                Head(req, "Accept-Encoding", "gzip");
                if (!string.IsNullOrEmpty(tag)) Head(req, "If-None-Match", tag);
                await req.SendWebRequest();
                var reply = new Reply { Code = req.responseCode, Error = req.error ?? "", Tag = req.GetResponseHeader("ETag") ?? "" };
                var handler = req.downloadHandler;
                reply.Body = handler == null ? "" : Unpack(handler.data);
                return reply;
            }
        }

        private static void Head(UnityWebRequest req, string name, string value)
        {
            try { req.SetRequestHeader(name, value); }
            catch (Exception e) { Journal.Caught("[wardrobe] header " + name + ": " + e.Message); }
        }

        private static string Unpack(byte[] data)
        {
            if (data == null || data.Length == 0) return "";
            if (data.Length > 2 && data[0] == 0x1f && data[1] == 0x8b)
            {
                using (var src = new MemoryStream(data))
                using (var gz = new GZipStream(src, CompressionMode.Decompress))
                using (var dst = new MemoryStream())
                {
                    gz.CopyTo(dst);
                    return Encoding.UTF8.GetString(dst.ToArray());
                }
            }
            return Encoding.UTF8.GetString(data);
        }
    }
}
