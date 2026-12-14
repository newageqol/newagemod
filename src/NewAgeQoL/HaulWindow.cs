using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace NewAgeQoL
{
    internal static partial class HaulWindow
    {
        private const float PanelW = 460f;
        private const float PanelH = 780f;
        private const float MinH = 420f;
        private const float TopH = 56f;
        private const float GripH = 14f;
        private const float FootH = 56f;

        private static GameObject _canvasGo;
        private static GameObject _panelGo;
        private static Transform _rows;
        private static ScrollRect _scroll;
        private static Text _since;
        private static Text _pause;
        private static float _wipeUntil;
        private static readonly List<Button> Sides = new List<Button>();
        private static readonly List<Button> Periods = new List<Button>();
        private static int _side;
        private static int _period;
        private static int _seen = -1;
        private static float _pollAt;
        private static float _clockAt;

        internal static int Under;

        internal static bool Open => _canvasGo != null;

        internal static void Toggle()
        {
            if (_canvasGo != null) { Close(); return; }
            Show();
        }

        internal static bool EscapeClose()
        {
            if (_canvasGo == null) return false;
            Close();
            return true;
        }

        private static void Show()
        {
            try
            {
                Under = ModalDialogList.GetCount();
                Build();
                _seen = -1;
                Fill();
            }
            catch (Exception e) { Plugin.Fault("[haul] window: " + e); Close(); }
        }

        internal static void Close()
        {
            try
            {
                if (_panelGo != null) UnityEngine.Object.Destroy(_panelGo);
                if (_canvasGo != null) CanvasFactory.ReleaseCanvas(ECanvasType.UserMenuWindow, _canvasGo);
            }
            catch (Exception e)
            {
                Plugin.Caught("[haul] closing: " + e.Message);
                if (_canvasGo != null) UnityEngine.Object.Destroy(_canvasGo);
            }
            _canvasGo = null;
            _panelGo = null;
            _rows = null;
            _scroll = null;
            _since = null;
            _pause = null;
            Sides.Clear();
            Periods.Clear();
            Pics.Clear();
        }

        internal static void Tick()
        {
            try
            {
                if (_canvasGo == null) return;
                if (_panelGo == null || !SideButtons.InWorld()) { Close(); return; }
                if (Time.unscaledTime >= _clockAt)
                {
                    _clockAt = Time.unscaledTime + 1f;
                    Clock();
                    Repaint();
                }
                if (Time.unscaledTime < _pollAt || Haul.Version == _seen) return;
                _pollAt = Time.unscaledTime + 1f;
                Fill();
            }
            catch (Exception e) { Plugin.Caught("[haul] window: " + e.Message); }
        }

        private static void Build()
        {
            Close();
            var canvas = CanvasFactory.GenerateCanvas(ECanvasType.UserMenuWindow);
            _canvasGo = canvas.gameObject;

            _panelGo = new GameObject("QoLHaulWindow", typeof(RectTransform), typeof(Image), typeof(Outline));
            _panelGo.transform.SetParent(canvas.transform, false);
            var prt = (RectTransform)_panelGo.transform;
            prt.anchorMin = prt.anchorMax = new Vector2(0.5f, 0.5f);
            prt.pivot = new Vector2(0.5f, 1f);
            Vector2 pos; float h, w;
            OnlineWindow.LoadRect(Plugin.CfgHaulWindow, PanelW, PanelH, PanelW, MinH, out pos, out h, out w);
            prt.sizeDelta = new Vector2(PanelW, h);
            prt.anchoredPosition = pos;
            var pimg = _panelGo.GetComponent<Image>();
            pimg.color = WardrobeLook.Window;
            pimg.sprite = OnlineWindow.Rounded(16);
            pimg.type = Image.Type.Sliced;
            var outline = _panelGo.GetComponent<Outline>();
            outline.effectColor = WardrobeLook.Edge;
            outline.effectDistance = new Vector2(1f, -1f);

            var dragGo = new GameObject("drag", typeof(RectTransform), typeof(Image), typeof(DragMove));
            dragGo.transform.SetParent(_panelGo.transform, false);
            OnlineWindow.Place((RectTransform)dragGo.transform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -TopH), Vector2.zero);
            dragGo.GetComponent<Image>().color = new Color(1f, 1f, 1f, 0.03f);
            var mover = dragGo.GetComponent<DragMove>();
            mover.Target = prt;
            mover.Canvas = canvas;
            mover.OnDone = SaveRect;

            var gripGo = new GameObject("grip", typeof(RectTransform), typeof(Image), typeof(DragResize));
            gripGo.transform.SetParent(_panelGo.transform, false);
            OnlineWindow.Place((RectTransform)gripGo.transform, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(0f, GripH));
            gripGo.GetComponent<Image>().color = new Color(1f, 1f, 1f, 0.04f);
            var sizer = gripGo.GetComponent<DragResize>();
            sizer.Target = prt;
            sizer.Canvas = canvas;
            sizer.Min = MinH;
            sizer.OnDone = SaveRect;
            var gripMark = OnlineWindow.Label(gripGo.transform, "• • •", 12, FontStyle.Bold, WardrobeLook.Faint);
            OnlineWindow.Place(gripMark.rectTransform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            gripMark.alignment = TextAnchor.MiddleCenter;
            gripMark.raycastTarget = false;

            var bagGo = new GameObject("bag", typeof(RectTransform), typeof(Image));
            bagGo.transform.SetParent(_panelGo.transform, false);
            var brt = (RectTransform)bagGo.transform;
            brt.anchorMin = brt.anchorMax = new Vector2(0f, 1f);
            brt.pivot = new Vector2(0f, 0.5f);
            brt.sizeDelta = new Vector2(24f, 24f);
            brt.anchoredPosition = new Vector2(18f, -TopH * 0.5f);
            var bag = bagGo.GetComponent<Image>();
            bag.sprite = Icons.Bag();
            bag.color = WardrobeLook.Accent;
            bag.raycastTarget = false;

            var title = OnlineWindow.Label(_panelGo.transform, Lang.T("Добыча"), 20, FontStyle.Bold, WardrobeLook.Bright);
            OnlineWindow.Place(title.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f), new Vector2(52f, -TopH), new Vector2(-56f, 0f));
            title.alignment = TextAnchor.MiddleLeft;
            title.raycastTarget = false;
            OnlineWindow.MakeCloseButton(_panelGo.transform, Close);

            float y = TopH + 10f;
            var sideGo = Strip("sides", y, 40f, 3f);
            var sideImg = sideGo.AddComponent<Image>();
            sideImg.sprite = OnlineWindow.Rounded(8);
            sideImg.type = Image.Type.Sliced;
            sideImg.color = WardrobeLook.Field;
            for (int i = 0; i < 2; i++)
            {
                int which = i;
                var b = Pill(sideGo.transform, "", 0f, 34f, () => { _side = which; Fill(); });
                b.GetComponent<LayoutElement>().flexibleWidth = 1f;
                Sides.Add(b);
            }
            y += 48f;
            var periodGo = Strip("periods", y, 32f, 0f);
            string[] names = { Lang.T("Час"), Lang.T("Сегодня"), Lang.T("Неделя") };
            for (int i = 0; i < names.Length; i++)
            {
                int which = i;
                Periods.Add(Pill(periodGo.transform, names[i], 92f, 32f, () => { _period = which; Fill(); }));
            }
            y += 40f;

            _since = OnlineWindow.Label(_panelGo.transform, "", 13, FontStyle.Normal, WardrobeLook.Label);
            OnlineWindow.Place(_since.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f), new Vector2(20f, -y - 22f), new Vector2(-16f, -y));
            _since.alignment = TextAnchor.MiddleLeft;
            _since.raycastTarget = false;
            y += 28f;

            var listGo = new GameObject("list", typeof(RectTransform), typeof(Image), typeof(ScrollRect), typeof(RectMask2D));
            listGo.transform.SetParent(_panelGo.transform, false);
            var lrt = (RectTransform)listGo.transform;
            lrt.anchorMin = Vector2.zero;
            lrt.anchorMax = Vector2.one;
            lrt.pivot = new Vector2(0.5f, 0.5f);
            lrt.offsetMin = new Vector2(12f, GripH + FootH);
            lrt.offsetMax = new Vector2(-12f, -y);
            listGo.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0f);
            _scroll = listGo.GetComponent<ScrollRect>();
            _scroll.horizontal = false;
            _scroll.vertical = true;
            _scroll.scrollSensitivity = 30f;
            _scroll.movementType = ScrollRect.MovementType.Clamped;
            var contentGo = new GameObject("content", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
            contentGo.transform.SetParent(listGo.transform, false);
            var crt = (RectTransform)contentGo.transform;
            crt.anchorMin = new Vector2(0f, 1f);
            crt.anchorMax = new Vector2(1f, 1f);
            crt.pivot = new Vector2(0.5f, 1f);
            crt.offsetMin = Vector2.zero;
            crt.offsetMax = Vector2.zero;
            var vlg = contentGo.GetComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset(4, 4, 2, 8);
            vlg.spacing = 6f;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;
            contentGo.GetComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            _scroll.content = crt;
            _scroll.viewport = lrt;
            _rows = contentGo.transform;

            var footGo = new GameObject("foot", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            footGo.transform.SetParent(_panelGo.transform, false);
            OnlineWindow.Place((RectTransform)footGo.transform, Vector2.zero, new Vector2(1f, 0f), new Vector2(0.5f, 0f), new Vector2(16f, GripH + 10f), new Vector2(-16f, GripH + FootH - 6f));
            var flg = footGo.GetComponent<HorizontalLayoutGroup>();
            flg.spacing = 8f;
            flg.childControlWidth = true;
            flg.childControlHeight = true;
            flg.childForceExpandWidth = true;
            flg.childForceExpandHeight = true;
            var reset = OnlineWindow.MakeGameButton(footGo.transform, Lang.T("Сбросить всю статистику"), 100f, 38f, Wipe);
            _pause = reset.GetComponentInChildren<Text>();
            var rimg = reset.GetComponent<Image>();
            if (rimg != null) rimg.color = WardrobeLook.Accent;
            var rtext = reset.GetComponentInChildren<Text>();
            if (rtext != null) rtext.color = WardrobeLook.OnAccent;
        }

        private static GameObject Strip(string name, float y, float h, float pad)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(HorizontalLayoutGroup));
            go.transform.SetParent(_panelGo.transform, false);
            OnlineWindow.Place((RectTransform)go.transform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(16f, -y - h), new Vector2(-16f, -y));
            var hlg = go.GetComponent<HorizontalLayoutGroup>();
            int p = Mathf.RoundToInt(pad);
            hlg.padding = new RectOffset(p, p, p, p);
            hlg.spacing = 6f;
            hlg.childAlignment = TextAnchor.MiddleLeft;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = false;
            hlg.childForceExpandHeight = true;
            return go;
        }

        private static Button Pill(Transform host, string text, float width, float height, Action onClick)
        {
            var go = new GameObject("pill", typeof(RectTransform), typeof(Image), typeof(Button), typeof(LayoutElement));
            go.transform.SetParent(host, false);
            var img = go.GetComponent<Image>();
            img.sprite = OnlineWindow.Rounded(Mathf.RoundToInt(height * 0.5f));
            img.type = Image.Type.Sliced;
            var le = go.GetComponent<LayoutElement>();
            le.preferredWidth = width;
            le.minWidth = Mathf.Min(width, 60f);
            le.preferredHeight = le.minHeight = height;
            var t = OnlineWindow.Label(go.transform, text, 14, FontStyle.Bold, WardrobeLook.Label);
            OnlineWindow.Place(t.rectTransform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), new Vector2(6f, 0f), new Vector2(-6f, 0f));
            t.alignment = TextAnchor.MiddleCenter;
            t.raycastTarget = false;
            var b = go.GetComponent<Button>();
            b.targetGraphic = img;
            b.transition = Selectable.Transition.None;
            b.onClick.AddListener(() => onClick());
            return b;
        }

        private static void Mark(Button b, bool on, bool soft)
        {
            if (b == null) return;
            var img = b.targetGraphic as Image;
            var t = b.GetComponentInChildren<Text>();
            if (img != null) img.color = on ? (soft ? WardrobeLook.Button : WardrobeLook.Accent) : (soft ? new Color(0f, 0f, 0f, 0f) : WardrobeLook.Tab);
            if (t != null) t.color = on ? (soft ? WardrobeLook.Bright : WardrobeLook.OnAccent) : WardrobeLook.Faint;
        }

        private static void Clock()
        {
            if (_since == null) return;
            string text;
            switch (_period)
            {
                case 0: text = Lang.T("Последние 60 минут"); break;
                case 1: text = Lang.T("С полуночи по Киеву"); break;
                default: text = Lang.T("Последние 7 дней"); break;
            }
            _since.text = text;
            if (_pause == null) return;
            bool asking = Time.unscaledTime < _wipeUntil;
            string want = asking ? Lang.T("Точно сбросить? Нажми ещё раз") : Lang.T("Сбросить всю статистику");
            if (_pause.text != want) _pause.text = want;
        }

        private static void Wipe()
        {
            if (Time.unscaledTime >= _wipeUntil)
            {
                _wipeUntil = Time.unscaledTime + 4f;
                Clock();
                return;
            }
            _wipeUntil = 0f;
            Haul.Reset();
            _period = 0;
            Fill();
            Clock();
        }

        private static void SaveRect()
        {
            OnlineWindow.SaveRect(Plugin.CfgHaulWindow, _panelGo);
        }
    }
}
