using System;
using System.Collections.Generic;
using System.Globalization;
using BepInEx.Configuration;
using UnityEngine;
using UnityEngine.UI;

namespace NewAgeQoL
{
    internal static class Ui
    {
        private const float InputH = 42f;

        private static Sprite _round16;
        private static Sprite _round8;
        private static Sprite _disc, _ring;
        private static readonly Dictionary<int, Sprite> Rounds =
            new Dictionary<int, Sprite>();

        internal static void Place(RectTransform rt, Vector2 min, Vector2 max, Vector2 pivot, Vector2 offMin, Vector2 offMax)
        {
            rt.anchorMin = min; rt.anchorMax = max; rt.pivot = pivot;
            rt.offsetMin = offMin; rt.offsetMax = offMax;
        }

        internal static void At(RectTransform rt, float x, float y, float w, float h)
        {
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(x, -y);
            rt.sizeDelta = new Vector2(w, h);
        }

        internal static void Stretch(RectTransform rt, float left, float right)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.offsetMin = new Vector2(left, 0f);
            rt.offsetMax = new Vector2(-right, 0f);
        }

        internal static bool Inside(RectTransform rect, Camera eye)
        {
            return rect != null && rect.gameObject.activeInHierarchy
                && RectTransformUtility.RectangleContainsScreenPoint(rect, Input.mousePosition, eye);
        }

        internal static Font Font()
        {
            try
            {
                var holder = VisualPrefabsHolder.Instance;
                if (holder != null && holder.StandardFont != null) return holder.StandardFont;
            }
            catch (Exception slip) { Journal.Slip("[ui] font", slip); }
            return Resources.GetBuiltinResource<Font>("Arial.ttf");
        }

        internal static Font BoldFont()
        {
            var holder = VisualPrefabsHolder.Instance;
            if (holder != null && holder.BoldStandardFont != null) return holder.BoldStandardFont;
            foreach (var f in Resources.FindObjectsOfTypeAll<Font>()) return f;
            return null;
        }

        internal static Text Label(Transform host, string text, int size, FontStyle style, Color color)
        {
            var go = new GameObject("text", typeof(RectTransform), typeof(Text));
            go.transform.SetParent(host, false);
            var t = go.GetComponent<Text>();
            t.font = Font();
            t.fontSize = size;
            t.fontStyle = style;
            t.color = color;
            t.alignment = TextAnchor.MiddleCenter;
            t.text = text;
            return t;
        }

        internal static Text Line(Transform host, int size, FontStyle style, Color color)
        {
            var label = Label(host, "", size, style, color);
            label.alignment = TextAnchor.UpperLeft;
            label.horizontalOverflow = HorizontalWrapMode.Wrap;
            label.verticalOverflow = VerticalWrapMode.Overflow;
            label.raycastTarget = false;
            label.gameObject.AddComponent<LayoutElement>();
            return label;
        }

        internal static void Set(Text label, string text)
        {
            if (label != null && label.text != text) label.text = text;
        }

        internal static string Paint(string text, Color color) => "<color=#" + ColorUtility.ToHtmlStringRGB(color) + ">" + text + "</color>";

        internal static bool Typing()
        {
            var system = UnityEngine.EventSystems.EventSystem.current;
            var picked = system != null ? system.currentSelectedGameObject : null;
            var field = picked != null ? picked.GetComponent<UnityEngine.UI.InputField>() : null;
            return field != null && field.isFocused;
        }

        internal static RectTransform Box(Transform parent, string name, float x, float y, float w, float h, Color color, int radius)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            At(rt, x, y, w, h);
            var img = go.GetComponent<Image>();
            img.color = color;
            img.sprite = Rounded(radius);
            img.type = Image.Type.Sliced;
            return rt;
        }

        internal static RectTransform PlainButton(Transform host, string text, Action click, bool red)
        {
            var go = new GameObject(red ? "red" : "button", typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(host, false);
            var image = go.GetComponent<Image>();
            image.sprite = Rounded(8);
            image.type = Image.Type.Sliced;
            image.color = red ? Theme.Danger : Theme.Button;
            var label = Label(go.transform, text, 15, FontStyle.Bold, red ? Theme.DangerText : Theme.Bright);
            Place(label.rectTransform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), new Vector2(10f, 4f), new Vector2(-10f, -4f));
            label.alignment = TextAnchor.MiddleCenter;
            label.resizeTextForBestFit = true;
            label.resizeTextMinSize = 10;
            label.resizeTextMaxSize = 15;
            var button = go.GetComponent<Button>();
            button.targetGraphic = image;
            var colors = button.colors;
            colors.highlightedColor = new Color(1.25f, 1.25f, 1.25f, 1f);
            colors.pressedColor = new Color(0.8f, 0.8f, 0.8f, 1f);
            colors.disabledColor = new Color(0.55f, 0.55f, 0.55f, 0.6f);
            button.colors = colors;
            button.onClick.AddListener(() =>
            {
                try { click(); }
                catch (Exception e) { Journal.Warn("[ui] button: " + e.Message); }
            });
            return (RectTransform)go.transform;
        }

        internal static Button Arrow(Transform parent, string text, Action click)
        {
            var go = new GameObject("arrow", typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            var img = go.GetComponent<Image>();
            img.sprite = Rounded(8);
            img.type = Image.Type.Sliced;
            img.color = Theme.Button;
            var button = go.GetComponent<Button>();
            button.targetGraphic = img;
            var colors = button.colors;
            colors.highlightedColor = new Color(1.3f, 1.3f, 1.3f, 1f);
            colors.pressedColor = new Color(0.8f, 0.8f, 0.8f, 1f);
            button.colors = colors;
            button.onClick.AddListener(() =>
            {
                try { click(); }
                catch (Exception e) { Journal.Warn("[ui] button: " + e.Message); }
            });
            var label = Label(go.transform, text, 18, FontStyle.Bold, Theme.Bright);
            Place(label.rectTransform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            return button;
        }

        internal static Button MakeGameButton(Transform host, string text, float width, float height, Action onClick)
        {
            var go = new GameObject("QoLRefresh", typeof(RectTransform), typeof(Image), typeof(Button), typeof(LayoutElement));
            go.transform.SetParent(host, false);
            var image = go.GetComponent<Image>();
            image.sprite = Rounded(8);
            image.type = Image.Type.Sliced;
            image.color = Theme.Button;
            var le = go.GetComponent<LayoutElement>();
            le.preferredWidth = width; le.minWidth = width; le.preferredHeight = height; le.minHeight = height;

            var t = Label(go.transform, text, 15, FontStyle.Bold, Theme.Bright);
            float padX = Mathf.Min(14f, width * 0.1f);
            float padY = Mathf.Min(6f, height * 0.14f);
            Place(t.rectTransform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), new Vector2(padX, padY), new Vector2(-padX, -padY));
            t.alignment = TextAnchor.MiddleCenter;
            t.resizeTextForBestFit = true;
            t.resizeTextMinSize = 10;
            t.resizeTextMaxSize = 15;

            var b = go.GetComponent<Button>();
            b.targetGraphic = image;
            var colors = b.colors;
            colors.highlightedColor = new Color(1.25f, 1.25f, 1.25f, 1f);
            colors.pressedColor = new Color(0.8f, 0.8f, 0.8f, 1f);
            colors.disabledColor = new Color(0.55f, 0.55f, 0.55f, 0.6f);
            b.colors = colors;
            b.onClick.AddListener(() => onClick());
            return b;
        }

        internal static InputField MakeInput(Transform host, float width, string placeholder)
        {
            var go = new GameObject("filter", typeof(RectTransform), typeof(Image), typeof(Outline), typeof(InputField), typeof(LayoutElement));
            go.transform.SetParent(host, false);
            var img = go.GetComponent<Image>();
            img.color = Theme.Field;
            img.sprite = Rounded(8);
            img.type = Image.Type.Sliced;
            var ol = go.GetComponent<Outline>();
            ol.effectColor = Theme.FieldEdge;
            ol.effectDistance = new Vector2(1f, -1f);
            var le = go.GetComponent<LayoutElement>();
            le.preferredWidth = width; le.minWidth = width; le.preferredHeight = InputH; le.minHeight = InputH;

            var txt = Label(go.transform, "", 16, FontStyle.Normal, Theme.Bright);
            txt.alignment = TextAnchor.MiddleLeft;
            txt.supportRichText = false;
            Place(txt.rectTransform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), new Vector2(10f, 4f), new Vector2(-10f, -4f));

            var ph = Label(go.transform, placeholder, 16, FontStyle.Normal, Theme.Faint);
            ph.alignment = TextAnchor.MiddleLeft;
            Place(ph.rectTransform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), new Vector2(10f, 4f), new Vector2(-10f, -4f));

            var input = go.GetComponent<InputField>();
            input.targetGraphic = img;
            input.textComponent = txt;
            input.placeholder = ph;
            input.lineType = InputField.LineType.SingleLine;
            input.caretColor = Theme.Bright;
            input.customCaretColor = true;
            input.selectionColor = new Color(Theme.Accent.r, Theme.Accent.g, Theme.Accent.b, 0.35f);
            return input;
        }

        internal static void MakeCloseButton(Transform host, Action onClose)
        {
            GameObject go = null;
            try
            {
                var proto = VisualPrefabsHolder.Instance.SummonPlayerDialog?.GetComponent<SummonPlayerDialog>()?.CloseButton;
                if (proto != null)
                {
                    go = UnityEngine.Object.Instantiate(proto.gameObject, host, false);
                    Clones.StripHotkeys(go, proto.gameObject);
                    go.name = "QoLClose";
                    var rt = (RectTransform)go.transform;
                    rt.anchorMin = rt.anchorMax = new Vector2(1f, 1f);
                    rt.pivot = new Vector2(1f, 1f);
                    rt.anchoredPosition = new Vector2(14f, 14f);
                    rt.localScale = Vector3.one * 0.8f;
                    var b = go.GetComponent<Button>();
                    b.onClick.RemoveAllListeners();
                    b.onClick.AddListener(() => onClose());
                    go.SetActive(true);
                }
            }
            catch (Exception e) { Journal.Caught("[ui] game close button failed: " + e.Message); if (go != null) UnityEngine.Object.Destroy(go); go = null; }
            if (go != null) return;

            var closeGo = new GameObject("close", typeof(RectTransform), typeof(Image), typeof(Button));
            closeGo.transform.SetParent(host, false);
            var crt = (RectTransform)closeGo.transform;
            crt.anchorMin = crt.anchorMax = new Vector2(1f, 1f); crt.pivot = new Vector2(1f, 1f);
            crt.sizeDelta = new Vector2(34f, 34f); crt.anchoredPosition = new Vector2(-8f, -8f);
            closeGo.GetComponent<Image>().color = Theme.Danger;
            closeGo.GetComponent<Button>().onClick.AddListener(() => onClose());
            var x = Label(closeGo.transform, "X", 20, FontStyle.Bold, Color.white);
            Place(x.rectTransform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        }

        internal static void LoadRect(ConfigEntry<string> cfg, float wideBy, float tallBy,
                                     float minW, float minH, out Vector2 pos, out float h, out float w)
        {
            pos = new Vector2(0f, tallBy * 0.5f);
            h = tallBy;
            w = wideBy;
            try
            {
                var parts = (cfg?.Value ?? "").Split(';');
                if (parts.Length < 3) return;
                var ci = CultureInfo.InvariantCulture;
                float x, y, hh, ww;
                if (float.TryParse(parts[0], NumberStyles.Float, ci, out x)
                    && float.TryParse(parts[1], NumberStyles.Float, ci, out y)
                    && float.TryParse(parts[2], NumberStyles.Float, ci, out hh))
                {
                    pos = new Vector2(x, y);
                    h = Mathf.Max(minH, hh);
                }
                if (parts.Length > 3 && float.TryParse(parts[3], NumberStyles.Float, ci, out ww))
                    w = Mathf.Max(minW, ww);
            }
            catch (Exception slip) { Journal.Slip("[ui] window place", slip); }
        }

        internal static void SaveRect(ConfigEntry<string> cfg, GameObject panelGo)
        {
            try
            {
                if (panelGo == null || cfg == null) return;
                var rt = (RectTransform)panelGo.transform;
                var ci = CultureInfo.InvariantCulture;
                cfg.Value = rt.anchoredPosition.x.ToString("0", ci) + ";" + rt.anchoredPosition.y.ToString("0", ci)
                            + ";" + rt.sizeDelta.y.ToString("0", ci) + ";" + rt.sizeDelta.x.ToString("0", ci);
            }
            catch (Exception slip) { Journal.Slip("[ui] window place", slip); }
        }

        internal static Sprite Rounded(int radius)
        {
            if (radius >= 12 && _round16 != null && _round16.texture != null) return _round16;
            if (radius < 12 && _round8 != null && _round8.texture != null) return _round8;
            var made = Bake(radius);
            if (radius >= 12) _round16 = made; else _round8 = made;
            return made;
        }

        internal static Sprite RoundedExact(int radius)
        {
            Sprite got;
            if (Rounds.TryGetValue(radius, out got) && got != null && got.texture != null) return got;
            got = Bake(radius);
            Rounds[radius] = got;
            return got;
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

        internal static void MakeSmallClose(Transform host, Action onClose)
        {
            GameObject go = null;
            try
            {
                var proto = VisualPrefabsHolder.Instance.SummonPlayerDialog?.GetComponent<SummonPlayerDialog>()?.CloseButton;
                if (proto != null)
                {
                    go = UnityEngine.Object.Instantiate(proto.gameObject, host, false);
                    go.name = "QoLClose";
                    var rt = (RectTransform)go.transform;
                    rt.anchorMin = rt.anchorMax = new Vector2(1f, 1f);
                    rt.pivot = new Vector2(1f, 1f);
                    rt.anchoredPosition = new Vector2(14f, 14f);
                    rt.localScale = Vector3.one * 0.75f;
                    var b = go.GetComponent<Button>();
                    b.onClick.RemoveAllListeners();
                    b.onClick.AddListener(() => onClose());
                    go.SetActive(true);
                    return;
                }
            }
            catch { if (go != null) UnityEngine.Object.Destroy(go); }
            var closeGo = new GameObject("close", typeof(RectTransform), typeof(Image), typeof(Button));
            closeGo.transform.SetParent(host, false);
            var crt = (RectTransform)closeGo.transform;
            crt.anchorMin = crt.anchorMax = new Vector2(1f, 1f); crt.pivot = new Vector2(1f, 1f);
            crt.sizeDelta = new Vector2(24f, 24f); crt.anchoredPosition = new Vector2(-6f, -6f);
            closeGo.GetComponent<Image>().color = Theme.Danger;
            closeGo.GetComponent<Button>().onClick.AddListener(() => onClose());
            var x = Label(closeGo.transform, "X", 14, FontStyle.Bold, Color.white);
            Place(x.rectTransform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        }

        internal static void Follow(GameObject tip, GameObject canvas)
        {
            var rt = (RectTransform)tip.transform;
            rt.SetAsLastSibling();
            var host = (RectTransform)canvas.transform;
            Vector2 point;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(host, Input.mousePosition, null, out point)) return;
            var size = rt.rect.size;
            var half = host.rect.size * 0.5f;
            float x = point.x + 18f;
            float y = point.y - 18f;
            if (x + size.x > half.x - 8f) x = point.x - 18f - size.x;
            if (y - size.y < -half.y + 8f) y = -half.y + 8f + size.y;
            rt.anchoredPosition = new Vector2(x, y);
        }
    }
}
