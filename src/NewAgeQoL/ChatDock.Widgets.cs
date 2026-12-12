using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using HarmonyLib;
using TMPro;
using Transport.Messages.Common.User;
using Transport.Messages.Responses.Chat;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace NewAgeQoL
{
    internal static partial class ChatDock
    {
        private static void Draggable(ChatPanelContent view)
        {
            try
            {
                var scroll = AccessTools.Field(typeof(ChatPanelContent), "ScrollRect")?.GetValue(view) as ScrollRect;
                var bar = scroll != null ? scroll.verticalScrollbar : null;
                if (bar == null) { Plugin.Trace("[dock] chat scrollbar not found"); return; }
                bar.interactable = true;
                if (!bar.gameObject.activeSelf) bar.gameObject.SetActive(true);
                foreach (var art in bar.GetComponentsInChildren<Image>(true))
                    if (art != null) art.raycastTarget = true;
                var own = bar.GetComponent<Image>();
                if (own != null)
                {
                    own.raycastTarget = true;
                    own.sprite = OnlineWindow.Rounded(8);
                    own.type = Image.Type.Sliced;
                    own.color = WardrobeLook.Card;
                }
                var handle = bar.handleRect != null ? bar.handleRect.GetComponent<Image>() : null;
                if (handle != null)
                {
                    handle.raycastTarget = true;
                    handle.sprite = OnlineWindow.Rounded(8);
                    handle.type = Image.Type.Sliced;
                    handle.color = WardrobeLook.FieldEdge;
                    bar.targetGraphic = handle;
                }
                bar.transition = Selectable.Transition.ColorTint;
                var tints = bar.colors;
                tints.normalColor = Color.white;
                tints.highlightedColor = new Color(1.3f, 1.3f, 1.3f, 1f);
                tints.pressedColor = new Color(1.5f, 1.5f, 1.5f, 1f);
                tints.selectedColor = Color.white;
                bar.colors = tints;
                Plugin.Trace("[dock] chat scrollbar: " + bar.name + ", handle " + (bar.handleRect != null ? bar.handleRect.name : "none"));
            }
            catch (Exception e) { Plugin.Caught("[dock] chat scrollbar: " + e.Message); }
        }

        private static void Smaller(ChatPanelContent view)
        {
            try
            {
                var body = AccessTools.Field(typeof(ChatPanelContent), "Text")?.GetValue(view) as Component;
                if (body == null) return;
                var size = AccessTools.Property(body.GetType(), "fontSize");
                if (size == null) return;
                float now = (float)size.GetValue(body, null);
                if (now <= 1f) return;
                _textBase = Mathf.Max(9f, now * 0.6f);
                size.SetValue(body, TextSize, null);
                Plugin.Trace("[dock] chat font " + _textBase.ToString("0.0") + " × " + TextScale.ToString("0.00"));
            }
            catch (Exception e) { Plugin.Caught("[dock] chat font: " + e.Message); }
        }

        internal const float LeastScale = 0.8f;
        internal const float MostScale = 2f;
        private static float _textBase = -1f;

        internal static TMP_Text ChatInk => _ink;

        internal static float TextScale =>
            Plugin.CfgChatTextScale != null ? Mathf.Clamp(Plugin.CfgChatTextScale.Value, LeastScale, MostScale) : 1f;

        internal static float TextSize => (_textBase > 0f ? _textBase : 11f) * TextScale;

        internal static void Rescale()
        {
            try
            {
                if (_ink == null || _textBase <= 0f) return;
                float want = TextSize;
                if (Mathf.Abs(_ink.fontSize - want) < 0.01f) return;
                _ink.fontSize = want;
                Redraw();
            }
            catch (Exception e) { Plugin.Caught("[dock] chat font resize: " + e.Message); }
        }

        private static void Clicked(IChatLinkData data)
        {
            try
            {
                var player = data as PlayerChatLink;
                if (player != null)
                {
                    bool right = _asMenu || Input.GetMouseButton(1) || Input.GetMouseButtonUp(1);
                    Plugin.Trace("[dock] click on nick " + player.Login + (right ? " right" : " left"));
                    if (right) { Menu(player.PlayerId, player.Login); return; }
                    Recipient(player.PlayerId, player.Login);
                    return;
                }
                if (data != null) data.Execute();
            }
            catch (Exception e) { Plugin.Caught("[dock] chat link: " + e.Message); }
        }

        internal static bool NameMenu(Component handler)
        {
            try
            {
                if (_view == null || handler == null) return false;
                var tmp = AccessTools.Field(typeof(TextClickHandler), "textMeshPro")?.GetValue(handler) as TMP_Text;
                if (tmp == null) return false;
                int at = TMP_TextUtilities.FindIntersectingLink(tmp, Input.mousePosition, null);
                if (at < 0) return false;
                int id;
                if (!int.TryParse(tmp.textInfo.linkInfo[at].GetLinkID(), out id)) return false;
                if (ChatLinks.Has(id)) return false;
                _asMenu = true;
                try { AccessTools.Method(typeof(ChatPanelContent), "OnClick")?.Invoke(_view, new object[] { id }); }
                finally { _asMenu = false; }
                return true;
            }
            catch (Exception e) { Plugin.Caught("[dock] line menu: " + e.Message); return false; }
        }

        private static Sprite Hood(bool down)
        {
            if (down && _capDown != null) return _capDown;
            if (!down && _capUp != null) return _capUp;
            const int radius = 4;
            int size = radius * 2 + 8;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float dx = x < radius ? radius - x - 0.5f : (x >= size - radius ? x - (size - radius) + 0.5f : 0f);
                    float dy = down
                        ? (y < radius ? radius - y - 0.5f : 0f)
                        : (y >= size - radius ? y - (size - radius) + 0.5f : 0f);
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = d <= radius - 1f ? 1f : (d >= radius ? 0f : radius - d);
                    px[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
                }
            tex.SetPixels32(px);
            tex.Apply();
            var made = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect,
                new Vector4(radius, radius, radius, radius));
            if (down) _capDown = made; else _capUp = made;
            return made;
        }

        private static Button Sheet(Transform host, string title, int index, float width)
        {
            var button = Leaf(host, title, width, out var label);
            SheetLabels[index] = label;
            button.onClick.AddListener(() => Show(index));
            return button;
        }

        private static Button Leaf(Transform host, string title, float width, out Text label)
        {
            var go = new GameObject("tab", typeof(RectTransform), typeof(Image), typeof(Outline), typeof(Button), typeof(LayoutElement));
            go.transform.SetParent(host, false);
            var back = go.GetComponent<Image>();
            back.sprite = Hood(_tabsDown);
            back.type = Image.Type.Sliced;
            back.color = WardrobeLook.Tab;
            var edge = go.GetComponent<Outline>();
            edge.effectColor = WardrobeLook.Edge;
            edge.effectDistance = new Vector2(1f, -1f);
            var size = go.GetComponent<LayoutElement>();
            size.preferredWidth = width;
            size.minWidth = width;
            label = OnlineWindow.Label(go.transform, title, 9, FontStyle.Bold, WardrobeLook.Label);
            label.horizontalOverflow = HorizontalWrapMode.Overflow;
            label.verticalOverflow = VerticalWrapMode.Overflow;
            label.raycastTarget = false;
            OnlineWindow.Place(label.rectTransform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                new Vector2(3f, 0f), new Vector2(-3f, 0f));
            return Lit(go.GetComponent<Button>(), back);
        }

        private static Button Lit(Button button, Image face)
        {
            button.targetGraphic = face;
            var colors = button.colors;
            colors.highlightedColor = new Color(1.25f, 1.25f, 1.25f, 1f);
            colors.pressedColor = new Color(0.8f, 0.8f, 0.8f, 1f);
            colors.selectedColor = Color.white;
            colors.disabledColor = new Color(0.55f, 0.55f, 0.55f, 0.6f);
            button.colors = colors;
            return button;
        }

        private static void Tip(Button button, string text, bool below = false)
        {
            if (button == null) return;
            var watch = button.gameObject.AddComponent<HoverWatch>();
            var rt = (RectTransform)button.transform;
            watch.OnEnter = () => ShowTip(rt, text, below);
            watch.OnExit = HideTip;
        }

        private static void ShowTip(RectTransform near, string text, bool below = false)
        {
            try
            {
                if (_canvasGo == null || near == null) return;
                if (_tipGo == null)
                {
                    _tipGo = new GameObject("tip", typeof(RectTransform), typeof(Image), typeof(Outline));
                    _tipGo.transform.SetParent(_canvasGo.transform, false);
                    var back = _tipGo.GetComponent<Image>();
                    back.color = WardrobeLook.Popup;
                    back.sprite = OnlineWindow.Rounded(8);
                    back.type = Image.Type.Sliced;
                    back.raycastTarget = false;
                    var edge = _tipGo.GetComponent<Outline>();
                    edge.effectColor = WardrobeLook.Edge;
                    edge.effectDistance = new Vector2(1f, -1f);
                    _tipText = OnlineWindow.Label(_tipGo.transform, "", 12, FontStyle.Normal, WardrobeLook.Bright);
                    _tipText.raycastTarget = false;
                    _tipText.horizontalOverflow = HorizontalWrapMode.Overflow;
                    OnlineWindow.Place(_tipText.rectTransform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), new Vector2(8f, 2f), new Vector2(-8f, -2f));
                }
                _tipText.text = text;
                var trt = (RectTransform)_tipGo.transform;
                trt.anchorMin = trt.anchorMax = new Vector2(0.5f, 0.5f);
                trt.pivot = new Vector2(0.5f, below ? 1f : 0f);
                trt.sizeDelta = new Vector2(_tipText.preferredWidth + 18f, 22f);
                var corners = new Vector3[4];
                near.GetWorldCorners(corners);
                var edgeAt = below ? (corners[0] + corners[3]) * 0.5f : (corners[1] + corners[2]) * 0.5f;
                var point = RectTransformUtility.WorldToScreenPoint(null, edgeAt);
                Vector2 spot;
                var root = (RectTransform)_canvasGo.transform;
                if (RectTransformUtility.ScreenPointToLocalPointInRectangle(root, point, null, out spot))
                    trt.anchoredPosition = spot + new Vector2(0f, below ? -4f : 4f);
                _tipGo.SetActive(true);
                _tipGo.transform.SetAsLastSibling();
            }
            catch (Exception e) { Plugin.Caught("[dock] button hint: " + e.Message); }
        }

        private static void HideTip()
        {
            if (_tipGo != null) _tipGo.SetActive(false);
        }

        internal static void SlowTip(GameObject go, Func<string> text)
        {
            if (go == null || text == null || go.GetComponent<SlowHover>() != null) return;
            go.AddComponent<SlowHover>().Text = text;
        }

        internal static void TipNear(RectTransform near, string text) => ShowTip(near, text);

        internal static void TipOff() => HideTip();

        private static Button Pic(Transform host, Sprite sprite, Action click, Color? tint = null, Color? face = null)
        {
            var go = new GameObject("button", typeof(RectTransform), typeof(Image), typeof(Button), typeof(LayoutElement));
            go.transform.SetParent(host, false);
            var back = go.GetComponent<Image>();
            back.color = face ?? WardrobeLook.Button;
            back.sprite = OnlineWindow.Rounded(8);
            back.type = Image.Type.Sliced;
            var size = go.GetComponent<LayoutElement>();
            size.preferredWidth = KeySide;
            size.minWidth = KeySide;
            var iconGo = new GameObject("icon", typeof(RectTransform), typeof(Image));
            iconGo.transform.SetParent(go.transform, false);
            OnlineWindow.Place((RectTransform)iconGo.transform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                new Vector2(5f, 5f), new Vector2(-5f, -5f));
            var icon = iconGo.GetComponent<Image>();
            icon.sprite = sprite;
            icon.preserveAspect = true;
            icon.raycastTarget = false;
            icon.color = tint ?? WardrobeLook.Bright;
            var button = Lit(go.GetComponent<Button>(), back);
            button.onClick.AddListener(() => click());
            return button;
        }

        private static Button Key(Transform host, string title, float width, Action click)
        {
            var go = new GameObject("button", typeof(RectTransform), typeof(Image), typeof(Button), typeof(LayoutElement));
            go.transform.SetParent(host, false);
            var back = go.GetComponent<Image>();
            back.color = WardrobeLook.Button;
            back.sprite = OnlineWindow.Rounded(8);
            back.type = Image.Type.Sliced;
            var size = go.GetComponent<LayoutElement>();
            size.preferredWidth = width;
            size.minWidth = width;
            var label = OnlineWindow.Label(go.transform, title, 12, FontStyle.Bold, WardrobeLook.Bright);
            OnlineWindow.Place(label.rectTransform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                new Vector2(3f, 2f), new Vector2(-3f, -2f));
            label.resizeTextForBestFit = true;
            label.resizeTextMinSize = 9;
            label.resizeTextMaxSize = 12;
            var button = Lit(go.GetComponent<Button>(), back);
            button.onClick.AddListener(() => click());
            return button;
        }

        private static GameObject Chip(Transform host)
        {
            var go = new GameObject("chip", typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(host, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = new Vector2(0f, 0f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 0.5f);
            rt.offsetMin = new Vector2(9f, 1f);
            rt.offsetMax = new Vector2(9f, -1f);
            rt.sizeDelta = new Vector2(0f, rt.sizeDelta.y);

            var markGo = new GameObject("mark", typeof(RectTransform), typeof(Image));
            markGo.transform.SetParent(go.transform, false);
            _chipMark = markGo.GetComponent<Image>();
            _chipMark.color = ChipPicked;
            _chipMark.raycastTarget = false;
            markGo.SetActive(false);
            _chipText = OnlineWindow.Label(go.transform, "", 13, FontStyle.Bold, WardrobeLook.Accent);
            _chipText.alignment = TextAnchor.MiddleLeft;
            _chipText.horizontalOverflow = HorizontalWrapMode.Overflow;
            _chipText.verticalOverflow = VerticalWrapMode.Overflow;
            OnlineWindow.Place(_chipText.rectTransform, Vector2.zero, Vector2.one, new Vector2(0f, 0.5f), Vector2.zero, Vector2.zero);
            _chipBack = go.GetComponent<Image>();
            _chipBack.color = ChipIdle;
            _chipBack.raycastTarget = true;
            go.GetComponent<Button>().transition = Selectable.Transition.None;
            var trigger = go.AddComponent<EventTrigger>();
            var down = new EventTrigger.Entry { eventID = EventTriggerType.PointerDown };
            down.callback.AddListener(data =>
            {
                var press = data as PointerEventData;
                if (press == null || press.button != PointerEventData.InputButton.Left || _to <= 0) return;
                Pick(true);
            });
            trigger.triggers.Add(down);
            var enter = new EventTrigger.Entry { eventID = EventTriggerType.PointerEnter };
            enter.callback.AddListener(_ => _chipHover = true);
            trigger.triggers.Add(enter);
            var leave = new EventTrigger.Entry { eventID = EventTriggerType.PointerExit };
            leave.callback.AddListener(_ => _chipHover = false);
            trigger.triggers.Add(leave);
            var entry = new EventTrigger.Entry { eventID = EventTriggerType.PointerClick };
            entry.callback.AddListener(data =>
            {
                var click = data as PointerEventData;
                if (click == null || click.button != PointerEventData.InputButton.Right || _to <= 0) return;
                Plugin.Trace("[dock] right click on recipient " + _toName);
                Menu(_to, _toName);
            });
            trigger.triggers.Add(entry);
            go.SetActive(false);
            return go;
        }
    }

    internal sealed class SlowHover : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler
    {
        private const float Delay = 1.5f;
        internal Func<string> Text;
        private float _at = -1f;
        private bool _shown;

        public void OnPointerEnter(PointerEventData e) => _at = Time.unscaledTime + Delay;

        public void OnPointerExit(PointerEventData e) => Stop();

        public void OnPointerDown(PointerEventData e) => Stop();

        private void OnDisable() => Stop();

        private void Update()
        {
            if (_at < 0f || _shown || Time.unscaledTime < _at) return;
            _at = -1f;
            string text = null;
            try { text = Text?.Invoke(); }
            catch (Exception e) { Plugin.Caught("[hint] slow hint text: " + e.Message); }
            if (string.IsNullOrEmpty(text)) return;
            _shown = true;
            ChatDock.TipNear((RectTransform)transform, text);
        }

        private void Stop()
        {
            _at = -1f;
            if (!_shown) return;
            _shown = false;
            ChatDock.TipOff();
        }
    }
}
