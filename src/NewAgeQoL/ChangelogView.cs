using System;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.UI;

namespace NewAgeQoL
{
    internal static class ChangelogView
    {
        private const float BestWide = 960f;
        private const float BestHigh = 820f;
        private static float Widest = 540f;

        internal static Vector2 Size(Canvas canvas)
        {
            var area = canvas.transform as RectTransform;
            float w = BestWide, h = BestHigh;
            if (area != null && area.rect.width > 100f && area.rect.height > 100f)
            {
                w = Mathf.Min(w, area.rect.width * 0.92f);
                h = Mathf.Min(h, area.rect.height * 0.92f);
            }
            w = Mathf.Max(640f, w);
            h = Mathf.Max(560f, h);
            Widest = Mathf.Floor(w - 98f);
            return new Vector2(w, h);
        }

        private static readonly Regex Strong = new Regex(@"\*\*(.+?)\*\*");
        private static readonly Regex Slant = new Regex(@"(?<![\*\w])\*(?=\S)(.+?)(?<=\S)\*(?![\*\w])");
        private static readonly Regex Marked = new Regex(@"==(?=\S)(.+?)(?<=\S)==");
        private static readonly Regex Painted = new Regex(@"\{#([0-9A-Fa-f]{6})\|(.+?)\}");

        internal static void Entry(Transform host, string version, string head, string[] lines, bool open, bool installed, bool pictures = true)
        {
            var headGo = new GameObject("head", typeof(RectTransform), typeof(Image), typeof(Button), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
            headGo.transform.SetParent(host, false);
            var himg = headGo.GetComponent<Image>();
            himg.color = new Color(1f, 1f, 1f, 0.05f);
            himg.sprite = OnlineWindow.Rounded(8);
            himg.type = Image.Type.Sliced;
            var hle = headGo.GetComponent<LayoutElement>();
            hle.minHeight = 38f;
            hle.preferredHeight = 38f;
            var hl = headGo.GetComponent<HorizontalLayoutGroup>();
            hl.padding = new RectOffset(12, 12, 0, 0);
            hl.spacing = 10f;
            hl.childAlignment = TextAnchor.MiddleLeft;
            hl.childControlWidth = true;
            hl.childControlHeight = true;
            hl.childForceExpandWidth = false;
            hl.childForceExpandHeight = true;

            string cap = string.IsNullOrEmpty(head) ? Lang.F("Версия {0}", version) : head;
            var title = OnlineWindow.Label(headGo.transform, cap, 19, FontStyle.Bold, WardrobeLook.Accent);
            title.alignment = TextAnchor.MiddleLeft;
            title.raycastTarget = false;
            title.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;

            if (installed)
            {
                var now = OnlineWindow.Label(headGo.transform, Lang.T("установлена"), 13, FontStyle.Normal, WardrobeLook.Good);
                now.alignment = TextAnchor.MiddleRight;
                now.raycastTarget = false;
            }
            var fold = OnlineWindow.Label(headGo.transform, "", 13, FontStyle.Normal, WardrobeLook.Faint);
            fold.alignment = TextAnchor.MiddleRight;
            fold.raycastTarget = false;
            fold.gameObject.AddComponent<LayoutElement>().minWidth = 64f;

            var bodyGo = new GameObject("body", typeof(RectTransform), typeof(VerticalLayoutGroup));
            bodyGo.transform.SetParent(host, false);
            var vl = bodyGo.GetComponent<VerticalLayoutGroup>();
            vl.padding = new RectOffset(4, 4, 6, 12);
            vl.spacing = 10f;
            vl.childControlWidth = true;
            vl.childControlHeight = true;
            vl.childForceExpandWidth = true;
            vl.childForceExpandHeight = false;

            bool built = false;
            Action show = () =>
            {
                if (open && !built)
                {
                    built = true;
                    foreach (var line in lines) Line(bodyGo.transform, line, pictures);
                }
                bodyGo.SetActive(open);
                fold.text = open ? Lang.T("скрыть") : Lang.T("показать");
            };
            show();
            var button = headGo.GetComponent<Button>();
            button.targetGraphic = himg;
            button.onClick.AddListener(() => { open = !open; show(); });
        }

        internal static void Line(Transform host, string line, bool pictures = true)
        {
            string s = (line ?? "").Trim();
            if (s.Length == 0) return;
            if (s.StartsWith("![", StringComparison.Ordinal))
            {
                int close = s.IndexOf(']');
                if (close > 2)
                {
                    if (pictures) Picture(host, s.Substring(2, close - 2).Trim(), s.Substring(close + 1).Trim());
                    return;
                }
            }
            if (s.StartsWith("# ", StringComparison.Ordinal))
            {
                var row = Row(host, "", Rich(s.Substring(2).Trim()), 0, WardrobeLook.Bright, 18, FontStyle.Bold);
                row.GetComponent<HorizontalLayoutGroup>().padding.top = 6;
                return;
            }
            if (s == "---")
            {
                Divider(host);
                return;
            }
            if (s.StartsWith("> ", StringComparison.Ordinal))
            {
                Callout(host, Rich(s.Substring(2).Trim()));
                return;
            }
            if (s.StartsWith("- ", StringComparison.Ordinal))
            {
                Row(host, "–", Rich(Upper(s.Substring(2).Trim())), 14, WardrobeLook.Body, 15, FontStyle.Normal);
                return;
            }

            string topic = null;
            string body = s;
            int colon = s.IndexOf(": ", StringComparison.Ordinal);
            int dot = s.IndexOf(". ", StringComparison.Ordinal);
            if (colon > 0 && colon <= 60 && (dot < 0 || colon < dot) && s.Substring(0, colon).IndexOfAny(new[] { '*', '=', '{' }) < 0)
            {
                topic = s.Substring(0, colon);
                body = s.Substring(colon + 2);
            }

            if (topic == "Починки")
            {
                Row(host, "", "<b>" + Lang.T("Починки") + "</b>", 0, WardrobeLook.Bright, 15, FontStyle.Normal);
                foreach (var part in body.Split(new[] { "; " }, StringSplitOptions.RemoveEmptyEntries))
                {
                    string p = part.Trim();
                    if (p.Length == 0) continue;
                    p = Upper(p);
                    if (!p.EndsWith(".")) p += ".";
                    Row(host, "–", Rich(p), 14, WardrobeLook.Body, 15, FontStyle.Normal);
                }
                return;
            }

            if (topic != null) body = Upper(body);
            string text = topic == null
                ? Rich(body)
                : "<b><color=#" + ColorUtility.ToHtmlStringRGB(WardrobeLook.Bright) + ">" + topic + "</color></b>\n" + Rich(body);
            Row(host, "•", text, 0, WardrobeLook.Body, 15, FontStyle.Normal);
        }

        internal static string Rich(string text)
        {
            if (string.IsNullOrEmpty(text)) return text ?? "";
            text = Painted.Replace(text, "<color=#$1>$2</color>");
            text = Strong.Replace(text, "<b>$1</b>");
            text = Slant.Replace(text, "<i>$1</i>");
            text = Marked.Replace(text, "<b><color=#" + ColorUtility.ToHtmlStringRGB(WardrobeLook.Accent) + ">$1</color></b>");
            return text;
        }

        private static string Upper(string text) => text.Length == 0 ? text : char.ToUpper(text[0]) + text.Substring(1);

        private static GameObject Row(Transform host, string mark, string text, int indent, Color color, int size, FontStyle style)
        {
            var row = new GameObject("line", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            row.transform.SetParent(host, false);
            var hl = row.GetComponent<HorizontalLayoutGroup>();
            hl.padding = new RectOffset(indent, 0, 0, 0);
            hl.spacing = 6f;
            hl.childAlignment = TextAnchor.UpperLeft;
            hl.childControlWidth = true;
            hl.childControlHeight = true;
            hl.childForceExpandWidth = false;
            hl.childForceExpandHeight = false;

            if (mark.Length > 0)
            {
                var m = OnlineWindow.Label(row.transform, mark, 15, FontStyle.Bold, WardrobeLook.Accent);
                m.alignment = TextAnchor.UpperCenter;
                m.raycastTarget = false;
                var mle = m.gameObject.AddComponent<LayoutElement>();
                mle.minWidth = 14f;
                mle.preferredWidth = 14f;
            }

            Body(row.transform, text, color, size, style);
            return row;
        }

        private static Text Body(Transform host, string text, Color color, int size, FontStyle style)
        {
            var t = OnlineWindow.Label(host, text, size, style, color);
            t.alignment = TextAnchor.UpperLeft;
            t.supportRichText = true;
            t.lineSpacing = 1.1f;
            t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            var le = t.gameObject.AddComponent<LayoutElement>();
            le.preferredWidth = 0f;
            le.flexibleWidth = 1f;
            return t;
        }

        private static void Divider(Transform host)
        {
            var go = new GameObject("divider", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
            go.transform.SetParent(host, false);
            var image = go.GetComponent<Image>();
            image.color = new Color(WardrobeLook.Edge.r, WardrobeLook.Edge.g, WardrobeLook.Edge.b, 0.6f);
            image.raycastTarget = false;
            var le = go.GetComponent<LayoutElement>();
            le.minHeight = 1f;
            le.preferredHeight = 1f;
        }

        private static void Callout(Transform host, string text)
        {
            var go = new GameObject("callout", typeof(RectTransform), typeof(Image), typeof(HorizontalLayoutGroup));
            go.transform.SetParent(host, false);
            var back = go.GetComponent<Image>();
            back.color = new Color(WardrobeLook.Accent.r, WardrobeLook.Accent.g, WardrobeLook.Accent.b, 0.12f);
            back.sprite = OnlineWindow.Rounded(8);
            back.type = Image.Type.Sliced;
            back.raycastTarget = false;
            var hl = go.GetComponent<HorizontalLayoutGroup>();
            hl.padding = new RectOffset(0, 12, 0, 0);
            hl.spacing = 10f;
            hl.childAlignment = TextAnchor.UpperLeft;
            hl.childControlWidth = true;
            hl.childControlHeight = true;
            hl.childForceExpandWidth = false;
            hl.childForceExpandHeight = true;

            var bar = new GameObject("bar", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
            bar.transform.SetParent(go.transform, false);
            var bimg = bar.GetComponent<Image>();
            bimg.color = WardrobeLook.Accent;
            bimg.raycastTarget = false;
            var ble = bar.GetComponent<LayoutElement>();
            ble.minWidth = 3f;
            ble.preferredWidth = 3f;

            var inner = new GameObject("text", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(LayoutElement));
            inner.transform.SetParent(go.transform, false);
            var vl = inner.GetComponent<VerticalLayoutGroup>();
            vl.padding = new RectOffset(0, 0, 8, 8);
            vl.childControlWidth = true;
            vl.childControlHeight = true;
            vl.childForceExpandWidth = true;
            vl.childForceExpandHeight = false;
            inner.GetComponent<LayoutElement>().flexibleWidth = 1f;
            Body(inner.transform, text, WardrobeLook.Bright, 15, FontStyle.Normal);
        }

        private static void Picture(Transform host, string name, string caption)
        {
            var go = new GameObject("picture", typeof(RectTransform), typeof(VerticalLayoutGroup));
            go.transform.SetParent(host, false);
            var vl = go.GetComponent<VerticalLayoutGroup>();
            vl.spacing = 5f;
            vl.padding = new RectOffset(0, 0, 2, 2);
            vl.childAlignment = TextAnchor.UpperCenter;
            vl.childControlWidth = true;
            vl.childControlHeight = true;
            vl.childForceExpandWidth = false;
            vl.childForceExpandHeight = false;

            var frame = new GameObject("frame", typeof(RectTransform), typeof(RawImage), typeof(LayoutElement));
            frame.transform.SetParent(go.transform, false);
            var raw = frame.GetComponent<RawImage>();
            raw.color = new Color(1f, 1f, 1f, 0.06f);
            raw.raycastTarget = false;
            var box = frame.GetComponent<LayoutElement>();
            box.preferredWidth = Widest;
            box.preferredHeight = 120f;

            var note = OnlineWindow.Label(frame.transform, Lang.T("загружаю картинку…"), 13, FontStyle.Italic, WardrobeLook.Faint);
            note.alignment = TextAnchor.MiddleCenter;
            note.raycastTarget = false;
            OnlineWindow.Place(note.rectTransform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);

            var picture = frame.AddComponent<NewsPicture>();
            picture.Image = raw;
            picture.Box = box;
            picture.Note = note;
            picture.Widest = Widest;

            if (caption.Length > 0)
            {
                var c = OnlineWindow.Label(go.transform, Rich(caption), 13, FontStyle.Italic, WardrobeLook.Faint);
                c.alignment = TextAnchor.UpperCenter;
                c.supportRichText = true;
                c.raycastTarget = false;
                c.horizontalOverflow = HorizontalWrapMode.Wrap;
                c.verticalOverflow = VerticalWrapMode.Overflow;
                c.gameObject.AddComponent<LayoutElement>().preferredWidth = Widest;
            }

            NewsMedia.Want(name, data => { if (picture != null) picture.Show(data); });
        }

        internal static void Bar(Transform host, ScrollRect scroll, float top)
        {
            var go = new GameObject("scrollbar", typeof(RectTransform), typeof(Image), typeof(Scrollbar));
            go.transform.SetParent(host, false);
            var rt = (RectTransform)go.transform;
            OnlineWindow.Place(rt, new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(1f, 0.5f), new Vector2(-22f, 16f), new Vector2(-10f, -top));
            var track = go.GetComponent<Image>();
            track.color = WardrobeLook.Field;
            track.sprite = OnlineWindow.Rounded(6);
            track.type = Image.Type.Sliced;

            var area = new GameObject("area", typeof(RectTransform));
            area.transform.SetParent(go.transform, false);
            OnlineWindow.Place((RectTransform)area.transform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), new Vector2(2f, 2f), new Vector2(-2f, -2f));
            var handle = new GameObject("handle", typeof(RectTransform), typeof(Image));
            handle.transform.SetParent(area.transform, false);
            OnlineWindow.Place((RectTransform)handle.transform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            var himg = handle.GetComponent<Image>();
            himg.color = WardrobeLook.FieldEdge;
            himg.sprite = OnlineWindow.Rounded(6);
            himg.type = Image.Type.Sliced;

            var bar = go.GetComponent<Scrollbar>();
            bar.direction = Scrollbar.Direction.BottomToTop;
            bar.handleRect = (RectTransform)handle.transform;
            bar.targetGraphic = himg;
            scroll.verticalScrollbar = bar;
            scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.Permanent;
        }
    }
}
