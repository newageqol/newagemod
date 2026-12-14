using UnityEngine;
using UnityEngine.UI;

namespace NewAgeQoL
{
    internal static class UpdateMarks
    {
        internal static readonly Color Green = new Color(0.30f, 0.92f, 0.42f, 1f);
        private static Sprite _soft;
        private static Sprite _ring;

        internal static bool Waiting => Updater.CanUpdate;

        internal static void Attach(RectTransform cell, float side)
        {
            var halo = Piece(cell, "QoLUpdateHalo", Soft(), side * 2.1f, false);
            halo.transform.SetAsFirstSibling();
            var ring = Piece(cell, "QoLUpdateRing", Ring(), side * 1.02f, true);
            ring.transform.SetAsLastSibling();
            var glow = cell.gameObject.AddComponent<UpdateGlow>();
            glow.Halo = halo;
            glow.Ring = ring;
        }

        private static Image Piece(RectTransform cell, string name, Sprite sprite, float size, bool sliced)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(cell, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = new Vector2(size, size);
            var image = go.GetComponent<Image>();
            image.sprite = sprite;
            image.type = sliced ? Image.Type.Sliced : Image.Type.Simple;
            image.raycastTarget = false;
            go.SetActive(false);
            return image;
        }

        private static Sprite Soft()
        {
            if (_soft != null) return _soft;
            const int size = 64;
            var pixels = new Color32[size * size];
            float half = (size - 1) / 2f;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float dx = (x - half) / half, dy = (y - half) / half;
                    float a = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy));
                    a = a * a * (3f - 2f * a);
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
                }
            _soft = Make(pixels, size, Vector4.zero, "QoLUpdateHalo");
            return _soft;
        }

        private static Sprite Ring()
        {
            if (_ring != null) return _ring;
            const int size = 48;
            const float radius = 14f, thick = 5f;
            var pixels = new Color32[size * size];
            float half = size / 2f;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float px = Mathf.Abs(x + 0.5f - half), py = Mathf.Abs(y + 0.5f - half);
                    float qx = Mathf.Max(px - (half - radius), 0f), qy = Mathf.Max(py - (half - radius), 0f);
                    float outside = Mathf.Sqrt(qx * qx + qy * qy) + Mathf.Min(Mathf.Max(px - (half - radius), py - (half - radius)), 0f) - radius;
                    float a = Mathf.Clamp01(0.5f - outside) * Mathf.Clamp01(outside + thick + 0.5f);
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
                }
            _ring = Make(pixels, size, new Vector4(radius + 2f, radius + 2f, radius + 2f, radius + 2f), "QoLUpdateRing");
            return _ring;
        }

        private static Sprite Make(Color32[] pixels, int size, Vector4 border, string name)
        {
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            texture.wrapMode = TextureWrapMode.Clamp;
            texture.filterMode = FilterMode.Bilinear;
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            var sprite = Sprite.Create(texture, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, border);
            sprite.name = name;
            return sprite;
        }
    }

    internal sealed class UpdateGlow : MonoBehaviour
    {
        internal Image Halo;
        internal Image Ring;

        private void Update()
        {
            if (Halo == null || Ring == null) return;
            bool on = UpdateMarks.Waiting;
            if (Halo.gameObject.activeSelf != on) Halo.gameObject.SetActive(on);
            if (Ring.gameObject.activeSelf != on) Ring.gameObject.SetActive(on);
            if (!on) return;
            float wave = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 3.2f);
            var g = UpdateMarks.Green;
            Halo.color = new Color(g.r, g.g, g.b, 0.45f + 0.55f * wave);
            Ring.color = new Color(g.r, g.g, g.b, 0.7f + 0.3f * wave);
        }
    }

    internal sealed class UpdateCaption : MonoBehaviour
    {
        internal Text Label;
        private Image _face;
        private Color _faceColor;
        private GameObject _tag;
        private int _shown = -1;

        internal void Init(Text label)
        {
            Label = label;
            _face = GetComponent<Image>();
            if (_face != null) _faceColor = _face.color;
            Refresh();
        }

        private void Update() => Refresh();

        private void Refresh()
        {
            if (Label == null) return;
            int now = UpdateMarks.Waiting ? 1 : 0;
            if (now == _shown) return;
            _shown = now;
            if (_face != null) _face.color = now == 1 ? new Color(0.55f, 1f, 0.6f, _faceColor.a) : _faceColor;
            if (now == 1 && _tag == null) _tag = MakeTag();
            if (_tag != null) _tag.SetActive(now == 1);
        }

        private GameObject MakeTag()
        {
            var go = new GameObject("QoLUpdateTag", typeof(RectTransform), typeof(Image), typeof(HorizontalLayoutGroup), typeof(ContentSizeFitter));
            go.transform.SetParent(transform, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(1f, 0.5f);
            rt.anchoredPosition = new Vector2(-12f, 2f);
            var back = go.GetComponent<Image>();
            back.sprite = OnlineWindow.Rounded(10);
            back.type = Image.Type.Sliced;
            back.color = UpdateMarks.Green;
            back.raycastTarget = false;
            var hl = go.GetComponent<HorizontalLayoutGroup>();
            hl.padding = new RectOffset(12, 12, 3, 4);
            hl.childControlWidth = true;
            hl.childControlHeight = true;
            hl.childForceExpandWidth = false;
            hl.childForceExpandHeight = false;
            var fit = go.GetComponent<ContentSizeFitter>();
            fit.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            var textGo = new GameObject("text", typeof(RectTransform), typeof(Text));
            textGo.transform.SetParent(go.transform, false);
            var text = textGo.GetComponent<Text>();
            text.font = Label.font;
            text.fontSize = Mathf.Max(16, Label.fontSize - 2);
            text.fontStyle = FontStyle.Bold;
            text.color = new Color(0.06f, 0.16f, 0.08f, 1f);
            text.text = Lang.T("доступна новая версия");
            text.alignment = TextAnchor.MiddleCenter;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.raycastTarget = false;
            return go;
        }
    }

    internal sealed class RowLight : MonoBehaviour
    {
        private Text _label, _value;
        private Image _face;
        private Color _labelColor, _valueColor, _faceColor;
        private FontStyle _style;
        private int _shown = -1;

        internal static void Set(Text label, Text value, bool lit)
        {
            var mark = label.GetComponent<RowLight>();
            if (mark == null)
            {
                mark = label.gameObject.AddComponent<RowLight>();
                mark._label = label;
                mark._value = value;
                mark._labelColor = label.color;
                mark._valueColor = value.color;
                mark._style = label.fontStyle;
                var button = value.GetComponentInParent<Button>();
                mark._face = button != null ? button.targetGraphic as Image : null;
                if (mark._face != null) mark._faceColor = mark._face.color;
            }
            int now = lit ? 1 : 0;
            if (now == mark._shown) return;
            mark._shown = now;
            mark._label.color = lit ? UpdateMarks.Green : mark._labelColor;
            mark._label.fontStyle = lit ? FontStyle.Bold : mark._style;
            mark._value.color = lit ? new Color(0.06f, 0.16f, 0.08f, 1f) : mark._valueColor;
            if (mark._face != null) mark._face.color = lit ? UpdateMarks.Green : mark._faceColor;
        }
    }
}
