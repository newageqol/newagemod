using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using HarmonyLib;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace NewAgeQoL
{
    internal static partial class CombatBar
    {
        private const float High = 46f;
        private const float Reserve = 86f;
        private const float Pad = 10f;
        private const float Space = 5f;
        private const float Split = 12f;
        internal const float CellSide = 38f;
        internal const float SmallSide = 32f;
        private const float ClockHigh = 34f;
        private const float TimerW = 58f;
        private const float DigitW = 15f;
        private const float DotW = 8f;
        private const float Roomy = 1100f;
        private const int ShapeSide = 96;
        private const float PhaseTrim = 0.22f;
        private const float AttackTrim = 0.15f;

        private sealed class Taken
        {
            internal Transform Home;
            internal int Index;
            internal Vector3 Scale;
            internal Vector2 Min, Max, Pivot, Pos, Size;
        }

        private static readonly Dictionary<Transform, Taken> Held = new Dictionary<Transform, Taken>();
        private static readonly List<RectTransform> Top = new List<RectTransform>();
        private static readonly List<RectTransform> Seats = new List<RectTransform>();

        private sealed class Seated
        {
            internal GameObject Source;
            internal Image Pic;
            internal Image Mirror;
            internal Sprite Raw;
            internal Image Glow;
            internal bool Ready;
            internal bool Left;
            internal Button Press;
            internal Button Game;
        }

        private static readonly List<Seated> Faces2 = new List<Seated>();
        private static readonly Dictionary<GameObject, float> Pressed = new Dictionary<GameObject, float>();
        private const float Wink = 0.15f;
        private const float Flash = 0.34f;
        private static readonly Dictionary<GameObject, bool> Veiled = new Dictionary<GameObject, bool>();


        private sealed class WasOn
        {
            internal float Alpha;
            internal bool Blocks;
            internal bool Ours;
        }

        private sealed class Bare
        {
            internal RectTransform Root;
            internal RectTransform Grid;
            internal Vector2 Home;
            internal CanvasGroup Veil;
            internal readonly Dictionary<CanvasGroup, WasOn> Groups = new Dictionary<CanvasGroup, WasOn>();
            internal readonly Dictionary<Graphic, bool> Paint = new Dictionary<Graphic, bool>();
        }

        private const float StatesGap = 6f;
        private const float StatesTop = 12f;
        private static readonly Vector3[] StateCorners = new Vector3[4];
        private static Bare _bare;
        private static Bare _picked;
        private static readonly string[] Pieces = { "_timerBar", "_timerText" };

        private static GameObject _stripGo;
        private static RectTransform _strip;
        private static RectTransform _top;
        private static RectTransform _mid;
        private static RectTransform _hold;
        private static Text _round;
        private static RectTransform _time;
        private static readonly List<Text> Digits = new List<Text>();
        private static string _countText;
        private static string _roundSaid;
        private static int _countSaid = int.MinValue;
        private static float _tabWide;
        private static AccessTools.FieldRef<PhaseTimerScript, float> _leftRef;
        private static AccessTools.FieldRef<PhaseTimerScript, bool> _liveRef;
        private static bool _countWired;
        private static float _next;
        private static float _since;
        private static PhaseTimerScript _clock;
        private static readonly EHotkeyActions[] Silenced = { EHotkeyActions.Tricks, EHotkeyActions.Things, EHotkeyActions.Magic };
        private static readonly Dictionary<EHotkeyActions, HotkeyHandler> Kept = new Dictionary<EHotkeyActions, HotkeyHandler>();
        private static bool _muted;

        internal static bool On => ChatDock.Active && SideButtons.InCombat();


        internal static float Height => _strip == null ? 0f : High + ClockHigh;

        internal static float Spare => _strip == null ? 0f : Mathf.Max(0f, Reserve - Height);

        internal static float Row => _strip == null ? 0f : High;

        internal static float TabHigh => ClockHigh;

        internal static RectTransform Body => _strip;

        internal static float TabWide => _strip == null || string.IsNullOrEmpty(_roundSaid) ? 0f : _tabWide;

        private static float Span => _strip != null ? _strip.sizeDelta.x : ChatDock.Span;

        private static float Left
        {
            get
            {
                var area = ChatDock.Area;
                float whole = area != null && area.rect.width > 100f ? area.rect.width : 1920f;
                return (whole - Span) * 0.5f;
            }
        }

        private static float PairHalf => CellSide + TimerW * 0.5f;

        private static float Middle => Left + Span * 0.5f;

        internal static float SkillsX
        {
            get
            {
                float row = SkillList.TrickCount * (SmallSide + SkillList.Gap) - SkillList.Gap;
                if (row < 0f) row = 0f;
                float x = Middle - PairHalf - Space - Split - row;
                return Mathf.Max(Left + Pad, x);
            }
        }

        internal static float SkillsY => ChatDock.PanelHeight + (High - SmallSide) * 0.5f;

        internal static float SkillsWide => Mathf.Max(SmallSide, Span * 0.5f - PairHalf - Space - Split - Pad);

        internal static void Wake()
        {
            _next = 0f;
        }

        internal static void Tick()
        {
            Count();
            Pulse();
            if (Time.unscaledTime < _next) return;
            _next = Time.unscaledTime + (Seats.Count < 2 || Held.Count == 0 ? 0.02f : 0.15f);
            try
            {
                if (!On) { Drop(); return; }
                if (_strip != null && Stale()) { Plugin.Trace("[bar] fight changed without exit, rebuilding"); Drop(); }
                if (_strip == null) Build();
                if (_strip == null) return;
                Grab();
                Faces();
                Mute();
                Say();
                Effects();
                Place();
                Shade();
            }
            catch (Exception e) { Plugin.Caught("[bar] " + e.Message); Drop(); }
        }

        private static void Build()
        {
            var area = ChatDock.Area;
            if (area == null) return;

            _stripGo = new GameObject("QoLCombatBar", typeof(RectTransform), typeof(Image), typeof(Outline));
            Curtain.Stage(_stripGo);
            _stripGo.transform.SetParent(area, false);
            _strip = (RectTransform)_stripGo.transform;
            _since = Time.unscaledTime;

            var back = _stripGo.GetComponent<Image>();
            back.color = Color.clear;
            back.raycastTarget = false;
            _stripGo.GetComponent<Outline>().enabled = false;

            _top = Zone("clock", new Vector2(0.5f, 1f), new Vector2(0.5f, 0f), Vector2.zero, ClockHigh);
            _top.sizeDelta = new Vector2(420f, ClockHigh);
            _mid = Zone("center", new Vector2(0.5f, 0.5f), new Vector2(0f, 0.5f), new Vector2(-PairHalf, 0f), High);

            _hold = Zone("hidden clock", new Vector2(0.5f, 1f), new Vector2(0.5f, 0f), Vector2.zero, ClockHigh);
            var veil = _hold.gameObject.AddComponent<CanvasGroup>();
            veil.alpha = 0f;
            veil.blocksRaycasts = false;
            veil.interactable = false;

            _round = OnlineWindow.Label(_top, "", 15, FontStyle.Normal, WardrobeLook.Label);
            OnlineWindow.Place((RectTransform)_round.transform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), new Vector2(0f, 1f), new Vector2(0f, 1f));
            _round.raycastTarget = false;
            _round.supportRichText = true;
            _round.horizontalOverflow = HorizontalWrapMode.Overflow;

            Capsule();
            Rule();

            var holder = new GameObject("time", typeof(RectTransform));
            holder.transform.SetParent(_mid, false);
            _time = (RectTransform)holder.transform;
            _time.anchorMin = _time.anchorMax = new Vector2(0f, 0.5f);
            _time.pivot = new Vector2(0.5f, 0.5f);
            _time.sizeDelta = new Vector2(TimerW, High);
            _time.anchoredPosition = new Vector2(CellSide + TimerW * 0.5f, 0f);
            _roundSaid = null;
            _countSaid = int.MinValue;
            _countText = null;
            _tabWide = 0f;
            Plugin.Seldom("[bar] built");
        }

        private static void Capsule()
        {
            var go = new GameObject("capsule", typeof(RectTransform), typeof(Image), typeof(Outline));
            go.transform.SetParent(_mid, false);
            go.transform.SetAsFirstSibling();
            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 0.5f);
            rt.pivot = new Vector2(0f, 0.5f);
            rt.sizeDelta = new Vector2(CellSide * 2f + TimerW, CellSide);
            rt.anchoredPosition = Vector2.zero;
            var art = go.GetComponent<Image>();
            art.sprite = OnlineWindow.RoundedExact(Mathf.RoundToInt(CellSide * 0.5f));
            art.type = Image.Type.Sliced;
            art.color = WardrobeLook.Field;
            art.raycastTarget = false;
            var edge = go.GetComponent<Outline>();
            edge.effectColor = WardrobeLook.FieldEdge;
            edge.effectDistance = new Vector2(1f, -1f);
            Seam(rt, CellSide);
            Seam(rt, CellSide + TimerW);
        }

        private static void Rule()
        {
            var go = new GameObject("rule", typeof(RectTransform), typeof(Image));
            go.transform.SetParent(_strip, false);
            var rt = (RectTransform)go.transform;
            OnlineWindow.Place(rt, Vector2.zero, new Vector2(1f, 0f), new Vector2(0.5f, 0f), new Vector2(18f, 0f), new Vector2(-18f, 1f));
            var art = go.GetComponent<Image>();
            art.color = WardrobeLook.Edge;
            art.raycastTarget = false;
        }

        private static void Seam(RectTransform host, float x)
        {
            var go = new GameObject("seam", typeof(RectTransform), typeof(Image));
            go.transform.SetParent(host, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(1f, CellSide);
            rt.anchoredPosition = new Vector2(x, 0f);
            var art = go.GetComponent<Image>();
            art.color = WardrobeLook.FieldEdge;
            art.raycastTarget = false;
        }

        private static readonly Dictionary<int, Sprite> Shapes = new Dictionary<int, Sprite>();

        private static Sprite Shaped(Sprite raw, bool left)
        {
            if (raw == null || raw.texture == null) return raw;
            int key = raw.GetInstanceID() * 2 + (left ? 0 : 1);
            Sprite made;
            if (Shapes.TryGetValue(key, out made) && made != null && made.texture != null) return made;
            try { made = Cut(raw, left); }
            catch (Exception e) { Plugin.Caught("[bar] shape " + raw.name + ": " + e.Message); made = null; }
            if (made == null) return raw;
            Shapes[key] = made;
            return made;
        }

        private static Sprite Cut(Sprite raw, bool left)
        {
            var source = raw.texture;
            Rect box = raw.textureRect;
            float edge = Mathf.Min(box.width, box.height) * (1f - (left ? PhaseTrim : AttackTrim) * 2f);
            float bx = box.x + (box.width - edge) * 0.5f, by = box.y + (box.height - edge) * 0.5f;
            int side = ShapeSide;
            var rt = RenderTexture.GetTemporary(side, side, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            var was = RenderTexture.active;
            Texture2D copy;
            try
            {
                Graphics.Blit(source, rt, new Vector2(edge / source.width, edge / source.height), new Vector2(bx / source.width, by / source.height));
                RenderTexture.active = rt;
                copy = new Texture2D(side, side, TextureFormat.RGBA32, false, false);
                copy.ReadPixels(new Rect(0, 0, side, side), 0, 0);
            }
            finally
            {
                RenderTexture.active = was;
                RenderTexture.ReleaseTemporary(rt);
            }
            var px = copy.GetPixels32();
            float r = side * 0.5f;
            for (int y = 0; y < side; y++)
                for (int x = 0; x < side; x++)
                {
                    bool outer = left ? x < r : x >= r;
                    if (!outer) continue;
                    float dx = x + 0.5f - r, dy = y + 0.5f - r;
                    float keep = Mathf.Clamp01(r - Mathf.Sqrt(dx * dx + dy * dy));
                    int at = y * side + x;
                    px[at].a = (byte)Mathf.RoundToInt(px[at].a * keep);
                }
            copy.SetPixels32(px);
            copy.Apply(false, true);
            copy.name = "QoLBarShape";
            copy.filterMode = FilterMode.Bilinear;
            copy.wrapMode = TextureWrapMode.Clamp;
            copy.hideFlags = HideFlags.DontUnloadUnusedAsset;
            var art = Sprite.Create(copy, new Rect(0, 0, side, side), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
            art.name = raw.name + (left ? "_left" : "_right");
            art.hideFlags = HideFlags.DontUnloadUnusedAsset;
            return art;
        }

        private static Text Digit(int index)
        {
            while (Digits.Count <= index)
            {
                var one = OnlineWindow.Label(_time, "", 26, FontStyle.Bold, WardrobeLook.Bright);
                one.raycastTarget = false;
                one.horizontalOverflow = HorizontalWrapMode.Overflow;
                one.verticalOverflow = VerticalWrapMode.Overflow;
                var rt = one.rectTransform;
                rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
                rt.pivot = new Vector2(0.5f, 0.5f);
                Digits.Add(one);
            }
            return Digits[index];
        }

        private static void Draw(string text, Color tint)
        {
            float total = 0f;
            foreach (char c in text) total += c == '.' ? DotW : DigitW;
            float x = -total * 0.5f;
            int count = Math.Max(text.Length, Digits.Count);
            for (int i = 0; i < count; i++)
            {
                var cell = Digit(i);
                if (i >= text.Length) { if (cell.text.Length > 0) cell.text = ""; continue; }
                char c = text[i];
                float w = c == '.' ? DotW : DigitW;
                var rt = cell.rectTransform;
                var size = new Vector2(w, High);
                if (rt.sizeDelta != size) rt.sizeDelta = size;
                var spot = new Vector2(x + w * 0.5f, -0.7f);
                if (rt.anchoredPosition != spot) rt.anchoredPosition = spot;
                string one = c.ToString();
                if (cell.text != one) cell.text = one;
                if (cell.color != tint) cell.color = tint;
                x += w;
            }
        }

        private static void Say()
        {
            if (_round == null) return;
            string line = "";
            string widest = "";
            try
            {
                var cd = FighterHint.Cd();
                if (cd != null && cd.RoundNum > 0)
                {
                    string round = ((cd.RoundNum + 1) / 2).ToString();
                    line = RoundLine(round, cd.RoundType == RoundType.WALK_ROUND ? "Фаза ходьбы" : "Фаза боя");
                    widest = new string('8', Mathf.Max(2, round.Length));
                }
            }
            catch (Exception e) { Plugin.Caught("[bar] round: " + e.Message); }
            if (line == _roundSaid) return;
            _roundSaid = line;
            float wide = 0f;
            if (line.Length > 0)
            {
                _round.text = RoundLine(widest, "Фаза ходьбы");
                wide = _round.preferredWidth;
                _round.text = RoundLine(widest, "Фаза боя");
                wide = Mathf.Max(wide, _round.preferredWidth);
            }
            _round.text = line;
            _tabWide = line.Length == 0 ? 0f : Mathf.Ceil(wide) + 44f;
        }

        private static string RoundLine(string num, string phase)
        {
            return Lang.T("Раунд") + " <b><color=#ECEEF1>" + num + "</color></b>   <color=#5A626E>|</color>   <color=#E2B85C>"
                   + Lang.T(phase) + "</color>";
        }

        private static void Count()
        {
            if (_time == null) return;
            int cs = -1;
            try
            {
                var script = _clock;
                if (script != null)
                {
                    if (!_countWired)
                    {
                        _countWired = true;
                        try
                        {
                            _leftRef = AccessTools.FieldRefAccess<PhaseTimerScript, float>("_roundTime");
                            _liveRef = AccessTools.FieldRefAccess<PhaseTimerScript, bool>("_initialized");
                        }
                        catch (Exception e) { Plugin.Caught("[bar] phase time: " + e.Message); }
                    }
                    if (_leftRef != null && (_liveRef == null || _liveRef(script)))
                        cs = Mathf.Max(0, Mathf.FloorToInt(_leftRef(script) * 100f));
                }
            }
            catch (Exception e) { Plugin.Caught("[bar] phase time: " + e.Message); _leftRef = null; }
            if (cs == _countSaid) return;
            _countSaid = cs;
            string text = cs < 0 ? "" : cs >= 100 ? (cs / 100).ToString() : "0." + cs.ToString("00");
            var tint = cs > 500 ? WardrobeLook.Bright : cs > 100 ? WardrobeLook.Accent : WardrobeLook.Bad;
            if (text == _countText && Digits.Count > 0 && Digits[0].color == tint) return;
            _countText = text;
            Draw(text, tint);
        }

        private static float _need;

        private static FieldInfo[] _clockFields;
        private static FieldInfo _phaseField;
        private static bool _clockWired;
        private static readonly List<RectTransform> Parts = new List<RectTransform>();

        private static readonly GameObject[] Extra = new GameObject[5];

        private static int _chaseId = int.MinValue;
        private static int _chaseAtlas;
        private static EQuickButtonType _chaseKind;
        private static Sprite _chaseArt;

        private static FieldInfo _endField, _stateField;
        private static bool _knobWired;

        private const float Beat = 1.4f;
        private const float Halo = 7f;
    }
}
