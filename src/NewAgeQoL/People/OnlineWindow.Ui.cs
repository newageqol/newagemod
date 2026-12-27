using System;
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
            _rowPrefab = holder != null ? holder.SmallUserRowPrefab : null;
            if (_rowPrefab == null) throw new Exception("player row prefab not found");
            _resolver = Controllers.Get<UserContextMenuController>().UserContextMenuResolver;

            _panelGo = new GameObject("QoLOnlineWindow", typeof(RectTransform), typeof(Image), typeof(Outline));
            _panelGo.transform.SetParent(canvas.transform, false);
            var prt = (RectTransform)_panelGo.transform;
            prt.anchorMin = prt.anchorMax = new Vector2(0.5f, 0.5f);
            prt.pivot = new Vector2(0.5f, 1f);
            _byClan = Options.OnlineByClan != null && Options.OnlineByClan.Value;
            float h, w; Vector2 pos;
            LoadRect(out pos, out h, out w);
            prt.sizeDelta = new Vector2(w, h);
            prt.anchoredPosition = pos;
            var pimg = _panelGo.GetComponent<Image>();
            pimg.color = Theme.Window;
            pimg.sprite = Ui.Rounded(16);
            pimg.type = Image.Type.Sliced;
            var outline = _panelGo.GetComponent<Outline>();
            outline.effectColor = Theme.Edge;
            outline.effectDistance = new Vector2(1f, -1f);

            var dragGo = new GameObject("drag", typeof(RectTransform), typeof(Image), typeof(DragMove));
            dragGo.transform.SetParent(_panelGo.transform, false);
            Ui.Place((RectTransform)dragGo.transform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -TopH), new Vector2(0f, 0f));
            dragGo.GetComponent<Image>().color = new Color(1f, 1f, 1f, 0.03f);
            var mover = dragGo.GetComponent<DragMove>();
            mover.Target = prt;
            mover.Canvas = canvas;
            mover.OnDone = SaveRect;

            var gripGo = new GameObject("grip", typeof(RectTransform), typeof(Image), typeof(DragResize));
            gripGo.transform.SetParent(_panelGo.transform, false);
            Ui.Place((RectTransform)gripGo.transform, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 0f), new Vector2(0f, GripH));
            gripGo.GetComponent<Image>().color = new Color(1f, 1f, 1f, 0.04f);
            var sizer = gripGo.GetComponent<DragResize>();
            sizer.Target = prt;
            sizer.Canvas = canvas;
            sizer.Min = MinH;
            sizer.OnDone = SaveRect;
            var gripMark = Ui.Label(gripGo.transform, "• • •", 12, FontStyle.Bold, Theme.Faint);
            Ui.Place(gripMark.rectTransform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            gripMark.verticalOverflow = VerticalWrapMode.Overflow;
            gripMark.horizontalOverflow = HorizontalWrapMode.Overflow;
            gripMark.raycastTarget = false;

            var sideGo = new GameObject("gripSide", typeof(RectTransform), typeof(Image), typeof(DragResize));
            sideGo.transform.SetParent(_panelGo.transform, false);
            Ui.Place((RectTransform)sideGo.transform, new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(1f, 0.5f), new Vector2(-GripH, GripH), new Vector2(0f, -TopH));
            sideGo.GetComponent<Image>().color = new Color(1f, 1f, 1f, 0.04f);
            var wider = sideGo.GetComponent<DragResize>();
            wider.Target = prt;
            wider.Canvas = canvas;
            wider.Min = 0f;
            wider.MinWide = MinW;
            wider.OnDone = SaveRect;
            var sideMark = Ui.Label(sideGo.transform, "•\n•\n•", 12, FontStyle.Bold, Theme.Faint);
            Ui.Place(sideMark.rectTransform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);

            _title = Ui.Label(_panelGo.transform, Lang.T("Кто в игре"), 20, FontStyle.Bold, Theme.Bright);
            Ui.Place(_title.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(18f, -45f), new Vector2(150f, -13f));
            _title.raycastTarget = false;
            _title.alignment = TextAnchor.MiddleLeft;
            _title.verticalOverflow = VerticalWrapMode.Truncate;
            _title.resizeTextForBestFit = true;
            _title.resizeTextMinSize = 12;
            _title.resizeTextMaxSize = 20;

            var friends = Ui.MakeGameButton(_panelGo.transform, "", 108f, BarH, SwitchFriends);
            Ui.Place((RectTransform)friends.transform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(156f, -50f), new Vector2(264f, -8f));
            _friendsText = friends.GetComponentInChildren<Text>(true);
            if (_friendsText != null) _friendsText.supportRichText = true;

            _mode = Ui.MakeGameButton(_panelGo.transform, "", 108f, BarH, SwitchMode);
            Ui.Place((RectTransform)_mode.transform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(270f, -50f), new Vector2(378f, -8f));
            _modeText = _mode.GetComponentInChildren<Text>(true);
            if (_modeText != null) _modeText.supportRichText = true;
            PaintMode();

            Friends.Watch();
            if (_friends) Friends.Ask();

            Ui.MakeCloseButton(_panelGo.transform, Close);

            var barGo = new GameObject("bar", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            barGo.transform.SetParent(_panelGo.transform, false);
            Ui.Place((RectTransform)barGo.transform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(16f, -108f), new Vector2(-16f, -66f));
            var hlg = barGo.GetComponent<HorizontalLayoutGroup>();
            hlg.spacing = 8f;
            hlg.childAlignment = TextAnchor.MiddleLeft;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = false;
            hlg.childForceExpandHeight = true;

            _filter = Ui.MakeInput(barGo.transform, 168f, Lang.T("поиск по нику"));
            _filter.text = _query;
            _filter.onValueChanged.AddListener(v => { _query = Norm(v); Rebuild(); });
            _status = Ui.Label(barGo.transform, "", 13, FontStyle.Normal, Theme.Label);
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
            Ui.Place(srt, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), new Vector2(14f, GripH + 6f), new Vector2(-30f, -116f));
            var simg = scrollGo.GetComponent<Image>();
            simg.color = new Color(0f, 0f, 0f, 0.18f);
            simg.sprite = Ui.Rounded(8);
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

        private static void LoadRect(out Vector2 pos, out float h, out float w)
        {
            Ui.LoadRect(Options.OnlineWindow, PanelW, PanelH, MinW, MinH, out pos, out h, out w);
        }

        private static void SaveRect()
        {
            Ui.SaveRect(Options.OnlineWindow, _panelGo);
        }

        private static void MakeScrollbar(Transform host)
        {
            var go = new GameObject("scrollbar", typeof(RectTransform), typeof(Image), typeof(Scrollbar));
            go.transform.SetParent(host, false);
            var rt = (RectTransform)go.transform;
            Ui.Place(rt, new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(1f, 0.5f), new Vector2(-26f, GripH + 6f), new Vector2(-14f, -116f));
            go.GetComponent<Image>().color = Theme.Field;
            var sb = go.GetComponent<Scrollbar>();
            sb.direction = Scrollbar.Direction.BottomToTop;

            var area = new GameObject("area", typeof(RectTransform));
            area.transform.SetParent(go.transform, false);
            Ui.Place((RectTransform)area.transform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), new Vector2(2f, 2f), new Vector2(-2f, -2f));
            var handle = new GameObject("handle", typeof(RectTransform), typeof(Image));
            handle.transform.SetParent(area.transform, false);
            var hrt = (RectTransform)handle.transform;
            Ui.Place(hrt, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            handle.GetComponent<Image>().color = Theme.FieldEdge;
            sb.handleRect = hrt;
            sb.targetGraphic = handle.GetComponent<Image>();
            _scroll.verticalScrollbar = sb;
            _scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.Permanent;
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
