using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace NewAgeQoL
{
    internal static partial class SideButtons
    {
        private static RectTransform Host()
        {
            var deck = Deck();
            if (deck != null) return deck;
            var own = ChatDock.Area;
            return own != null ? own : Area();
        }

        internal static RectTransform Deck()
        {
            if (_deck != null) return (RectTransform)_deck.transform;
            if (ChatDock.Area == null) return null;
            var go = new GameObject("QoLButtons", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            Curtain.Stage(go);
            Object.DontDestroyOnLoad(go);
            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = DeckHigh;
            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 1f;
            UiScale.Own(scaler);
            _deck = canvas;
            Plugin.Trace("[buttons] own button canvas, layer " + DeckHigh);
            return (RectTransform)go.transform;
        }

        internal static void WindowsMoved()
        {
            _shopHot = Time.unscaledTime + 2f;
            _next = 0f;
        }

        internal static bool WindowsHot => Time.unscaledTime < _shopHot;

        private static Component Shopping()
        {
            try
            {
                if (_shop != null && Visible(_shop)) return _shop;
                _shop = null;
                if (InCombat()) return null;
                float now = Time.unscaledTime;
                if (now >= _shopHot)
                {
                    if (now < _shopAt) return null;
                    _shopAt = now + 1f;
                }
                if (now < _shopHot)
                {
                    foreach (var type in ShopTypes)
                    {
                        _shop = Seen(type);
                        if (_shop != null) break;
                    }
                    return _shop;
                }
                _shop = Seen(ShopTypes[_shopTurn]);
                _shopTurn = (_shopTurn + 1) % ShopTypes.Length;
                return _shop;
            }
            catch { return null; }
        }

        private static Component Seen(System.Type type)
        {
            foreach (var one in Object.FindObjectsOfType(type))
                if (one is Component found && Visible(found)) return found;
            return null;
        }

        private static bool Visible(Component one)
        {
            if (one == null || !one.gameObject.activeInHierarchy) return false;
            var rt = one.transform as RectTransform;
            if (rt == null || rt.rect.width < 4f || rt.rect.height < 4f) return false;
            one.GetComponentsInParent(false, Groups);
            foreach (var group in Groups)
                if (group != null && group.alpha < 0.05f) return false;
            var canvas = one.GetComponentInParent<Canvas>();
            return canvas != null && canvas.isActiveAndEnabled;
        }

        private static RectTransform Slider(RectTransform parent, int which)
        {
            if (_deck == null || parent != (RectTransform)_deck.transform) return parent;
            var had = which == 1 ? _slideRight : _slideLeft;
            if (had != null) return had;
            var rt = new GameObject(which == 1 ? "QoLSlideRight" : "QoLSlideLeft", typeof(RectTransform)).GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            if (which == 1) _slideRight = rt; else _slideLeft = rt;
            return rt;
        }

        internal static bool Bare()
        {
            if (_bareFrame == Time.frameCount) return _bare;
            _bareFrame = Time.frameCount;
            _bare = true;
            try
            {
                foreach (var cam in Camera.allCameras)
                {
                    if (cam == Backdrop.Cam || cam.targetTexture != null || !cam.isActiveAndEnabled) continue;
                    if (cam.clearFlags != CameraClearFlags.Skybox && cam.clearFlags != CameraClearFlags.SolidColor) continue;
                    var r = cam.rect;
                    if (r.width < 0.99f || r.height < 0.99f) continue;
                    _bare = false;
                    return false;
                }
            }
            catch { _bare = false; }
            return _bare;
        }

        private static void Cameras()
        {
            try
            {
                var line = new System.Text.StringBuilder();
                foreach (var cam in Camera.allCameras)
                    line.Append(" | ").Append(cam.name).Append(" clear ").Append(cam.clearFlags).Append(" depth ").Append(cam.depth)
                        .Append(cam.targetTexture != null ? " to texture" : "").Append(" rect ").Append(cam.rect.width.ToString("0.00")).Append('x').Append(cam.rect.height.ToString("0.00"));
                Plugin.Trace("[buttons] cameras when the window opened:" + (line.Length > 0 ? line.ToString() : " none") + ", screen bare " + Bare());
            }
            catch (System.Exception e) { Plugin.Caught("[buttons] cameras: " + e.Message); }
        }

        private static void GiveBack()
        {
            if (_borrowed == null || (Time.unscaledTime < _borrowUntil && _away < 1f && _snap != null)) return;
            var cam = _borrowed;
            _borrowed = null;
            try
            {
                if (cam != null && SnapshotCamera?.GetValue(null) as Camera == cam && Object.FindObjectOfType<BackgroundScreenshotMaker>() != null)
                    cam.gameObject.SetActive(false);
            }
            catch (System.Exception e) { Plugin.Caught("[buttons] camera back: " + e.Message); }
        }

        internal static void ScreenshotTaken(Component maker)
        {
            try
            {
                if (maker == null || _deck == null) return;
                bool shop = false;
                foreach (var type in ShopTypes)
                    if (maker.GetComponentInChildren(type, true) != null || maker.GetComponentInParent(type) != null) { shop = true; break; }
                if (!shop) return;
                _snap = maker;
                _wantAway = true;
                _told = true;
                WindowsMoved();
                var cam = SnapshotCamera?.GetValue(null) as Camera;
                if (cam != null && !cam.gameObject.activeSelf)
                {
                    cam.gameObject.SetActive(true);
                    _borrowed = cam;
                    _borrowUntil = Time.unscaledTime + 1.5f;
                }
                Plugin.Trace("[buttons] shop window took the scene snapshot, side buttons slide away" + (_borrowed != null ? " with the game camera kept on for the slide" : ""));
            }
            catch (System.Exception e) { Plugin.Caught("[buttons] snapshot: " + e.Message); }
        }

        private static void Veil(bool hide)
        {
            if (_deck == null) return;
            if (_deckGroup == null) _deckGroup = _deck.GetComponent<CanvasGroup>() ?? _deck.gameObject.AddComponent<CanvasGroup>();
            float e = _away * _away * (3f - 2f * _away);
            float want = hide ? 0f : 1f - e;
            if (_deckGroup.alpha != want) _deckGroup.alpha = want;
        }

        private static void Slide()
        {
            GiveBack();
            float target = _wantAway ? 1f : 0f;
            if (Mathf.Approximately(_away, target)) { Veil(false); _bareSince = -1f; return; }
            if (_wantAway && Bare())
            {
                _away = 1f;
                Veil(true);
                if (!_told) { _told = true; Plugin.Trace("[buttons] game camera off under the window, side buttons hidden at once"); }
                return;
            }
            if (Bare() && (_bareSince < 0f || Time.unscaledTime - _bareSince < 1.5f))
            {
                if (_bareSince < 0f) _bareSince = Time.unscaledTime;
                Veil(true);
                if (!_told) { _told = true; Plugin.Trace("[buttons] game camera off and window background not drawn yet, side buttons held still"); }
                return;
            }
            Veil(false);
            _away = Mathf.MoveTowards(_away, target, Time.unscaledDeltaTime / SlideTime);
            float e = _away * _away * (3f - 2f * _away);
            float half = _deck != null ? ((RectTransform)_deck.transform).rect.width * 0.5f : 960f;
            if (_slideLeft != null && _panel != null) _slideLeft.anchoredPosition = new Vector2(e * Out(_panel, half), 0f);
            if (_slideRight != null && _panelRight != null) _slideRight.anchoredPosition = new Vector2(e * Out(_panelRight, half), 0f);
            if (_away <= 0f || _away >= 1f) Plugin.Trace("[buttons] side buttons " + (_away >= 1f ? "slid away under a window" : "slid back"));
        }

        private static float Out(RectTransform panel, float half)
        {
            float left = panel.anchoredPosition.x;
            float right = left + panel.rect.width;
            return left + right < 0f ? -(right + half + 20f) : half - left + 20f;
        }

        private static void Layer()
        {
            if (_deck == null) return;
            int order = DeckHigh;
            var shop = Shopping();
            if (shop == null && _snap != null && _snap.gameObject.activeInHierarchy) shop = _snap;
            if (shop != null && !_wantAway) { _told = false; Cameras(); }
            _wantAway = shop != null;
            if (shop != null && _away >= 1f)
            {
                var canvas = shop.GetComponentInParent<Canvas>();
                var root = canvas != null ? canvas.rootCanvas : null;
                order = (root != null ? root.sortingOrder : 0) - 1;
                if (order > DeckHigh) order = DeckHigh;
            }
            if (_deck.sortingOrder == order) return;
            _deck.sortingOrder = order;
            Plugin.Trace("[buttons] button layer: " + order);
        }

        private static int Side(Entry entry) => entry.Pop ? 2 : entry.Right ? 1 : 0;

        private static int SeatOf(Entry entry, bool fight) => fight && entry.FightSeat >= 0 ? entry.FightSeat : entry.Seat;

        private static bool Docked(RectTransform panel) => panel != null && (panel == _panelRight || panel == _panelPop);

        private static RectTransform PanelNo(int which) => which == 2 ? _panelPop : which == 1 ? _panelRight : _panel;

        private static RectTransform Panel(RectTransform parent, int which)
        {
            var had = PanelNo(which);
            if (had != null) return had;
            if (parent == null) return null;

            var go = new GameObject(which == 2 ? "QoLPanelPop" : which == 1 ? "QoLPanelRight" : "QoLPanel", typeof(RectTransform), typeof(Image));
            go.transform.SetParent(Slider(parent, which == 2 ? 1 : which), false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.localScale = Vector3.one;
            rt.sizeDelta = new Vector2(_cellSide, _cellSide);

            var back = go.GetComponent<Image>();
            back.color = WardrobeLook.Window;
            back.sprite = OnlineWindow.Rounded(16);
            back.type = Image.Type.Sliced;
            WardrobeLook.Frame(go, WardrobeLook.Edge);
            back.raycastTarget = which == 2;

            if (which == 2) { _panelPop = rt; rt.SetAsLastSibling(); }
            else if (which == 1) _panelRight = rt;
            else _panel = rt;
            return rt;
        }

        private static void Rebuild()
        {
            foreach (var b in Buttons)
            {
                if (b.Go != null) Object.Destroy(b.Go);
                b.Go = null;
                b.Icon = null;
                b.Frame = null;
                b.Back = null;
                b.Count = null;
                b.Said = null;
            }
            if (_panel != null) Object.Destroy(_panel.gameObject);
            if (_panelRight != null) Object.Destroy(_panelRight.gameObject);
            if (_panelPop != null) Object.Destroy(_panelPop.gameObject);
            _panel = null;
            _panelRight = null;
            _panelPop = null;
            if (_status != null) { Object.Destroy(_status.gameObject); _status = null; }
            if (_hint != null) { Object.Destroy(_hint.gameObject); _hint = null; }
        }

        private static void LayoutSide(int which, float side, float step)
        {
            var panel = PanelNo(which);
            if (panel == null) return;
            bool fixedSeats = which >= 1;

            int shown = 0, visible = 0;
            foreach (var b in Buttons)
            {
                if (b.Go == null || Side(b) != which) continue;
                if (fixedSeats ? Alive(b) : Shown(b)) shown++;
                if (Shown(b)) visible++;
            }
            if (shown == 0 || visible == 0)
            {
                Size(panel, new Vector2(side, side));
                if (panel.gameObject.activeSelf) panel.gameObject.SetActive(false);
                return;
            }
            if (!panel.gameObject.activeSelf) panel.gameObject.SetActive(true);

            int perColumn = which == 2 ? Mathf.Max(1, Mathf.CeilToInt(shown / (float)PopColumns))
                : which == 1 ? Stack(shown, step)
                : InCombat() ? 1
                : Mathf.Max(1, Mathf.FloorToInt((Space() - Pad * 2f + Gap) / step));
            int columns = (shown + perColumn - 1) / perColumn;
            int rows = Mathf.Min(shown, perColumn);

            float high = rows * side + (rows - 1) * Gap + Pad * 2f;
            float top = high * 0.5f - Pad - side * 0.5f;
            Order.Clear();
            foreach (var b in Buttons)
            {
                if (b.Go == null || Side(b) != which) continue;
                if (fixedSeats ? !Alive(b) : !Shown(b)) continue;
                Order.Add(b);
            }
            _orderFight = InCombat();
            Order.Sort(ByOrder);
            columns = (Order.Count + perColumn - 1) / perColumn;
            float wide = columns * side + (columns - 1) * Gap + Pad * 2f;
            Size(panel, new Vector2(wide, high));
            float first = -wide * 0.5f + Pad + side * 0.5f;
            for (int seat = 0; seat < Order.Count; seat++)
            {
                var b = Order[seat];
                if (b == null) continue;
                int column = seat / perColumn;
                int row = seat % perColumn;
                var rt = (RectTransform)b.Go.transform;
                var spot = new Vector2(first + step * column, top - step * row);
                if (rt.anchoredPosition != spot) rt.anchoredPosition = spot;
            }
            Order.Clear();
            Stand(panel, which);
        }

        private static void Size(RectTransform panel, Vector2 size)
        {
            if (panel.sizeDelta != size) panel.sizeDelta = size;
        }

        private static float Room()
        {
            var parent = Host();
            if (parent == null || parent.rect.width < 10f) return 0f;
            var canvas = parent.GetComponentInParent<Canvas>();
            float scale = canvas != null && canvas.scaleFactor > 0.01f ? canvas.scaleFactor : 1f;
            return Mathf.Max(0f, ChatDock.LeftPixels / scale - Gap * 2f);
        }

        private static int Stack(int shown, float step)
        {
            float room = Room();
            if (room < 1f || shown <= 0) return PerColumn;
            int fits = Mathf.Max(1, Mathf.FloorToInt((room - Pad * 2f + Gap) / step));
            return Mathf.Max(PerColumn, Mathf.CeilToInt(shown / (float)fits));
        }

        private static void Stand(RectTransform panel, int which)
        {
            var parent = Host();
            if (parent == null || panel == null) return;

            Vector2 size = panel.sizeDelta;
            Rect area = parent.rect;
            float x, y;
            if (which == 2)
            {
                var dock = _panelRight;
                if (dock == null) return;
                Vector2 low = dock.anchoredPosition;
                x = Mathf.Max(area.xMin + Gap, low.x + dock.sizeDelta.x - size.x);
                y = Mathf.Min(low.y + dock.sizeDelta.y + Gap, area.yMax - Gap - size.y);
            }
            else if (which >= 1)
            {
                var canvas = parent.GetComponentInParent<Canvas>();
                float scale = canvas != null && canvas.scaleFactor > 0.01f ? canvas.scaleFactor : 1f;
                float dockLeft = area.xMin + ChatDock.LeftPixels / scale;

                x = Mathf.Max(area.xMin + Gap, dockLeft - Gap - size.x);
                y = area.yMin + Gap;
            }
            else
            {
                x = area.xMin + Gap;
                y = Mathf.Clamp(TopFor(area) - size.y, area.yMin + Gap, area.yMax - size.y);
            }

            var corner = new Vector2(0f, 0f);
            if (panel.pivot != corner) panel.pivot = corner;
            var middle = new Vector2(0.5f, 0.5f);
            if (panel.anchorMin != middle) panel.anchorMin = middle;
            if (panel.anchorMax != middle) panel.anchorMax = middle;

            var want = new Vector2(x, y);
            if ((panel.anchoredPosition - want).sqrMagnitude <= 4f) return;
            panel.anchoredPosition = want;
        }

        private static float TopFor(Rect area)
        {
            if (InCombat()) return area.yMax - FightTop;
            return area.yMax - LeftColumn.TopHeight() - Gap;
        }

        internal static bool AtRightSide
        {
            get
            {
                var panel = PanelRect;
                if (panel == null) return false;
                var parent = panel.parent as RectTransform;
                if (parent == null || parent.rect.width < 1f) return false;
                Vector2 center = parent.InverseTransformPoint(panel.TransformPoint(panel.rect.center));
                return center.x > parent.rect.width * 0.25f;
            }
        }

        internal static RectTransform PanelRect => _panelRight != null ? _panelRight : _panel;

        internal static RectTransform PanelOf(string name)
        {
            var rect = ButtonRect(name);
            var panel = rect != null ? rect.parent as RectTransform : null;
            return panel != null ? panel : PanelRect;
        }

        private static RectTransform Root(RectTransform any)
        {
            var canvas = any.GetComponentInParent<Canvas>();
            if (canvas == null) return any;
            var root = canvas.rootCanvas != null ? canvas.rootCanvas : canvas;
            return (RectTransform)root.transform;
        }

        private static void Layout()
        {
            if (_panel == null) return;
            float side = _cellSide;
            float step = side + Gap;
            LayoutSide(0, side, step);
            LayoutSide(1, side, step);
            LayoutSide(2, side, step);
        }

        private static bool Alive(Entry entry)
        {
            return entry != null && (entry.Enabled == null || entry.Enabled());
        }

        private static bool Shown(Entry entry)
        {
            if (!Alive(entry)) return false;
            if (entry.Pop && !_popOpen) return false;
            return entry.Fight || !InCombat();
        }

        private static Entry Anchor()
        {
            foreach (var b in Buttons) if (b.Go != null && Shown(b)) return b;
            return null;
        }

        internal static RectTransform ButtonRect(string name)
        {
            var entry = Named(name);
            return entry != null && entry.Go != null ? (RectTransform)entry.Go.transform : null;
        }

        internal static float RowOf(string name)
        {
            var entry = Named(name);
            if (entry == null || entry.Go == null) return 0f;
            return ((RectTransform)entry.Go.transform).anchoredPosition.y;
        }

        private static Entry Named(string name)
        {
            foreach (var b in Buttons) if (b.Name == name) return b;
            return null;
        }

        internal static Font GameFont()
        {
            var holder = VisualPrefabsHolder.Instance;
            if (holder != null && holder.BoldStandardFont != null) return holder.BoldStandardFont;
            foreach (var f in Resources.FindObjectsOfTypeAll<Font>()) return f;
            return null;
        }
    }
}
