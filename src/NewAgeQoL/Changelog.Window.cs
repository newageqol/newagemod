using System;
using UnityEngine;
using UnityEngine.UI;

namespace NewAgeQoL
{
    internal static partial class Changelog
    {
        internal static void Toggle()
        {
            if (_canvasGo != null) { Close(); return; }
            try { Build(); }
            catch (Exception e) { Plugin.Fault("[changelog] window: " + e); Close(); }
        }

        internal static void Close()
        {
            try
            {
                if (_panelGo != null) UnityEngine.Object.Destroy(_panelGo);
                if (_canvasGo != null) CanvasFactory.ReleaseCanvas(ECanvasType.MessageBox, _canvasGo);
            }
            catch { if (_canvasGo != null) UnityEngine.Object.Destroy(_canvasGo); }
            _canvasGo = null;
            _panelGo = null;
            _state = null;
            _action = null;
            _actionText = null;
            _shownAny = false;
        }

        private static void Greet()
        {
            if (_greeted || Plugin.CfgSeenVersion == null) return;
            if (!SideButtons.InWorld() || SideButtons.InCombat()) return;
            if (VisualPrefabsHolder.Instance == null) return;
            _greeted = true;
            if (Plugin.CfgSeenVersion.Value == Plugin.Version) return;
            Plugin.CfgSeenVersion.Value = Plugin.Version;
            Plugin.Log?.LogInfo("[changelog] version " + Plugin.Version + " - showing the changelog");
            Toggle();
        }

        internal static void Tick()
        {
            Greet();
            if (_state == null) return;
            var stage = Updater.State;
            string message = Updater.Message;
            if (_shownAny && stage == _shownStage && message == _shownMessage) return;
            _shownAny = true;
            _shownStage = stage;
            _shownMessage = message;
            bool done = stage == Updater.Stage.Done;
            _state.text = done ? message : Lang.F("Установлена версия {0}", Plugin.Version) + " · " + message;
            _state.color = done ? WardrobeLook.Good : WardrobeLook.Label;
            if (_action == null || _actionText == null) return;
            bool offer = Updater.CanUpdate;
            bool busy = stage == Updater.Stage.Checking || stage == Updater.Stage.Downloading;
            _action.gameObject.SetActive(!done);
            _action.interactable = !busy;
            _actionText.text = offer ? Lang.T("Обновить") : Lang.T("Проверить");
        }

        internal static bool EscapeClose()
        {
            if (_canvasGo == null) return false;
            Close();
            return true;
        }

        private static void Build()
        {
            Close();
            var canvas = CanvasFactory.GenerateCanvas(ECanvasType.MessageBox);
            _canvasGo = canvas.gameObject;

            _panelGo = new GameObject("QoLChangelog", typeof(RectTransform), typeof(Image), typeof(Outline));
            _panelGo.transform.SetParent(canvas.transform, false);
            var prt = (RectTransform)_panelGo.transform;
            prt.anchorMin = prt.anchorMax = new Vector2(0.5f, 0.5f);
            prt.pivot = new Vector2(0.5f, 0.5f);
            prt.sizeDelta = new Vector2(PanelW, PanelH);
            prt.anchoredPosition = Vector2.zero;
            var area = canvas.transform as RectTransform;
            if (area != null) prt.position = area.TransformPoint(area.rect.center);
            var pimg = _panelGo.GetComponent<Image>();
            pimg.color = WardrobeLook.Window;
            pimg.sprite = OnlineWindow.Rounded(16);
            pimg.type = Image.Type.Sliced;
            var outline = _panelGo.GetComponent<Outline>();
            outline.effectColor = WardrobeLook.Edge;
            outline.effectDistance = new Vector2(1f, -1f);

            var dragGo = new GameObject("drag", typeof(RectTransform), typeof(Image), typeof(DragMove));
            dragGo.transform.SetParent(_panelGo.transform, false);
            OnlineWindow.Place((RectTransform)dragGo.transform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -56f), Vector2.zero);
            dragGo.GetComponent<Image>().color = new Color(1f, 1f, 1f, 0.03f);
            var mover = dragGo.GetComponent<DragMove>();
            mover.Target = prt;
            mover.Canvas = canvas;

            var title = OnlineWindow.Label(_panelGo.transform, Lang.T("Что нового в моде"), 24, FontStyle.Bold, WardrobeLook.Bright);
            OnlineWindow.Place(title.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(18f, -50f), new Vector2(-70f, -8f));
            title.alignment = TextAnchor.MiddleLeft;
            title.raycastTarget = false;

            OnlineWindow.MakeCloseButton(_panelGo.transform, Close);

            var barGo = new GameObject("bar", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            barGo.transform.SetParent(_panelGo.transform, false);
            OnlineWindow.Place((RectTransform)barGo.transform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(16f, -114f), new Vector2(-16f, -64f));
            var hlg = barGo.GetComponent<HorizontalLayoutGroup>();
            hlg.spacing = 10f;
            hlg.padding = new RectOffset(0, 0, 3, 3);
            hlg.childAlignment = TextAnchor.MiddleLeft;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = false;
            hlg.childForceExpandHeight = true;

            _state = OnlineWindow.Label(barGo.transform, Lang.F("Установлена версия {0}", Plugin.Version), 15, FontStyle.Normal, WardrobeLook.Label);
            _state.alignment = TextAnchor.MiddleLeft;
            _state.horizontalOverflow = HorizontalWrapMode.Wrap;
            _state.verticalOverflow = VerticalWrapMode.Truncate;
            _state.resizeTextForBestFit = true;
            _state.resizeTextMinSize = 10;
            _state.resizeTextMaxSize = 15;
            var stateLe = _state.gameObject.AddComponent<LayoutElement>();
            stateLe.flexibleWidth = 1f;
            stateLe.minWidth = 120f;

            _action = MakeButton(barGo.transform, Lang.T("Проверить"), 132f, () =>
            {
                if (Updater.CanUpdate) Updater.Update(); else Updater.Check();
            });
            _actionText = _action.GetComponentInChildren<Text>(true);
            _shownAny = false;
            if (Updater.State == Updater.Stage.Idle) Updater.Check();
            Tick();

            var scrollGo = new GameObject("scroll", typeof(RectTransform), typeof(Image), typeof(ScrollRect), typeof(RectMask2D));
            scrollGo.transform.SetParent(_panelGo.transform, false);
            var srt = (RectTransform)scrollGo.transform;
            OnlineWindow.Place(srt, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), new Vector2(16f, 16f), new Vector2(-26f, -120f));
            var simg = scrollGo.GetComponent<Image>();
            simg.color = new Color(0f, 0f, 0f, 0.18f);
            simg.sprite = OnlineWindow.Rounded(10);
            simg.type = Image.Type.Sliced;
            var scroll = scrollGo.GetComponent<ScrollRect>();
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 28f;

            var contentGo = new GameObject("content", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
            contentGo.transform.SetParent(scrollGo.transform, false);
            var cont = (RectTransform)contentGo.transform;
            cont.anchorMin = new Vector2(0f, 1f); cont.anchorMax = new Vector2(1f, 1f); cont.pivot = new Vector2(0.5f, 1f);
            cont.offsetMin = new Vector2(0f, 0f); cont.offsetMax = new Vector2(0f, 0f);
            var vlg = contentGo.GetComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset(16, 16, 14, 16);
            vlg.spacing = 4f;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;
            var fit = contentGo.GetComponent<ContentSizeFitter>();
            fit.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            scroll.content = cont;
            scroll.viewport = srt;

            bool first = true;
            foreach (var entry in Entries)
            {
                AddEntry(contentGo.transform, entry, first);
                first = false;
            }

            MakeScrollbar(_panelGo.transform, scroll);
            scroll.verticalNormalizedPosition = 1f;
        }

        private static void AddEntry(Transform host, Entry entry, bool open)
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

            string cap = string.IsNullOrEmpty(entry.Head) ? Lang.F("Версия {0}", entry.Version) : entry.Head;
            var head = OnlineWindow.Label(headGo.transform, cap, 19, FontStyle.Bold, WardrobeLook.Accent);
            head.alignment = TextAnchor.MiddleLeft;
            head.raycastTarget = false;
            var tle = head.gameObject.AddComponent<LayoutElement>();
            tle.flexibleWidth = 1f;

            if (entry.Version == Plugin.Version)
            {
                var now = OnlineWindow.Label(headGo.transform, Lang.T("установлена"), 13, FontStyle.Normal, WardrobeLook.Good);
                now.alignment = TextAnchor.MiddleRight;
                now.raycastTarget = false;
            }
            var fold = OnlineWindow.Label(headGo.transform, "", 13, FontStyle.Normal, WardrobeLook.Faint);
            fold.alignment = TextAnchor.MiddleRight;
            fold.raycastTarget = false;
            var fle = fold.gameObject.AddComponent<LayoutElement>();
            fle.minWidth = 64f;

            var bodyGo = new GameObject("body", typeof(RectTransform), typeof(VerticalLayoutGroup));
            bodyGo.transform.SetParent(host, false);
            var vl = bodyGo.GetComponent<VerticalLayoutGroup>();
            vl.padding = new RectOffset(4, 4, 6, 12);
            vl.spacing = 10f;
            vl.childControlWidth = true;
            vl.childControlHeight = true;
            vl.childForceExpandWidth = true;
            vl.childForceExpandHeight = false;

            foreach (var line in entry.Lines) AddLine(bodyGo.transform, line);

            Action show = () =>
            {
                bodyGo.SetActive(open);
                fold.text = open ? Lang.T("скрыть") : Lang.T("показать");
            };
            show();
            var button = headGo.GetComponent<Button>();
            button.targetGraphic = himg;
            button.onClick.AddListener(() => { open = !open; show(); });
        }

        private static void AddLine(Transform host, string line)
        {
            string topic = null;
            string body = line;
            int colon = line.IndexOf(": ", StringComparison.Ordinal);
            int dot = line.IndexOf(". ", StringComparison.Ordinal);
            if (colon > 0 && colon <= 60 && (dot < 0 || colon < dot))
            {
                topic = line.Substring(0, colon);
                body = line.Substring(colon + 2);
            }

            if (topic == "Починки")
            {
                AddText(host, "", "<b>" + Lang.T("Починки") + "</b>", 0, WardrobeLook.Bright);
                foreach (var part in body.Split(new[] { "; " }, StringSplitOptions.RemoveEmptyEntries))
                {
                    string p = part.Trim();
                    if (p.Length == 0) continue;
                    p = char.ToUpper(p[0]) + p.Substring(1);
                    if (!p.EndsWith(".")) p += ".";
                    AddText(host, "–", p, 14, WardrobeLook.Body);
                }
                return;
            }

            if (topic != null) body = char.ToUpper(body[0]) + body.Substring(1);
            string text = topic == null
                ? body
                : "<b><color=#" + ColorUtility.ToHtmlStringRGB(WardrobeLook.Bright) + ">" + topic + "</color></b>\n" + body;
            AddText(host, "•", text, 0, WardrobeLook.Body);
        }

        private static void AddText(Transform host, string mark, string text, int indent, Color color)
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

            var t = OnlineWindow.Label(row.transform, text, 15, FontStyle.Normal, color);
            t.alignment = TextAnchor.UpperLeft;
            t.supportRichText = true;
            t.lineSpacing = 1.1f;
            t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            var le = t.gameObject.AddComponent<LayoutElement>();
            le.preferredWidth = 0f;
            le.flexibleWidth = 1f;
        }

        private static Button MakeButton(Transform host, string text, float width, Action onClick)
        {
            var button = OnlineWindow.MakeGameButton(host, text, width, 42f, onClick);
            button.gameObject.name = "QoLUpdateButton";
            var image = button.targetGraphic as Image;
            if (image != null) image.color = WardrobeLook.Accent;
            var label = button.GetComponentInChildren<Text>(true);
            if (label != null) label.color = WardrobeLook.OnAccent;
            return button;
        }

        private static void MakeScrollbar(Transform host, ScrollRect scroll)
        {
            var go = new GameObject("scrollbar", typeof(RectTransform), typeof(Image), typeof(Scrollbar));
            go.transform.SetParent(host, false);
            var rt = (RectTransform)go.transform;
            OnlineWindow.Place(rt, new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(1f, 0.5f), new Vector2(-22f, 16f), new Vector2(-10f, -110f));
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
