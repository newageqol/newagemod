using System;
using System.Text;
using System.Collections.Generic;
using HarmonyLib;
using Transport.Messages.Common.User;
using Transport.Messages.Responses.User.Friends;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace NewAgeQoL
{
    internal static partial class OnlineWindow
    {
        private static void Build()
        {
            Teardown();
            var canvas = CanvasFactory.GenerateCanvas(ECanvasType.UserMenuWindow);
            _canvasGo = canvas.gameObject;

            var holder = VisualPrefabsHolder.Instance.ChatUserListPanelContentPrefab?.GetComponent<ChatUserListPanelContent>();
            _rowPrefab = holder != null ? AccessTools.Field(typeof(ChatUserListPanelContent), "SmallUserRowPrefab")?.GetValue(holder) as GameObject : null;
            if (_rowPrefab == null) throw new Exception("player row prefab not found");
            _resolver = Controllers.Get<UserContextMenuController>().UserContextMenuResolver;

            _panelGo = new GameObject("QoLOnlineWindow", typeof(RectTransform), typeof(Image), typeof(Outline));
            _panelGo.transform.SetParent(canvas.transform, false);
            var prt = (RectTransform)_panelGo.transform;
            prt.anchorMin = prt.anchorMax = new Vector2(0.5f, 0.5f);
            prt.pivot = new Vector2(0.5f, 1f);
            _byClan = Plugin.CfgOnlineByClan != null && Plugin.CfgOnlineByClan.Value;
            float h, w; Vector2 pos;
            LoadRect(out pos, out h, out w);
            prt.sizeDelta = new Vector2(w, h);
            prt.anchoredPosition = pos;
            var pimg = _panelGo.GetComponent<Image>();
            pimg.color = WardrobeLook.Window;
            pimg.sprite = Rounded(16);
            pimg.type = Image.Type.Sliced;
            var outline = _panelGo.GetComponent<Outline>();
            outline.effectColor = WardrobeLook.Edge;
            outline.effectDistance = new Vector2(1f, -1f);

            var dragGo = new GameObject("drag", typeof(RectTransform), typeof(Image), typeof(DragMove));
            dragGo.transform.SetParent(_panelGo.transform, false);
            Place((RectTransform)dragGo.transform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -TopH), new Vector2(0f, 0f));
            dragGo.GetComponent<Image>().color = new Color(1f, 1f, 1f, 0.03f);
            var mover = dragGo.GetComponent<DragMove>();
            mover.Target = prt;
            mover.Canvas = canvas;
            mover.OnDone = SaveRect;

            var gripGo = new GameObject("grip", typeof(RectTransform), typeof(Image), typeof(DragResize));
            gripGo.transform.SetParent(_panelGo.transform, false);
            Place((RectTransform)gripGo.transform, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 0f), new Vector2(0f, GripH));
            gripGo.GetComponent<Image>().color = new Color(1f, 1f, 1f, 0.04f);
            var sizer = gripGo.GetComponent<DragResize>();
            sizer.Target = prt;
            sizer.Canvas = canvas;
            sizer.Min = MinH;
            sizer.OnDone = SaveRect;
            var gripMark = Label(gripGo.transform, "• • •", 12, FontStyle.Bold, WardrobeLook.Faint);
            Place(gripMark.rectTransform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            gripMark.verticalOverflow = VerticalWrapMode.Overflow;
            gripMark.horizontalOverflow = HorizontalWrapMode.Overflow;
            gripMark.raycastTarget = false;

            var sideGo = new GameObject("gripSide", typeof(RectTransform), typeof(Image), typeof(DragResize));
            sideGo.transform.SetParent(_panelGo.transform, false);
            Place((RectTransform)sideGo.transform, new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(1f, 0.5f), new Vector2(-GripH, GripH), new Vector2(0f, -TopH));
            sideGo.GetComponent<Image>().color = new Color(1f, 1f, 1f, 0.04f);
            var wider = sideGo.GetComponent<DragResize>();
            wider.Target = prt;
            wider.Canvas = canvas;
            wider.Min = 0f;
            wider.MinWide = MinW;
            wider.OnDone = SaveRect;
            var sideMark = Label(sideGo.transform, "•\n•\n•", 12, FontStyle.Bold, WardrobeLook.Faint);
            Place(sideMark.rectTransform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);

            _title = Label(_panelGo.transform, Lang.T("Кто в игре"), 20, FontStyle.Bold, WardrobeLook.Bright);
            Place(_title.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(18f, -45f), new Vector2(150f, -13f));
            _title.raycastTarget = false;
            _title.alignment = TextAnchor.MiddleLeft;
            _title.verticalOverflow = VerticalWrapMode.Truncate;
            _title.resizeTextForBestFit = true;
            _title.resizeTextMinSize = 12;
            _title.resizeTextMaxSize = 20;

            var friends = MakeGameButton(_panelGo.transform, "", 108f, BarH, SwitchFriends);
            Place((RectTransform)friends.transform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(156f, -50f), new Vector2(264f, -8f));
            _friendsText = friends.GetComponentInChildren<Text>(true);
            if (_friendsText != null) _friendsText.supportRichText = true;

            _mode = MakeGameButton(_panelGo.transform, "", 108f, BarH, SwitchMode);
            Place((RectTransform)_mode.transform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(270f, -50f), new Vector2(378f, -8f));
            _modeText = _mode.GetComponentInChildren<Text>(true);
            if (_modeText != null) _modeText.supportRichText = true;
            PaintMode();

            Friends.Watch();
            if (_friends) Friends.Ask();

            MakeCloseButton(_panelGo.transform, Close);

            var barGo = new GameObject("bar", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            barGo.transform.SetParent(_panelGo.transform, false);
            Place((RectTransform)barGo.transform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(16f, -108f), new Vector2(-16f, -66f));
            var hlg = barGo.GetComponent<HorizontalLayoutGroup>();
            hlg.spacing = 8f;
            hlg.childAlignment = TextAnchor.MiddleLeft;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = false;
            hlg.childForceExpandHeight = true;

            _filter = MakeInput(barGo.transform, 168f, Lang.T("поиск по нику"));
            _filter.text = _query;
            _filter.onValueChanged.AddListener(v => { _query = Norm(v); Rebuild(); });
            _status = Label(barGo.transform, "", 13, FontStyle.Normal, WardrobeLook.Label);
            _status.alignment = TextAnchor.MiddleLeft;
            _status.horizontalOverflow = HorizontalWrapMode.Wrap;
            _status.verticalOverflow = VerticalWrapMode.Truncate;
            _status.resizeTextForBestFit = false;
            _statusShape = null;
            var sle = _status.gameObject.AddComponent<LayoutElement>();
            sle.flexibleWidth = 1f; sle.preferredHeight = BarH; sle.minWidth = 70f;

            var scrollGo = new GameObject("scroll", typeof(RectTransform), typeof(Image), typeof(ScrollRect), typeof(RectMask2D));
            scrollGo.transform.SetParent(_panelGo.transform, false);
            var srt = (RectTransform)scrollGo.transform;
            Place(srt, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), new Vector2(14f, GripH + 6f), new Vector2(-30f, -116f));
            var simg = scrollGo.GetComponent<Image>();
            simg.color = new Color(0f, 0f, 0f, 0.18f);
            simg.sprite = Rounded(8);
            simg.type = Image.Type.Sliced;
            _scroll = scrollGo.GetComponent<ScrollRect>();
            _scroll.horizontal = false;
            _scroll.vertical = true;
            _scroll.scrollSensitivity = 35f;
            _scroll.movementType = ScrollRect.MovementType.Clamped;

            var contentGo = new GameObject("content", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
            contentGo.transform.SetParent(scrollGo.transform, false);
            var cont = (RectTransform)contentGo.transform;
            cont.anchorMin = new Vector2(0f, 1f); cont.anchorMax = new Vector2(1f, 1f); cont.pivot = new Vector2(0.5f, 1f);
            cont.offsetMin = Vector2.zero; cont.offsetMax = Vector2.zero;
            var vlg = contentGo.GetComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset(4, 4, 4, 4);
            vlg.spacing = 3f;
            vlg.childAlignment = TextAnchor.UpperLeft;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;
            var fit = contentGo.GetComponent<ContentSizeFitter>();
            fit.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            _scroll.content = cont;
            _scroll.viewport = srt;
            _rows = contentGo.transform;
            _rowsFade = contentGo.AddComponent<CanvasGroup>();

            MakeScrollbar(_panelGo.transform);
        }

        internal static void LoadRect(BepInEx.Configuration.ConfigEntry<string> cfg, float wideBy, float tallBy,
                                     float minW, float minH, out Vector2 pos, out float h, out float w)
        {
            pos = new Vector2(0f, tallBy * 0.5f);
            h = tallBy;
            w = wideBy;
            try
            {
                var parts = (cfg?.Value ?? "").Split(';');
                if (parts.Length < 3) return;
                var ci = System.Globalization.CultureInfo.InvariantCulture;
                float x, y, hh, ww;
                if (float.TryParse(parts[0], System.Globalization.NumberStyles.Float, ci, out x)
                    && float.TryParse(parts[1], System.Globalization.NumberStyles.Float, ci, out y)
                    && float.TryParse(parts[2], System.Globalization.NumberStyles.Float, ci, out hh))
                {
                    pos = new Vector2(x, y);
                    h = Mathf.Max(minH, hh);
                }
                if (parts.Length > 3 && float.TryParse(parts[3], System.Globalization.NumberStyles.Float, ci, out ww))
                    w = Mathf.Max(minW, ww);
            }
            catch (System.Exception slip) { Plugin.Slip("[OnlineWindow.Ui]", slip); }
        }

        internal static void SaveRect(BepInEx.Configuration.ConfigEntry<string> cfg, GameObject panelGo)
        {
            try
            {
                if (panelGo == null || cfg == null) return;
                var rt = (RectTransform)panelGo.transform;
                var ci = System.Globalization.CultureInfo.InvariantCulture;
                cfg.Value = rt.anchoredPosition.x.ToString("0", ci) + ";" + rt.anchoredPosition.y.ToString("0", ci)
                            + ";" + rt.sizeDelta.y.ToString("0", ci) + ";" + rt.sizeDelta.x.ToString("0", ci);
            }
            catch (System.Exception slip) { Plugin.Slip("[OnlineWindow.Ui]", slip); }
        }

        private static void LoadRect(out Vector2 pos, out float h, out float w)
        {
            LoadRect(Plugin.CfgOnlineWindow, PanelW, PanelH, MinW, MinH, out pos, out h, out w);
        }

        private static void SaveRect()
        {
            SaveRect(Plugin.CfgOnlineWindow, _panelGo);
        }

        private static void MakeScrollbar(Transform host)
        {
            var go = new GameObject("scrollbar", typeof(RectTransform), typeof(Image), typeof(Scrollbar));
            go.transform.SetParent(host, false);
            var rt = (RectTransform)go.transform;
            Place(rt, new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(1f, 0.5f), new Vector2(-26f, GripH + 6f), new Vector2(-14f, -116f));
            go.GetComponent<Image>().color = WardrobeLook.Field;
            var sb = go.GetComponent<Scrollbar>();
            sb.direction = Scrollbar.Direction.BottomToTop;

            var area = new GameObject("area", typeof(RectTransform));
            area.transform.SetParent(go.transform, false);
            Place((RectTransform)area.transform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), new Vector2(2f, 2f), new Vector2(-2f, -2f));
            var handle = new GameObject("handle", typeof(RectTransform), typeof(Image));
            handle.transform.SetParent(area.transform, false);
            var hrt = (RectTransform)handle.transform;
            Place(hrt, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            handle.GetComponent<Image>().color = WardrobeLook.FieldEdge;
            sb.handleRect = hrt;
            sb.targetGraphic = handle.GetComponent<Image>();
            _scroll.verticalScrollbar = sb;
            _scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.Permanent;
        }

        internal static InputField MakeInput(Transform host, float width, string placeholder)
        {
            var go = new GameObject("filter", typeof(RectTransform), typeof(Image), typeof(Outline), typeof(InputField), typeof(LayoutElement));
            go.transform.SetParent(host, false);
            var img = go.GetComponent<Image>();
            img.color = WardrobeLook.Field;
            img.sprite = Rounded(8);
            img.type = Image.Type.Sliced;
            var ol = go.GetComponent<Outline>();
            ol.effectColor = WardrobeLook.FieldEdge;
            ol.effectDistance = new Vector2(1f, -1f);
            var le = go.GetComponent<LayoutElement>();
            le.preferredWidth = width; le.minWidth = width; le.preferredHeight = BarH; le.minHeight = BarH;

            var txt = Label(go.transform, "", 16, FontStyle.Normal, WardrobeLook.Bright);
            txt.alignment = TextAnchor.MiddleLeft;
            txt.supportRichText = false;
            Place(txt.rectTransform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), new Vector2(10f, 4f), new Vector2(-10f, -4f));

            var ph = Label(go.transform, placeholder, 16, FontStyle.Normal, WardrobeLook.Faint);
            ph.alignment = TextAnchor.MiddleLeft;
            Place(ph.rectTransform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), new Vector2(10f, 4f), new Vector2(-10f, -4f));

            var input = go.GetComponent<InputField>();
            input.targetGraphic = img;
            input.textComponent = txt;
            input.placeholder = ph;
            input.lineType = InputField.LineType.SingleLine;
            input.caretColor = WardrobeLook.Bright;
            input.customCaretColor = true;
            input.selectionColor = new Color(WardrobeLook.Accent.r, WardrobeLook.Accent.g, WardrobeLook.Accent.b, 0.35f);
            return input;
        }

        internal static Sprite Disc()
        {
            if (_disc != null && _disc.texture != null) return _disc;
            _disc = Circle(96, 0);
            return _disc;
        }

        internal static Sprite Ring()
        {
            if (_ring != null && _ring.texture != null) return _ring;
            _ring = Circle(96, 3);
            return _ring;
        }

        private static Sprite Circle(int size, int thick)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            var px = new Color32[size * size];
            float middle = (size - 1) * 0.5f;
            float outer = size * 0.5f - 1f;
            float inner = thick > 0 ? outer - thick : 0f;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float dx = x - middle, dy = y - middle;
                    float far = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.Clamp01(outer - far);
                    if (thick > 0) a = Mathf.Min(a, Mathf.Clamp01(far - inner));
                    px[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
                }
            tex.SetPixels32(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
        }

        internal static Sprite RoundedExact(int radius)
        {
            Sprite got;
            if (Rounds.TryGetValue(radius, out got) && got != null && got.texture != null) return got;
            got = Bake(radius);
            Rounds[radius] = got;
            return got;
        }

        internal static Sprite Rounded(int radius)
        {
            if (radius >= 12 && _round16 != null && _round16.texture != null) return _round16;
            if (radius < 12 && _round8 != null && _round8.texture != null) return _round8;
            var made = Bake(radius);
            if (radius >= 12) _round16 = made; else _round8 = made;
            return made;
        }

        private static Sprite Bake(int radius)
        {
            int size = radius * 2 + 8;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float dx = x < radius ? radius - x - 0.5f : (x >= size - radius ? x - (size - radius) + 0.5f : 0f);
                    float dy = y < radius ? radius - y - 0.5f : (y >= size - radius ? y - (size - radius) + 0.5f : 0f);
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = d <= radius - 1f ? 1f : (d >= radius ? 0f : radius - d);
                    px[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
                }
            tex.SetPixels32(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(radius, radius, radius, radius));
        }

        internal static void Place(RectTransform rt, Vector2 min, Vector2 max, Vector2 pivot, Vector2 offMin, Vector2 offMax)
        {
            rt.anchorMin = min; rt.anchorMax = max; rt.pivot = pivot;
            rt.offsetMin = offMin; rt.offsetMax = offMax;
        }

        internal static Text Label(Transform host, string text, int size, FontStyle style, Color color)
        {
            var go = new GameObject("text", typeof(RectTransform), typeof(Text));
            go.transform.SetParent(host, false);
            var t = go.GetComponent<Text>();
            t.font = FlaskPicker.Font();
            t.fontSize = size;
            t.fontStyle = style;
            t.color = color;
            t.alignment = TextAnchor.MiddleCenter;
            t.text = text;
            return t;
        }
    }

    internal sealed class DragMove : MonoBehaviour, IDragHandler, IEndDragHandler
    {
        internal RectTransform Target;
        internal Canvas Canvas;
        internal Action OnDone;

        public void OnDrag(PointerEventData e)
        {
            if (Target == null) return;
            float s = Canvas != null && Canvas.scaleFactor > 0f ? Canvas.scaleFactor : 1f;
            var p = Target.anchoredPosition + e.delta / s;
            var area = Canvas != null ? (RectTransform)Canvas.transform : null;
            if (area != null)
            {
                float hw = area.rect.width * 0.5f, hh = area.rect.height * 0.5f;
                p.x = Mathf.Clamp(p.x, -hw + Target.rect.width * 0.5f, hw - Target.rect.width * 0.5f);
                p.y = Mathf.Clamp(p.y, -hh + 40f, hh);
            }
            Target.anchoredPosition = p;
        }

        public void OnEndDrag(PointerEventData e) => OnDone?.Invoke();
    }

    internal sealed class DragResize : MonoBehaviour, IDragHandler, IEndDragHandler
    {
        internal RectTransform Target;
        internal Canvas Canvas;
        internal float Min = 200f;
        internal float MinWide;
        internal Action OnDone;

        public void OnDrag(PointerEventData e)
        {
            if (Target == null) return;
            float s = Canvas != null && Canvas.scaleFactor > 0f ? Canvas.scaleFactor : 1f;
            var area = Canvas != null ? (RectTransform)Canvas.transform : null;
            var size = Target.sizeDelta;
            if (Min > 0f)
            {
                float max = area != null ? area.rect.height - 20f : 2000f;
                size.y = Mathf.Clamp(size.y - e.delta.y / s, Min, max);
            }
            if (MinWide > 0f)
            {
                float max = area != null ? area.rect.width - 20f : 3000f;
                float wide = Mathf.Clamp(size.x + e.delta.x / s, MinWide, Mathf.Max(MinWide, max));
                Target.anchoredPosition += new Vector2((wide - size.x) * 0.5f, 0f);
                size.x = wide;
            }
            Target.sizeDelta = size;
        }

        public void OnEndDrag(PointerEventData e) => OnDone?.Invoke();
    }
}
