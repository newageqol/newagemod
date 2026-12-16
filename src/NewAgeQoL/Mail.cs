using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using BepInEx.Configuration;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Networking;
using UnityEngine.UI;

namespace NewAgeQoL
{
    internal static class Mail
    {
        private const string Mark = "newage-mail 1";
        private const float PanelW = 560f;
        private const float PanelH = 600f;
        private const float MinW = 420f;
        private const float MinH = 340f;
        private const float GripH = 12f;
        private const float TopH = 42f;
        private const float LineH = 38f;
        private const float MostH = 118f;
        private const float Knob = 30f;
        private const float Side = 12f;
        private const float Icon = 52f;
        private const float Every = 60f;
        private const float OpenEvery = 5f;
        private const float ShownEvery = 10f;
        private const int Most = 1000;
        private const long Fresh = 7L * 24L * 3600L;

        internal static string Version = Plugin.Version;

        private sealed class Letter
        {
            internal int Id;
            internal bool Dev;
            internal long At;
            internal string Text;
        }

        private static ConfigEntry<string> _box;
        private static ConfigEntry<int> _seen;
        private static ConfigEntry<float> _wide;
        private static ConfigEntry<float> _high;
        private static readonly List<Letter> Letters = new List<Letter>();
        private static int _last;
        private static int _told;
        private static int _wiped = -1;
        private static bool _loaded;
        private static bool _busy;
        private static bool _sending;
        private static float _askAt;

        private static GameObject _iconCanvas;
        private static RectTransform _iconRt;
        private static Image _iconBack;
        private static Image _iconPic;
        private static GameObject _badgeGo;
        private static Text _badge;
        private static Sprite _envelope;

        private static GameObject _canvasGo;
        private static GameObject _panelGo;
        private static RectTransform _content;
        private static ScrollRect _scroll;
        private static InputField _field;
        private static RectTransform _fieldRt;
        private static RectTransform _scrollRt;
        private static float _fieldH = -1f;
        private static Sprite _plane;
        private static Text _state;
        private static int _drawn = -1;
        private static bool _drawnLoaded;

        private static void Bind()
        {
            var home = Plugin.Instance != null ? Plugin.Instance.Config : null;
            if (home == null) return;
            if (_box == null)
                _box = home.Bind("Report", "Box", "",
                    "Ящик для переписки с разработчиком мода. Заводится сам, по нему мод забирает письма разработчика.");
            if (_seen == null)
                _seen = home.Bind("Report", "MailSeen", 0, "Последнее прочитанное письмо разработчика.");
            if (_wide == null)
                _wide = home.Bind("Report", "MailWidth", PanelW, "Ширина окна переписки.");
            if (_high == null)
                _high = home.Bind("Report", "MailHeight", PanelH, "Высота окна переписки.");
        }

        private static void SaveSize()
        {
            if (_panelGo == null) return;
            Bind();
            var size = ((RectTransform)_panelGo.transform).sizeDelta;
            if (_wide != null) _wide.Value = Mathf.Round(size.x);
            if (_high != null) _high.Value = Mathf.Round(size.y);
            _drawn = -1;
            Draw();
        }

        private static RectTransform Grip(Transform host, Canvas canvas, RectTransform panel, bool side)
        {
            var go = new GameObject(side ? "gripSide" : "grip", typeof(RectTransform), typeof(Image), typeof(DragResize));
            go.transform.SetParent(host, false);
            var rt = (RectTransform)go.transform;
            if (side)
                OnlineWindow.Place(rt, new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(1f, 0.5f), new Vector2(-GripH, GripH), new Vector2(0f, -TopH));
            else
                OnlineWindow.Place(rt, Vector2.zero, new Vector2(1f, 0f), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(0f, GripH));
            go.GetComponent<Image>().color = new Color(1f, 1f, 1f, 0.03f);
            var sizer = go.GetComponent<DragResize>();
            sizer.Target = panel;
            sizer.Canvas = canvas;
            sizer.Min = side ? 0f : MinH;
            sizer.MinWide = side ? MinW : 0f;
            sizer.OnDone = SaveSize;
            var mark = OnlineWindow.Label(go.transform, side ? "•\n•\n•" : "• • •", 10, FontStyle.Bold, WardrobeLook.Faint);
            OnlineWindow.Place(mark.rectTransform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            mark.alignment = TextAnchor.MiddleCenter;
            mark.verticalOverflow = VerticalWrapMode.Overflow;
            mark.horizontalOverflow = HorizontalWrapMode.Overflow;
            mark.raycastTarget = false;
            return rt;
        }

        private static bool Valid(string box)
        {
            if (box == null || box.Length != 32) return false;
            foreach (char c in box)
                if (!(c >= '0' && c <= '9') && !(c >= 'a' && c <= 'f')) return false;
            return true;
        }

        private static string Stored()
        {
            Bind();
            string box = _box != null ? (_box.Value ?? "").Trim() : "";
            return Valid(box) ? box : "";
        }

        internal static string Box
        {
            get
            {
                string box = Stored();
                if (box.Length > 0 || _box == null) return box;
                box = Guid.NewGuid().ToString("N");
                _box.Value = box;
                return box;
            }
        }

        internal static void Wake() => _askAt = 0f;

        internal static string Where(string tail = "/mail")
        {
            string url = Report.Address;
            if (!url.StartsWith("http", StringComparison.OrdinalIgnoreCase)) return "";
            int at = url.LastIndexOf("/report", StringComparison.OrdinalIgnoreCase);
            if (at < 0 || at + 7 != url.TrimEnd('/').Length) return "";
            return url.Substring(0, at) + tail;
        }

        private static int Unread()
        {
            int seen = _seen != null ? _seen.Value : 0;
            int n = 0;
            foreach (var one in Letters) if (one.Dev && one.Id > seen) n++;
            return n;
        }

        private static bool Recent()
        {
            long now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            foreach (var one in Letters) if (one.Dev && now - one.At < Fresh) return true;
            return false;
        }

        internal static void Tick()
        {
            try
            {
                if (!SideButtons.InWorld())
                {
                    DropIcon();
                    if (_panelGo != null) Close();
                    return;
                }
                string box = Box;
                if (box.Length == 0) { DropIcon(); return; }

                float now = Time.unscaledTime;
                if (!_busy && now >= _askAt && Plugin.Instance != null)
                {
                    string url = Where();
                    if (url.Length == 0) _askAt = now + Every;
                    else
                    {
                        _busy = true;
                        Plugin.Instance.StartCoroutine(Fetch(url, box));
                    }
                }

                if (_panelGo != null)
                {
                    Draw();
                    DropIcon();
                    return;
                }
                bool want = _loaded && !SideButtons.InCombat() && (Unread() > 0 || Recent());
                if (!want) { DropIcon(); return; }
                if (_iconCanvas == null)
                {
                    BuildIcon();
                    _askAt = Mathf.Min(_askAt, now + ShownEvery);
                }
                PlaceIcon();
                Blink(now);
            }
            catch (Exception e) { Plugin.Caught("[mail] " + e.Message); DropIcon(); }
        }

        private static IEnumerator Fetch(string url, string box)
        {
            string who = "";
            try { who = Controllers.User?.UserInfo?.Login ?? ""; }
            catch (System.Exception slip) { Plugin.Slip("[Mail]", slip); }
            int read = _seen != null ? _seen.Value : 0;
            var req = UnityWebRequest.Get(url + "?box=" + box + "&after=" + _last + "&read=" + read + "&who=" + Uri.EscapeDataString(who) + "&v=" + Version +(Chars.Who > 0 ? "&id=" + Chars.Who : ""));
            req.timeout = 15;
            req.redirectLimit = 0;
            req.SetRequestHeader("User-Agent", "NewAgeQoL");
            yield return req.SendWebRequest();
            string body = req.downloadHandler == null ? "" : req.downloadHandler.text ?? "";
            long code = req.responseCode;
            req.Dispose();
            try
            {
                if (body.StartsWith(Mark, StringComparison.Ordinal)) Take(body);
                else Plugin.Trace("[mail] server answered " + code);
            }
            catch (Exception e) { Plugin.Caught("[mail] answer: " + e.Message); }
            _busy = false;
            _askAt = Time.unscaledTime + (_panelGo != null ? OpenEvery : _iconCanvas != null ? ShownEvery : Every);
        }

        private static void Take(string body)
        {
            bool first = !_loaded;
            _loaded = true;
            int fresh = 0;
            foreach (var raw in body.Split('\n'))
            {
                var bits = raw.TrimEnd('\r').Split(new[] { '\t' }, 5);
                if (bits.Length >= 2 && bits[0] == "c")
                {
                    int wiped;
                    if (int.TryParse(bits[1], out wiped))
                    {
                        if (_wiped >= 0 && wiped != _wiped) Wipe();
                        _wiped = wiped;
                    }
                    continue;
                }
                if (bits.Length < 5 || bits[0] != "m") continue;
                int id;
                long at;
                if (!int.TryParse(bits[1], out id) || id <= _last) continue;
                long.TryParse(bits[3], out at);
                var one = new Letter { Id = id, Dev = bits[2] == "dev", At = at, Text = Unflat(bits[4]) };
                Letters.Add(one);
                _last = id;
                if (one.Dev && id > _told) { _told = id; fresh++; }
            }
            if (_panelGo != null) { Read(); return; }
            int unread = Unread();
            if (fresh > 0 && unread > 0)
            {
                Plugin.Log?.LogInfo("[mail] letters from the developer: " + unread + " unread");
                Notice.Show(first ? Lang.T("Есть письмо от naqol — конверт слева внизу") : Lang.T("Новое письмо от naqol — конверт слева внизу"), 6f);
            }
        }

        private static void Wipe()
        {
            Letters.Clear();
            _drawn = -1;
            Plugin.Trace("[mail] conversation cleared by the developer");
        }

        private static string Unflat(string text)
        {
            if (text.IndexOf('\\') < 0) return text;
            var box = new StringBuilder(text.Length);
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                if (c == '\\' && i + 1 < text.Length)
                {
                    char next = text[++i];
                    box.Append(next == 'n' ? '\n' : next);
                }
                else box.Append(c);
            }
            return box.ToString();
        }

        private static void Read()
        {
            if (_seen == null) return;
            int top = _seen.Value;
            foreach (var one in Letters) if (one.Dev && one.Id > top) top = one.Id;
            if (top != _seen.Value) _seen.Value = top;
        }

        private static void BuildIcon()
        {
            _iconCanvas = new GameObject("QoLMailIcon", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            Curtain.Stage(_iconCanvas);
            UnityEngine.Object.DontDestroyOnLoad(_iconCanvas);
            var canvas = _iconCanvas.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 252;
            var scaler = _iconCanvas.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 1f;
            UiScale.Own(scaler);

            var go = new GameObject("envelope", typeof(RectTransform), typeof(Image), typeof(Outline), typeof(Button));
            go.transform.SetParent(_iconCanvas.transform, false);
            _iconRt = (RectTransform)go.transform;
            _iconRt.anchorMin = _iconRt.anchorMax = Vector2.zero;
            _iconRt.pivot = Vector2.zero;
            _iconRt.sizeDelta = new Vector2(Icon, Icon);
            _iconBack = go.GetComponent<Image>();
            _iconBack.sprite = OnlineWindow.Rounded(12);
            _iconBack.type = Image.Type.Sliced;
            _iconBack.color = WardrobeLook.Window;
            var edge = go.GetComponent<Outline>();
            edge.effectColor = WardrobeLook.Accent;
            edge.effectDistance = new Vector2(1f, -1f);
            var button = go.GetComponent<Button>();
            button.targetGraphic = _iconBack;
            button.onClick.AddListener(Open);

            var picGo = new GameObject("pic", typeof(RectTransform), typeof(Image));
            picGo.transform.SetParent(go.transform, false);
            OnlineWindow.Place((RectTransform)picGo.transform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), new Vector2(10f, 13f), new Vector2(-10f, -13f));
            _iconPic = picGo.GetComponent<Image>();
            _iconPic.sprite = Envelope();
            _iconPic.raycastTarget = false;
            _iconPic.color = WardrobeLook.Bright;

            _badgeGo = new GameObject("badge", typeof(RectTransform), typeof(Image));
            _badgeGo.transform.SetParent(go.transform, false);
            var brt = (RectTransform)_badgeGo.transform;
            brt.anchorMin = brt.anchorMax = new Vector2(1f, 1f);
            brt.pivot = new Vector2(0.5f, 0.5f);
            brt.sizeDelta = new Vector2(20f, 20f);
            brt.anchoredPosition = new Vector2(-4f, -4f);
            var bimg = _badgeGo.GetComponent<Image>();
            bimg.sprite = OnlineWindow.Rounded(10);
            bimg.type = Image.Type.Sliced;
            bimg.color = WardrobeLook.Danger;
            bimg.raycastTarget = false;
            _badge = OnlineWindow.Label(_badgeGo.transform, "", 12, FontStyle.Bold, WardrobeLook.DangerText);
            _badge.alignment = TextAnchor.MiddleCenter;
            _badge.raycastTarget = false;
            OnlineWindow.Place(_badge.rectTransform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(0f, 1f));

            Plugin.Trace("[mail] envelope shown");
        }

        private static void PlaceIcon()
        {
            var area = (RectTransform)_iconCanvas.transform;
            float k = area.rect.height / Mathf.Max(1f, Screen.height);
            float x = 14f, y = 14f;
            if (ChatDock.Active && ChatDock.LeftPixels * k < Icon + 28f) y = ChatDock.PanelPixels * k + 10f;
            var at = new Vector2(x, y);
            if (_iconRt.anchoredPosition != at) _iconRt.anchoredPosition = at;
        }

        private static void Blink(float now)
        {
            int unread = Unread();
            bool on = unread > 0;
            if (_badgeGo.activeSelf != on) _badgeGo.SetActive(on);
            string count = unread > 9 ? "9+" : unread.ToString();
            if (on && _badge.text != count) _badge.text = count;
            float wave = on ? 0.5f + 0.5f * Mathf.Sin(now * 5f) : 0f;
            _iconBack.color = Color.Lerp(WardrobeLook.Window, WardrobeLook.Accent, wave);
            _iconPic.color = Color.Lerp(WardrobeLook.Bright, WardrobeLook.OnAccent, wave);
        }

        private static Sprite Envelope()
        {
            if (_envelope != null && _envelope.texture != null) return _envelope;
            const int w = 64, h = 46;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[w * h];
            const float line = 2.6f;
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float fx = x + 0.5f, fy = y + 0.5f;
                float frame = Mathf.Min(Mathf.Min(fx, w - fx), Mathf.Min(fy, h - fy));
                float d = frame;
                float top = h - fy;
                float flap = Mathf.Abs(top - (w * 0.5f - Mathf.Abs(fx - w * 0.5f)) * (h * 0.62f) / (w * 0.5f));
                if (top <= h * 0.62f + line) d = Mathf.Min(d, flap * 0.8f);
                float a = Mathf.Clamp01(line - d + 0.5f);
                px[y * w + x] = new Color32(255, 255, 255, (byte)(a * 255f));
            }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            tex.hideFlags = HideFlags.HideAndDontSave;
            _envelope = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f);
            _envelope.hideFlags = HideFlags.HideAndDontSave;
            return _envelope;
        }

        private static void DropIcon()
        {
            if (_iconCanvas == null) return;
            UnityEngine.Object.Destroy(_iconCanvas);
            _iconCanvas = null;
            _iconRt = null;
            _iconBack = null;
            _iconPic = null;
            _badgeGo = null;
            _badge = null;
        }

        internal static void Open()
        {
            if (_panelGo != null) { Close(); return; }
            if (Box.Length == 0) return;
            try
            {
                try { Report.Close(); } catch { }
                Build();
                _drawn = -1;
                Draw();
                Read();
                Wake();
                Focus();
            }
            catch (Exception e) { Plugin.Warn("[mail] window: " + e.Message); Close(); }
        }

        internal static bool EscapeClose()
        {
            if (_panelGo == null) return false;
            Close();
            return true;
        }

        internal static void Close()
        {
            try
            {
                if (_panelGo != null) UnityEngine.Object.Destroy(_panelGo);
                if (_canvasGo != null) CanvasFactory.ReleaseCanvas(ECanvasType.UserMenuWindow, _canvasGo);
            }
            catch { if (_canvasGo != null) UnityEngine.Object.Destroy(_canvasGo); }
            _canvasGo = null;
            _panelGo = null;
            _content = null;
            _scroll = null;
            _field = null;
            _fieldRt = null;
            _scrollRt = null;
            _fieldH = -1f;
            _state = null;
            _drawn = -1;
            _askAt = Mathf.Min(_askAt, Time.unscaledTime + Every);
        }

        private static void Build()
        {
            Close();
            var canvas = CanvasFactory.GenerateCanvas(ECanvasType.UserMenuWindow);
            _canvasGo = canvas.gameObject;

            _panelGo = new GameObject("QoLMail", typeof(RectTransform), typeof(Image), typeof(Outline));
            _panelGo.transform.SetParent(canvas.transform, false);
            var panel = (RectTransform)_panelGo.transform;
            Bind();
            var area = ((RectTransform)canvas.transform).rect;
            float w = _wide != null ? _wide.Value : PanelW;
            float h = _high != null ? _high.Value : PanelH;
            if (area.width > 100f) w = Mathf.Min(w, area.width - 20f);
            if (area.height > 100f) h = Mathf.Min(h, area.height - 20f);
            w = Mathf.Max(MinW, w);
            h = Mathf.Max(MinH, h);
            panel.anchorMin = panel.anchorMax = new Vector2(0.5f, 0.5f);
            panel.pivot = new Vector2(0.5f, 1f);
            panel.sizeDelta = new Vector2(w, h);
            panel.anchoredPosition = new Vector2(0f, h * 0.5f);
            var back = _panelGo.GetComponent<Image>();
            back.color = WardrobeLook.Window;
            back.sprite = OnlineWindow.Rounded(16);
            back.type = Image.Type.Sliced;
            var edge = _panelGo.GetComponent<Outline>();
            edge.effectColor = WardrobeLook.Edge;
            edge.effectDistance = new Vector2(1f, -1f);

            var dragGo = new GameObject("drag", typeof(RectTransform), typeof(Image), typeof(DragMove));
            dragGo.transform.SetParent(_panelGo.transform, false);
            OnlineWindow.Place((RectTransform)dragGo.transform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -TopH), Vector2.zero);
            dragGo.GetComponent<Image>().color = new Color(1f, 1f, 1f, 0f);
            var mover = dragGo.GetComponent<DragMove>();
            mover.Target = panel;
            mover.Canvas = canvas;

            var title = OnlineWindow.Label(_panelGo.transform, Lang.T("Переписка с naqol"), 16, FontStyle.Bold, WardrobeLook.Bright);
            OnlineWindow.Place(title.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(16f, -TopH), new Vector2(-190f, 0f));
            title.alignment = TextAnchor.MiddleLeft;
            title.raycastTarget = false;

            _state = OnlineWindow.Label(_panelGo.transform, "", 12, FontStyle.Normal, WardrobeLook.Faint);
            _state.alignment = TextAnchor.MiddleRight;
            _state.raycastTarget = false;
            OnlineWindow.Place(_state.rectTransform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(-190f, -TopH), new Vector2(-46f, 0f));

            Cross(_panelGo.transform);

            var lineGo = new GameObject("line", typeof(RectTransform), typeof(Image));
            lineGo.transform.SetParent(_panelGo.transform, false);
            OnlineWindow.Place((RectTransform)lineGo.transform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -TopH - 1f), new Vector2(0f, -TopH));
            var lineImg = lineGo.GetComponent<Image>();
            lineImg.color = WardrobeLook.Edge;
            lineImg.raycastTarget = false;

            var scrollGo = new GameObject("scroll", typeof(RectTransform), typeof(Image), typeof(ScrollRect), typeof(RectMask2D));
            scrollGo.transform.SetParent(_panelGo.transform, false);
            _scrollRt = (RectTransform)scrollGo.transform;
            OnlineWindow.Place(_scrollRt, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), new Vector2(Side, GripH + 4f + LineH + 8f), new Vector2(-Side, -TopH - 2f));
            scrollGo.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0f);
            _scroll = scrollGo.GetComponent<ScrollRect>();
            _scroll.horizontal = false;
            _scroll.movementType = ScrollRect.MovementType.Clamped;
            _scroll.scrollSensitivity = 28f;

            var contentGo = new GameObject("content", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
            contentGo.transform.SetParent(scrollGo.transform, false);
            _content = (RectTransform)contentGo.transform;
            _content.anchorMin = new Vector2(0f, 1f);
            _content.anchorMax = new Vector2(1f, 1f);
            _content.pivot = new Vector2(0.5f, 1f);
            _content.offsetMin = Vector2.zero;
            _content.offsetMax = Vector2.zero;
            var column = contentGo.GetComponent<VerticalLayoutGroup>();
            column.padding = new RectOffset(4, 4, 10, 10);
            column.spacing = 6f;
            column.childControlWidth = true;
            column.childControlHeight = true;
            column.childForceExpandWidth = true;
            column.childForceExpandHeight = false;
            var fit = contentGo.GetComponent<ContentSizeFitter>();
            fit.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            _scroll.content = _content;
            _scroll.viewport = _scrollRt;

            _field = Field(_panelGo.transform);
            _fieldRt = (RectTransform)_field.transform;
            _fieldH = -1f;
            Layout();

            Grip(_panelGo.transform, canvas, panel, false);
            Grip(_panelGo.transform, canvas, panel, true);

            _panelGo.AddComponent<MailKeys>();
        }

        private static void Cross(Transform host)
        {
            var go = new GameObject("close", typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(host, false);
            OnlineWindow.Place((RectTransform)go.transform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(-40f, -TopH + 6f), new Vector2(-8f, -6f));
            var back = go.GetComponent<Image>();
            back.sprite = OnlineWindow.Rounded(8);
            back.type = Image.Type.Sliced;
            back.color = Color.white;
            var press = go.GetComponent<Button>();
            press.targetGraphic = back;
            var tint = press.colors;
            tint.normalColor = new Color(1f, 1f, 1f, 0f);
            tint.highlightedColor = new Color(1f, 1f, 1f, 0.08f);
            tint.pressedColor = new Color(1f, 1f, 1f, 0.14f);
            tint.selectedColor = tint.normalColor;
            press.colors = tint;
            press.onClick.AddListener(Close);
            var mark = OnlineWindow.Label(go.transform, "×", 22, FontStyle.Normal, WardrobeLook.Label);
            OnlineWindow.Place(mark.rectTransform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(0f, 2f));
            mark.alignment = TextAnchor.MiddleCenter;
            mark.raycastTarget = false;
        }

        internal static void Layout()
        {
            if (_fieldRt == null || _scrollRt == null) return;
            float want = LineH;
            var t = _field != null ? _field.textComponent : null;
            float wide = t != null ? t.rectTransform.rect.width : 0f;
            if (t != null && wide > 20f && !string.IsNullOrEmpty(_field.text))
            {
                var rules = t.GetGenerationSettings(new Vector2(wide, 0f));
                float tall = t.cachedTextGeneratorForLayout.GetPreferredHeight(_field.text, rules) / Mathf.Max(0.01f, t.pixelsPerUnit);
                want = Mathf.Clamp(tall + 20f, LineH, MostH);
            }
            if (Mathf.Abs(want - _fieldH) < 0.5f) return;
            _fieldH = want;
            OnlineWindow.Place(_fieldRt, Vector2.zero, new Vector2(1f, 0f), new Vector2(0.5f, 0f),
                new Vector2(Side, GripH + 4f), new Vector2(-Side, GripH + 4f + want));
            _scrollRt.offsetMin = new Vector2(Side, GripH + 4f + want + 8f);
        }

        private static Sprite Plane()
        {
            if (_plane != null) return _plane;
            const int n = 32;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[n * n];
            var a = new Vector2(8f, 5f);
            var b = new Vector2(27f, 16f);
            var c = new Vector2(8f, 27f);
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    var p = new Vector2(x + 0.5f, y + 0.5f);
                    float d = Mathf.Min(Mathf.Min(Edge(a, b, p), Edge(b, c, p)), Edge(c, a, p));
                    byte alpha = (byte)(Mathf.Clamp01(d + 0.5f) * 255f);
                    px[y * n + x] = new Color32(255, 255, 255, alpha);
                }
            tex.SetPixels32(px);
            tex.Apply();
            _plane = Sprite.Create(tex, new Rect(0f, 0f, n, n), new Vector2(0.5f, 0.5f), 100f);
            return _plane;
        }

        private static float Edge(Vector2 from, Vector2 to, Vector2 p)
        {
            var dir = to - from;
            float len = dir.magnitude;
            if (len < 0.001f) return 0f;
            return (dir.x * (p.y - from.y) - dir.y * (p.x - from.x)) / len;
        }

        private static InputField Field(Transform host)
        {
            var go = new GameObject("text", typeof(RectTransform), typeof(Image), typeof(Outline), typeof(InputField));
            go.transform.SetParent(host, false);
            var back = go.GetComponent<Image>();
            back.color = WardrobeLook.Field;
            back.sprite = OnlineWindow.Rounded(12);
            back.type = Image.Type.Sliced;
            var edge = go.GetComponent<Outline>();
            edge.effectColor = WardrobeLook.FieldEdge;
            edge.effectDistance = new Vector2(1f, -1f);

            var text = OnlineWindow.Label(go.transform, "", 14, FontStyle.Normal, WardrobeLook.Bright);
            text.alignment = TextAnchor.UpperLeft;
            text.supportRichText = false;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Truncate;
            OnlineWindow.Place(text.rectTransform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), new Vector2(12f, 9f), new Vector2(-(Knob + 14f), -10f));

            var ph = OnlineWindow.Label(go.transform, Lang.T("Напиши ответ"), 14, FontStyle.Normal, WardrobeLook.Faint);
            ph.alignment = TextAnchor.UpperLeft;
            ph.horizontalOverflow = HorizontalWrapMode.Wrap;
            ph.raycastTarget = false;
            OnlineWindow.Place(ph.rectTransform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), new Vector2(12f, 9f), new Vector2(-(Knob + 14f), -10f));

            var input = go.GetComponent<InputField>();
            input.targetGraphic = back;
            input.transition = Selectable.Transition.None;
            input.textComponent = text;
            input.placeholder = ph;
            input.lineType = InputField.LineType.MultiLineSubmit;
            input.characterLimit = Most;
            input.caretColor = WardrobeLook.Bright;
            input.customCaretColor = true;
            input.selectionColor = new Color(WardrobeLook.Accent.r, WardrobeLook.Accent.g, WardrobeLook.Accent.b, 0.35f);

            var knobGo = new GameObject("send", typeof(RectTransform), typeof(Image), typeof(Button));
            knobGo.transform.SetParent(go.transform, false);
            OnlineWindow.Place((RectTransform)knobGo.transform, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f),
                new Vector2(-(Knob + 4f), 4f), new Vector2(-4f, 4f + Knob));
            var round = knobGo.GetComponent<Image>();
            round.sprite = OnlineWindow.Rounded(15);
            round.type = Image.Type.Sliced;
            round.color = WardrobeLook.Accent;
            var press = knobGo.GetComponent<Button>();
            press.targetGraphic = round;
            var tint = press.colors;
            tint.highlightedColor = new Color(1.12f, 1.12f, 1.12f, 1f);
            tint.pressedColor = new Color(0.85f, 0.85f, 0.85f, 1f);
            tint.selectedColor = tint.normalColor;
            press.colors = tint;
            press.onClick.AddListener(Send);
            ChatDock.SlowTip(knobGo, () => Lang.T("Отправить"));
            var arrowGo = new GameObject("arrow", typeof(RectTransform), typeof(Image));
            arrowGo.transform.SetParent(knobGo.transform, false);
            OnlineWindow.Place((RectTransform)arrowGo.transform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), new Vector2(8f, 7f), new Vector2(-6f, -7f));
            var arrow = arrowGo.GetComponent<Image>();
            arrow.sprite = Plane();
            arrow.color = WardrobeLook.OnAccent;
            arrow.preserveAspect = true;
            arrow.raycastTarget = false;
            return input;
        }

        internal static void Focus()
        {
            if (_field == null) return;
            try
            {
                if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(_field.gameObject);
                _field.ActivateInputField();
            }
            catch (Exception e) { Plugin.Caught("[mail] input field: " + e.Message); }
        }

        private static void Draw()
        {
            if (_content == null || (_drawn == Letters.Count && _drawnLoaded == _loaded)) return;
            _drawn = Letters.Count;
            _drawnLoaded = _loaded;
            for (int i = _content.childCount - 1; i >= 0; i--)
                UnityEngine.Object.Destroy(_content.GetChild(i).gameObject);
            if (Letters.Count == 0)
            {
                var none = OnlineWindow.Label(_content, _loaded ? Lang.T("Писем пока нет.") : Lang.T("Забираю письма…"), 13, FontStyle.Normal, WardrobeLook.Faint);
                none.alignment = TextAnchor.MiddleCenter;
                none.raycastTarget = false;
                none.gameObject.AddComponent<LayoutElement>().minHeight = 40f;
                return;
            }
            foreach (var one in Letters) Bubble(one);
            Canvas.ForceUpdateCanvases();
            if (_scroll != null) _scroll.verticalNormalizedPosition = 0f;
        }

        private static void Bubble(Letter one)
        {
            var row = new GameObject("letter", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            row.transform.SetParent(_content, false);
            var line = row.GetComponent<HorizontalLayoutGroup>();
            line.childAlignment = one.Dev ? TextAnchor.UpperLeft : TextAnchor.UpperRight;
            line.childControlWidth = true;
            line.childControlHeight = true;
            line.childForceExpandWidth = false;
            line.childForceExpandHeight = false;

            var cloud = new GameObject("bubble", typeof(RectTransform), typeof(Image), typeof(VerticalLayoutGroup));
            cloud.transform.SetParent(row.transform, false);
            var back = cloud.GetComponent<Image>();
            back.sprite = OnlineWindow.Rounded(12);
            back.type = Image.Type.Sliced;
            back.color = one.Dev ? WardrobeLook.Stage : WardrobeLook.Mix(WardrobeLook.Card, WardrobeLook.Accent, 0.24f);
            back.raycastTarget = false;
            var stack = cloud.GetComponent<VerticalLayoutGroup>();
            stack.padding = new RectOffset(12, 12, 7, 9);
            stack.spacing = 2f;
            stack.childControlWidth = true;
            stack.childControlHeight = true;
            stack.childForceExpandWidth = true;
            stack.childForceExpandHeight = false;

            var head = OnlineWindow.Label(cloud.transform, one.Dev ? "naqol  ·  " + When(one.At) : When(one.At), 11, FontStyle.Bold,
                one.Dev ? WardrobeLook.Accent : WardrobeLook.Faint);
            head.alignment = one.Dev ? TextAnchor.MiddleLeft : TextAnchor.MiddleRight;
            head.raycastTarget = false;
            head.horizontalOverflow = HorizontalWrapMode.Overflow;

            var body = OnlineWindow.Label(cloud.transform, Tidy(one.Text), 14, FontStyle.Normal, WardrobeLook.Bright);
            body.alignment = TextAnchor.UpperLeft;
            body.supportRichText = false;
            body.raycastTarget = false;
            body.lineSpacing = 1.05f;
            body.horizontalOverflow = HorizontalWrapMode.Wrap;
            body.verticalOverflow = VerticalWrapMode.Overflow;

            float wide = Mathf.Max(head.preferredWidth, body.preferredWidth) + 2f;
            float view = _scrollRt != null && _scrollRt.rect.width > 50f ? _scrollRt.rect.width
                : _panelGo != null ? ((RectTransform)_panelGo.transform).sizeDelta.x - Side * 2f : PanelW;
            var size = body.gameObject.AddComponent<LayoutElement>();
            size.preferredWidth = Mathf.Min(wide, Mathf.Max(200f, view * 0.76f - 24f));
        }

        private static string Tidy(string text)
        {
            if (string.IsNullOrEmpty(text)) return "";
            text = text.Replace("\r\n", "\n").Replace('\r', '\n');
            text = System.Text.RegularExpressions.Regex.Replace(text, "[ \t]+\n", "\n");
            text = System.Text.RegularExpressions.Regex.Replace(text, "\n{3,}", "\n\n");
            return text.Trim();
        }

        private static string When(long at)
        {
            if (at <= 0) return "";
            var game = Kyiv.From(DateTimeOffset.FromUnixTimeSeconds(at).UtcDateTime);
            var today = Kyiv.Now.Date;
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            return game.Date == today ? game.ToString("HH:mm", inv) : game.ToString("dd.MM HH:mm", inv);
        }

        internal static void Send()
        {
            if (_field == null || _sending || Plugin.Instance == null) return;
            string text = (_field.text ?? "").Trim();
            if (text.Length == 0) { Focus(); return; }
            string url = Where();
            string box = Stored();
            if (url.Length == 0 || box.Length == 0) { Say(Lang.T("Отправлять некуда: приёмник отчётов не настроен.")); return; }
            _sending = true;
            Say(Lang.T("Отправляю…"));
            Plugin.Instance.StartCoroutine(Post(url, box, text));
        }

        private static IEnumerator Post(string url, string box, string text)
        {
            var form = new WWWForm();
            form.AddField("box", box, Encoding.UTF8);
            form.AddField("text", text, Encoding.UTF8);
            var web = UnityWebRequest.Post(url, form);
            web.timeout = 30;
            web.redirectLimit = 0;
            web.SetRequestHeader("User-Agent", "NewAgeQoL");
            yield return web.SendWebRequest();
            long code = web.responseCode;
            string answer = web.downloadHandler != null ? web.downloadHandler.text ?? "" : "";
            web.Dispose();
            _sending = false;
            bool taken = code >= 200 && code < 300 && answer.Replace(" ", "").Contains("\"ok\":true");
            if (taken)
            {
                Plugin.Log?.LogInfo("[mail] letter sent, " + text.Length + " chars");
                if (_field != null && (_field.text ?? "").Trim() == text) _field.text = "";
                Say(Lang.T("Ушло."));
                Wake();
                Focus();
                yield break;
            }
            Plugin.Warn("[mail] letter not sent: code " + code);
            Say(code == 429 ? Lang.T("Слишком много писем за час, подожди немного.")
                : code == 404 ? Lang.T("Сервер ещё не знает этот ящик, попробуй через минуту.")
                : Lang.F("Не ушло ({0}), попробуй ещё раз.", code == 0 ? Lang.T("нет связи") : code.ToString()));
        }

        private static void Say(string text)
        {
            if (_state != null)
            {
                _state.text = text;
                _state.color = WardrobeLook.Label;
            }
        }
    }

    internal sealed class MailKeys : MonoBehaviour
    {
        private void Update()
        {
            Mail.Layout();
            if (!Input.GetKeyDown(KeyCode.Return) && !Input.GetKeyDown(KeyCode.KeypadEnter)) return;
            var picked = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
            if (picked == null || picked.transform.parent != transform || picked.GetComponent<InputField>() == null) return;
            Mail.Send();
        }
    }
}
