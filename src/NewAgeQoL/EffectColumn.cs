using System;
using System.Collections.Generic;
using System.Text;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;

namespace NewAgeQoL
{
    internal sealed class EffectColumn
    {
        internal const float Inset = 18f;
        private const float Side = 28f;
        private const float Pad = 3f;
        private const float Rim = 2f;
        private const float Gap = 4f;
        private const float Margin = 5f;
        private const float Apart = 8f;

        internal static readonly EffectColumn Mine = new EffectColumn(true);
        internal static readonly EffectColumn Picked = new EffectColumn(false);

        private sealed class Cell
        {
            internal GameObject Go;
            internal Image Icon;
            internal Image Ring;
        }

        private static readonly System.Reflection.FieldInfo GridField = AccessTools.Field(typeof(AbstractCharacterPanel), "enchantmentsPanel");
        private static readonly Color Good = new Color32(46, 204, 64, 255);
        private static readonly Color Bad = new Color32(230, 46, 46, 255);
        private static readonly Color Even = new Color32(230, 200, 40, 255);

        private readonly bool _left;
        private readonly List<Cell> _cells = new List<Cell>();
        private readonly StringBuilder _sig = new StringBuilder();
        private GameObject _rootGo;
        private RectTransform _root;
        private RectTransform _row;
        private AbstractCharacterPanel _panel;
        private string _last = "";
        private float _next;
        private int _count;

        private EffectColumn(bool left)
        {
            _left = left;
        }

        internal float Plate { get; private set; }

        private float Edge => _left ? 1f : 0f;

        internal static float Near => CombatBar.TabWide * 0.5f + Apart;

        internal void Tick(AbstractCharacterPanel panel)
        {
            try
            {
                _panel = panel;
                var list = Content(panel);
                bool want = panel != null && panel.isActiveAndEnabled && list != null && list.Count > 0 && CombatBar.TabWide > 0f;
                if (!want) { Hide(); return; }
                if (_rootGo == null && !Build()) { Plate = 0f; return; }
                if (!_rootGo.activeSelf) _rootGo.SetActive(true);
                if (Time.unscaledTime >= _next)
                {
                    _next = Time.unscaledTime + 0.2f;
                    Fill(list);
                }
                Place();
            }
            catch (Exception e) { Plugin.Caught("[effects row] " + e.Message); Hide(); }
        }

        internal void Hide()
        {
            Plate = 0f;
            if (_rootGo != null && _rootGo.activeSelf) _rootGo.SetActive(false);
        }

        private static List<IEnchantmentData> Content(AbstractCharacterPanel panel)
        {
            if (panel == null || GridField == null) return null;
            var grid = GridField.GetValue(panel) as EnchantmentsPanel;
            return grid != null && grid.DataProvider != null ? grid.DataProvider.Content : null;
        }

        private bool Build()
        {
            var body = CombatBar.Body;
            if (body == null) return false;
            _rootGo = new GameObject(_left ? "QoLMyEffects" : "QoLPickedEffects", typeof(RectTransform), typeof(Image), typeof(RectMask2D), typeof(ScrollRect));
            _rootGo.transform.SetParent(body, false);
            _root = (RectTransform)_rootGo.transform;
            _root.anchorMin = _root.anchorMax = new Vector2(0.5f, 1f);
            _root.pivot = new Vector2(Edge, 0.5f);
            _root.sizeDelta = new Vector2(Side, Side);
            _rootGo.GetComponent<Image>().color = Color.clear;

            var rowGo = new GameObject("row", typeof(RectTransform));
            rowGo.transform.SetParent(_root, false);
            _row = (RectTransform)rowGo.transform;
            _row.anchorMin = _row.anchorMax = new Vector2(Edge, 0.5f);
            _row.pivot = new Vector2(Edge, 0.5f);
            _row.anchoredPosition = Vector2.zero;
            _row.sizeDelta = new Vector2(Side, Side);

            var scroll = _rootGo.GetComponent<ScrollRect>();
            scroll.horizontal = true;
            scroll.vertical = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.inertia = true;
            scroll.scrollSensitivity = 24f;
            scroll.viewport = _root;
            scroll.content = _row;

            _cells.Clear();
            _last = "";
            _count = 0;
            Plugin.Trace("[effects row] built on the " + (_left ? "left" : "right"));
            return true;
        }

        private void Place()
        {
            float step = Side + Gap;
            float room = ChatDock.Span * 0.5f - Near - Inset - Margin * 2f;
            float row = Mathf.Max(Side, _count * step - Gap);
            float view = Mathf.Max(Side, Mathf.Min(row, room));
            var size = new Vector2(view, Side);
            if (_root.sizeDelta != size) _root.sizeDelta = size;
            var wide = new Vector2(row, Side);
            if (_row.sizeDelta != wide) _row.sizeDelta = wide;
            float x = Near + Margin;
            var spot = new Vector2(_left ? -x : x, CombatBar.TabHigh * 0.5f);
            if ((_root.anchoredPosition - spot).sqrMagnitude > 0.25f) _root.anchoredPosition = spot;
            float dir = _left ? -1f : 1f;
            for (int i = 0; i < _count; i++)
            {
                var rt = (RectTransform)_cells[i].Go.transform;
                var at = new Vector2(dir * i * step, 0f);
                if (rt.anchoredPosition != at) rt.anchoredPosition = at;
            }
            Plate = view + Margin * 2f;
        }

        private void Fill(List<IEnchantmentData> list)
        {
            _sig.Length = 0;
            foreach (var one in list)
            {
                if (one == null) continue;
                _sig.Append(one.Id).Append(':');
                try { _sig.Append(one.Image != null ? one.Image.GetInstanceID() : 0).Append(':').Append(one.Frame != null ? one.Frame.GetInstanceID() : 0); } catch { }
                _sig.Append(',');
            }
            string sig = _sig.ToString();
            if (sig == _last) return;
            _last = sig;
            int n = 0;
            foreach (var one in list)
            {
                if (one == null) continue;
                if (n >= _cells.Count) _cells.Add(Make());
                var cell = _cells[n++];
                Sprite image = null;
                Sprite frame = null;
                try { image = one.Image; frame = one.Frame; } catch { }
                cell.Icon.sprite = image;
                cell.Icon.enabled = image != null && image.texture != null;
                var tint = Tint(frame);
                if (cell.Ring.color != tint) cell.Ring.color = tint;
                if (!cell.Go.activeSelf) cell.Go.SetActive(true);
            }
            _count = n;
            for (int i = n; i < _cells.Count; i++)
                if (_cells[i].Go.activeSelf) _cells[i].Go.SetActive(false);
        }

        private static Color Tint(Sprite frame)
        {
            if (frame == null) return Good;
            if (Same(frame, EHighlightingType.Negative)) return Bad;
            if (Same(frame, EHighlightingType.Neutral)) return Even;
            return Good;
        }

        private static bool Same(Sprite frame, EHighlightingType kind)
        {
            Sprite probe = null;
            try { probe = AtlasUtils.GetStateHighlightingSprite(kind); } catch { }
            if (probe == null) return false;
            if (ReferenceEquals(probe, frame)) return true;
            return probe.texture == frame.texture && probe.rect == frame.rect;
        }

        private Cell Make()
        {
            var go = new GameObject("effect", typeof(RectTransform), typeof(Image), typeof(Outline), typeof(Button));
            go.transform.SetParent(_row, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = new Vector2(Edge, 0.5f);
            rt.pivot = new Vector2(Edge, 0.5f);
            rt.sizeDelta = new Vector2(Side, Side);

            var back = go.GetComponent<Image>();
            back.color = WardrobeLook.Card;
            back.sprite = OnlineWindow.Rounded(6);
            back.type = Image.Type.Sliced;
            var edge = go.GetComponent<Outline>();
            edge.effectColor = WardrobeLook.FieldEdge;
            edge.effectDistance = new Vector2(1f, -1f);
            var press = go.GetComponent<Button>();
            press.targetGraphic = back;
            press.onClick.AddListener(Open);

            var ringGo = new GameObject("ring", typeof(RectTransform), typeof(Image));
            ringGo.transform.SetParent(go.transform, false);
            OnlineWindow.Place((RectTransform)ringGo.transform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                new Vector2(Pad - Rim, Pad - Rim), new Vector2(Rim - Pad, Rim - Pad));
            var ring = ringGo.GetComponent<Image>();
            ring.sprite = OnlineWindow.Disc();
            ring.raycastTarget = false;

            var discGo = new GameObject("disc", typeof(RectTransform), typeof(Image), typeof(Mask));
            discGo.transform.SetParent(go.transform, false);
            OnlineWindow.Place((RectTransform)discGo.transform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                new Vector2(Pad, Pad), new Vector2(-Pad, -Pad));
            var disc = discGo.GetComponent<Image>();
            disc.sprite = OnlineWindow.Disc();
            disc.raycastTarget = false;
            discGo.GetComponent<Mask>().showMaskGraphic = false;

            var iconGo = new GameObject("icon", typeof(RectTransform), typeof(Image));
            iconGo.transform.SetParent(discGo.transform, false);
            OnlineWindow.Place((RectTransform)iconGo.transform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                new Vector2(-2f, -2f), new Vector2(2f, 2f));
            var icon = iconGo.GetComponent<Image>();
            icon.raycastTarget = false;

            return new Cell { Go = go, Icon = icon, Ring = ring };
        }

        private void Open()
        {
            try { if (_panel != null) _panel.OnEnchantmentsPanelClick(null); }
            catch (Exception e) { Plugin.Caught("[effects row] hint: " + e.Message); }
        }
    }
}
