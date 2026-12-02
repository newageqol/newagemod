using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace NewAgeQoL
{
    internal static partial class SideButtons
    {
        private static void UpdateStatus(bool world)
        {
            try
            {
                if (!Artifacts.Busy && !string.IsNullOrEmpty(Artifacts.Status)
                    && Time.unscaledTime - Artifacts.StatusAt > 4f) Artifacts.Status = "";
                if (!Flasks.AnyBusy && !string.IsNullOrEmpty(Flasks.Status)
                    && Time.unscaledTime - Flasks.StatusAt > 5f) Flasks.Status = "";

                if (!Travel.Busy && !string.IsNullOrEmpty(Travel.Status)
                    && Time.unscaledTime - Travel.StatusAt > 6f) Travel.Status = "";

                string line = null;
                Entry owner = null;
                if (!string.IsNullOrEmpty(Travel.Status))
                {
                    line = Travel.Status;
                    owner = Named("QoLTravelButton");
                    if (owner == null || owner.Go == null || !Shown(owner)) owner = Named("QoLTownButton");
                }
                else if (!string.IsNullOrEmpty(Artifacts.Status))
                {
                    line = Lang.F("Вещи: {0}", Artifacts.Status);
                    owner = Named("QoLArtifactButton");
                }
                else if (!string.IsNullOrEmpty(Flasks.Status))
                {
                    line = Flasks.Status;
                    owner = Named("QoLFlaskButton" + Flasks.StatusRow);
                }
                if (owner == null || owner.Go == null || !Shown(owner)) owner = Anchor();
                var host = owner != null ? owner.Go : null;
                if (!world || line == null || host == null || TravelMenu.Open)
                {
                    if (_status != null) _status.gameObject.SetActive(false);
                    return;
                }
                var hostRt = (RectTransform)host.transform;
                if (_status == null)
                {
                    var go = new GameObject("QoLStatus", typeof(RectTransform), typeof(Text), typeof(Outline));
                    go.transform.SetParent(hostRt.parent, false);
                    var rt = (RectTransform)go.transform;
                    rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
                    rt.pivot = new Vector2(0f, 0.5f);
                    rt.sizeDelta = new Vector2(460f, 32f);
                    var t = go.GetComponent<Text>();
                    t.font = GameFont();
                    t.fontSize = 20;
                    t.alignment = TextAnchor.MiddleLeft;
                    t.color = WardrobeLook.Accent;
                    t.raycastTarget = false;
                    t.horizontalOverflow = HorizontalWrapMode.Overflow;
                    t.verticalOverflow = VerticalWrapMode.Overflow;
                    var o = go.GetComponent<Outline>();
                    o.effectColor = new Color(0f, 0f, 0f, 0.95f);
                    o.effectDistance = new Vector2(1.6f, -1.6f);
                    _status = t;
                }
                var srt = (RectTransform)_status.transform;
                var owned = hostRt.parent as RectTransform;
                if (owned != null && srt.parent != owned) srt.SetParent(owned, false);
                if (Docked(owned)) Above(_status, owned);
                else srt.anchoredPosition = new Vector2(SideOf(_status, owned, ToLeft(owned)), hostRt.anchoredPosition.y);
                _status.text = line;
                Fit(_status);
                if (Docked(owned)) Rise(_status, owned);
                srt.SetAsLastSibling();
                if (!_status.gameObject.activeSelf) _status.gameObject.SetActive(true);
                _status.text = line;
                HideHint();
            }
            catch (System.Exception slip) { Plugin.Slip("[SideButtons.Status]", slip); }
        }

        private static bool Busy()
        {
            return Artifacts.Busy || !string.IsNullOrEmpty(Artifacts.Status)
                || Flasks.AnyBusy || !string.IsNullOrEmpty(Flasks.Status)
                || Travel.Busy || !string.IsNullOrEmpty(Travel.Status);
        }

        private static float SideOf(Text label, RectTransform panel, bool toLeft)
        {
            var rt = (RectTransform)label.transform;
            rt.pivot = new Vector2(toLeft ? 1f : 0f, 0.5f);
            label.alignment = toLeft ? TextAnchor.MiddleRight : TextAnchor.MiddleLeft;
            float half = panel != null ? panel.sizeDelta.x * 0.5f : 0f;
            return toLeft ? -(half + 10f) : half + 10f;
        }

        private static void Above(Text label, RectTransform panel)
        {
            var rt = (RectTransform)label.transform;
            rt.pivot = new Vector2(0.5f, 0f);
            label.alignment = TextAnchor.MiddleCenter;
            rt.anchoredPosition = new Vector2(0f, panel.sizeDelta.y * 0.5f + 6f);
        }

        private static void Rise(Text label, RectTransform panel)
        {
            try
            {
                var dock = ChatDock.Root;
                if (label == null || panel == null || dock == null || !dock.gameObject.activeInHierarchy) return;
                var rt = (RectTransform)label.transform;
                var corners = new Vector3[4];
                dock.GetWorldCorners(corners);
                Vector2 dockLow = panel.InverseTransformPoint(corners[0]);
                Vector2 dockTop = panel.InverseTransformPoint(corners[1]);
                Vector2 at = panel.InverseTransformPoint(rt.position);
                float wide = Mathf.Max(label.preferredWidth, 1f);
                float right = at.x + (1f - rt.pivot.x) * wide;
                if (right <= dockLow.x) return;
                float bottom = at.y - rt.pivot.y * rt.rect.height;
                float need = dockTop.y + 4f - bottom;
                if (need <= 0.5f) return;
                rt.anchoredPosition = new Vector2(rt.anchoredPosition.x, rt.anchoredPosition.y + need);
            }
            catch (System.Exception slip) { Plugin.Slip("[SideButtons.Status]", slip); }
        }

        private static void Fit(Text label)
        {
            if (label == null) return;
            try
            {
                var rt = (RectTransform)label.transform;
                var area = Root(rt);
                if (area == null || area.rect.width < 50f) return;

                float wide = Mathf.Max(label.preferredWidth, rt.rect.width);
                if (wide < 1f) return;
                float middle = area.InverseTransformPoint(rt.position).x;
                float left = middle - rt.pivot.x * wide;
                float right = left + wide;

                float low = area.rect.xMin + Gap;
                float high = area.rect.xMax - Gap;
                float shift = 0f;
                if (right > high) shift = high - right;
                if (left + shift < low) shift = low - left;
                if (Mathf.Abs(shift) < 0.5f) return;
                rt.anchoredPosition = new Vector2(rt.anchoredPosition.x + shift, rt.anchoredPosition.y);
            }
            catch (System.Exception slip) { Plugin.Slip("[SideButtons.Status]", slip); }
        }

        private static bool ToLeft(RectTransform panel)
        {
            return panel != null && (panel == _panelRight || panel == _panelPop);
        }

        private static void ShowHint(RectTransform near, string text)
        {
            try
            {
                if (Busy() || TravelMenu.Open || Workshop.Open) return;
                if (_hint == null)
                {
                    var go = new GameObject("QoLHint", typeof(RectTransform), typeof(Text), typeof(Outline));
                    go.transform.SetParent(near.parent, false);
                    var rt = (RectTransform)go.transform;
                    rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
                    rt.pivot = new Vector2(0f, 0.5f);
                    rt.sizeDelta = new Vector2(460f, 30f);
                    _hint = go.GetComponent<Text>();
                    _hint.font = GameFont();
                    _hint.fontSize = 19;
                    _hint.alignment = TextAnchor.MiddleLeft;
                    _hint.color = WardrobeLook.Bright;
                    _hint.raycastTarget = false;
                    _hint.horizontalOverflow = HorizontalWrapMode.Overflow;
                    _hint.verticalOverflow = VerticalWrapMode.Overflow;
                    var o = go.GetComponent<Outline>();
                    o.effectColor = new Color(0f, 0f, 0f, 0.95f);
                    o.effectDistance = new Vector2(1.6f, -1.6f);
                }
                if (Busy()) { HideHint(); return; }
                var panel = near.parent as RectTransform;
                if (panel != null && _hint.transform.parent != panel) _hint.transform.SetParent(panel, false);
                _hint.text = text;
                var hrt = (RectTransform)_hint.transform;
                if (Docked(panel)) Above(_hint, panel);
                else hrt.anchoredPosition = new Vector2(SideOf(_hint, panel, ToLeft(panel)), near.anchoredPosition.y);
                Fit(_hint);
                if (Docked(panel)) Rise(_hint, panel);
                hrt.SetAsLastSibling();
                _hint.gameObject.SetActive(true);
            }
            catch (System.Exception slip) { Plugin.Slip("[SideButtons.Status]", slip); }
        }

        private static void HideHint()
        {
            if (_hint != null && _hint.gameObject.activeSelf) _hint.gameObject.SetActive(false);
        }

        private static Sprite Edge()
        {
            if (_edge != null && _edge.texture != null) return _edge;
            _edge = null;
            if (Time.unscaledTime - _edgeAt < 0.5f) return null;
            _edgeAt = Time.unscaledTime;
            try { _edge = AtlasUtils.GetStateHighlightingSprite(EHighlightingType.Positive); }
            catch (System.Exception e) { Plugin.Caught("[buttons] frame: " + e.Message); }
            if (_edge != null && _edge.texture == null) _edge = null;
            return _edge;
        }

        private static void Dress(Image frame)
        {
            var now = frame.sprite;
            bool alive = now != null && now.texture != null;
            if (!alive)
            {
                var edge = Edge();
                if (edge != null) { frame.sprite = edge; alive = true; }
            }
            if (frame.enabled != alive) frame.enabled = alive;
        }

        private static Sprite Tile(Entry entry)
        {
            if (entry.Art == null) return null;
            var tile = Icons.Flash(entry.Art());
            return tile != null && tile.texture != null ? tile : null;
        }

        private static void Plate(Image back, bool pressed)
        {
            var want = pressed ? Held : WardrobeLook.Button;
            if (back.color != want) back.color = want;
        }

        private static void Flatten(Entry entry, RectTransform cell, float side)
        {
            var back = cell.Find("back") as RectTransform;
            if (back != null)
            {
                entry.Back = back.GetComponent<Image>();
                back.offsetMin = Vector2.zero;
                back.offsetMax = Vector2.zero;
                entry.Back.sprite = OnlineWindow.Rounded(8);
                entry.Back.type = Image.Type.Sliced;
                entry.Back.color = WardrobeLook.Button;
                WardrobeLook.Frame(back.gameObject, WardrobeLook.Edge);
            }
            var clip = cell.Find("clip") as RectTransform;
            if (clip == null) return;
            float pad = side * 0.08f;
            clip.offsetMin = new Vector2(pad, pad);
            clip.offsetMax = new Vector2(-pad, -pad);
            if (clip.childCount == 0) return;
            var icon = clip.GetChild(0) as RectTransform;
            if (icon == null) return;
            icon.offsetMin = Vector2.zero;
            icon.offsetMax = Vector2.zero;
        }

        internal static void Strip(GameObject go)
        {
            foreach (var mb in go.GetComponentsInChildren<MonoBehaviour>(true))
            {
                if (mb == null) continue;
                if (mb is Graphic || mb is Button || mb is Mask || mb is Shadow
                    || mb is LayoutGroup || mb is ContentSizeFitter || mb is LayoutElement) continue;
                Object.DestroyImmediate(mb);
            }
            foreach (var an in go.GetComponentsInChildren<Animator>(true)) Object.DestroyImmediate(an);
            foreach (var cg in go.GetComponentsInChildren<CanvasGroup>(true))
            {
                cg.alpha = 1f;
                cg.blocksRaycasts = true;
                cg.interactable = true;
            }
        }
    }
}
