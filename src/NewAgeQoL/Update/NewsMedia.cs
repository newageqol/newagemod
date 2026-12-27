using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.UI;

namespace NewAgeQoL
{
    internal static class NewsMedia
    {
        private const string Home = "https://github.com/newageqol/newagemod/releases/download/news/";
        private const string ListName = "manifest.txt";
        private const string Dir = "News/";
        private const float Again = 120f;
        private const long Heaviest = 16L * 1024L * 1024L;

        private sealed class Item
        {
            internal long Size;
            internal string Sha;
            internal string Asset;
        }

        private static Dictionary<string, Item> _list;
        private static bool _asking;
        private static float _failedAt = -1000f;
        private static readonly Dictionary<string, List<Action<byte[]>>> Waiting = new Dictionary<string, List<Action<byte[]>>>(StringComparer.OrdinalIgnoreCase);
        private static readonly Dictionary<string, byte[]> Got = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase);

        private static string Folder => Path.Combine(Path.Combine(BepInEx.Paths.CachePath, "NewAgeQoL"), "news");

        internal static bool Fits(string name) =>
            !string.IsNullOrEmpty(name) && Regex.IsMatch(name, @"^[A-Za-z0-9_][A-Za-z0-9._-]{0,119}$") && !name.Contains("..");

        internal static void Want(string name, Action<byte[]> done)
        {
            if (!Fits(name) || Mod.Instance == null) { done(null); return; }
            byte[] have;
            if (Got.TryGetValue(name, out have)) { done(have); return; }
            List<Action<byte[]>> queue;
            if (Waiting.TryGetValue(name, out queue)) { queue.Add(done); return; }
            Waiting[name] = new List<Action<byte[]>> { done };
            Mod.Instance.StartCoroutine(Load(name));
        }

        private static IEnumerator Load(string name)
        {
            while (_asking) yield return null;
            if (_list == null && Time.unscaledTime - _failedAt > Again)
            {
                _asking = true;
                yield return Ask();
                _asking = false;
            }
            Item item = null;
            if (_list != null && !_list.TryGetValue(name, out item)) Journal.Trace("[news] " + name + " is not in the list of the news release");
            string path = Path.Combine(Folder, name);
            byte[] disk = ReadDisk(path);
            byte[] data = null;
            if (disk != null && (item == null || Sha(disk) == item.Sha)) data = disk;
            else if (item != null)
            {
                var request = UnityWebRequest.Get(Home + item.Asset);
                request.SetRequestHeader("User-Agent", "NewAgeQoL");
                request.timeout = 90;
                yield return request.SendWebRequest();
                byte[] got = string.IsNullOrEmpty(request.error) && request.responseCode == 200 ? request.downloadHandler.data : null;
                string error = request.error ?? "code " + request.responseCode;
                request.Dispose();
                if (got == null) Journal.Log?.LogInfo("[news] " + name + " did not download: " + error);
                else if (got.LongLength != item.Size || Sha(got) != item.Sha) Journal.Warn("[news] " + name + " came broken: " + got.LongLength + " bytes");
                else
                {
                    data = got;
                    try
                    {
                        Directory.CreateDirectory(Folder);
                        File.WriteAllBytes(path, got);
                    }
                    catch (Exception e) { Journal.Caught("[news] " + name + " was not saved: " + e.Message); }
                    Journal.Trace("[news] " + name + " downloaded, " + got.Length + " bytes");
                }
            }
            if (data != null) Got[name] = data;
            List<Action<byte[]>> queue;
            if (!Waiting.TryGetValue(name, out queue)) yield break;
            Waiting.Remove(name);
            foreach (var done in queue)
            {
                try { done(data); }
                catch (Exception e) { Journal.Caught("[news] showing " + name + ": " + e.Message); }
            }
        }

        private static IEnumerator Ask()
        {
            byte[] list = null, signature = null;
            yield return Fetch(ListName, d => list = d);
            if (list != null) yield return Fetch(ListName + ".sig", d => signature = d);
            if (list == null || !Sign.Valid(list, signature))
            {
                _failedAt = Time.unscaledTime;
                Journal.Log?.LogInfo("[news] list " + (list == null ? "unavailable" : "rejected: signature does not match"));
                yield break;
            }
            var parsed = new Dictionary<string, Item>(StringComparer.OrdinalIgnoreCase);
            foreach (var raw in Encoding.UTF8.GetString(list).Split('\n'))
            {
                var p = raw.Trim().Split(' ');
                long size;
                if (p.Length < 4 || !p[0].StartsWith(Dir, StringComparison.OrdinalIgnoreCase) || !long.TryParse(p[1], out size)) continue;
                string name = p[0].Substring(Dir.Length);
                if (!Fits(name) || size <= 0 || size > Heaviest || !Regex.IsMatch(p[2], "^[0-9a-f]{64}$") || !Regex.IsMatch(p[3], "^[A-Za-z0-9._-]{1,200}$")) continue;
                parsed[name] = new Item { Size = size, Sha = p[2], Asset = p[3] };
            }
            _list = parsed;
            Journal.Trace("[news] list: " + parsed.Count + " files");
        }

        private static IEnumerator Fetch(string name, Action<byte[]> done)
        {
            var request = UnityWebRequest.Get(Home + name + "?t=" + DateTime.UtcNow.Ticks);
            request.SetRequestHeader("User-Agent", "NewAgeQoL");
            request.timeout = 15;
            yield return request.SendWebRequest();
            byte[] data = string.IsNullOrEmpty(request.error) && request.responseCode == 200 ? request.downloadHandler.data : null;
            request.Dispose();
            done(data);
        }

        private static byte[] ReadDisk(string path)
        {
            try { return File.Exists(path) ? File.ReadAllBytes(path) : null; }
            catch { return null; }
        }

        private static string Sha(byte[] data)
        {
            using (var sha = SHA256.Create())
            {
                var sb = new StringBuilder(64);
                foreach (var b in sha.ComputeHash(data)) sb.Append(b.ToString("x2"));
                return sb.ToString();
            }
        }
    }

    internal sealed class NewsPicture : MonoBehaviour
    {
        internal RawImage Image;
        internal LayoutElement Box;
        internal Text Note;
        internal float Widest;

        private GifMovie _movie;
        private Texture2D _texture;
        private float _left;

        internal void Show(byte[] data)
        {
            if (this == null) return;
            try
            {
                if (data != null && data.Length > 3 && data[0] == 'G' && data[1] == 'I' && data[2] == 'F')
                {
                    _movie = GifMovie.Read(data);
                    if (_movie != null)
                    {
                        _texture = _movie.MakeTexture();
                        _left = 0.1f;
                    }
                }
                else if (data != null)
                {
                    var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                    if (ImageConversion.LoadImage(texture, data, false)) _texture = texture;
                    else Destroy(texture);
                }
            }
            catch (Exception e) { Journal.Caught("[news] picture: " + e.Message); }
            if (_texture == null)
            {
                _movie = null;
                if (Note != null) Note.text = Lang.T("картинка не загрузилась");
                return;
            }
            _texture.wrapMode = TextureWrapMode.Clamp;
            float scale = Mathf.Min(1f, Widest / _texture.width);
            Box.preferredWidth = Mathf.Round(_texture.width * scale);
            Box.preferredHeight = Mathf.Round(_texture.height * scale);
            Image.texture = _texture;
            Image.color = Color.white;
            if (Note != null) Note.gameObject.SetActive(false);
        }

        private void Update()
        {
            if (_movie == null || _texture == null || _movie.Count < 2) return;
            _left -= Time.unscaledDeltaTime;
            if (_left > 0f) return;
            float delay = 0.1f;
            try { delay = _movie.Next(_texture); }
            catch (Exception e)
            {
                Journal.Caught("[news] animation: " + e.Message);
                _movie = null;
                return;
            }
            _left = _left < -1f ? delay : _left + delay;
        }

        private void OnDestroy()
        {
            if (_texture != null) Destroy(_texture);
            _texture = null;
            _movie = null;
        }
    }
}
