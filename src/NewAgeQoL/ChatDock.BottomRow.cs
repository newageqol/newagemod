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
        private static RectTransform Back(RectTransform panel)
        {
            if (_back != null && _back.IsChildOf(panel)) return _back;
            _back = null;
            if (Time.unscaledTime < _backAt) return null;
            _backAt = Time.unscaledTime + 0.5f;
            try
            {
                var bottom = panel.GetComponentInChildren<BottomPanel>(true);
                var go = bottom != null ? AccessTools.Field(typeof(BottomPanel), "returnButtonPanel")?.GetValue(bottom) as GameObject : null;
                _back = go != null ? go.transform as RectTransform : null;
                if (_back != null) Plugin.Trace("[dock] return button panel: " + _back.name);
            }
            catch (Exception e) { Plugin.Caught("[dock] return panel: " + e.Message); }
            return _back;
        }

        private static void Corner(RectTransform panel, float scale)
        {
            var back = Back(panel);
            if (back == null) return;
            if (!Homes.ContainsKey(back)) Homes[back] = back.anchoredPosition;
            var canvas = panel.GetComponentInParent<Canvas>();
            var cam = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
            float right = float.MinValue, bottom = float.MaxValue;
            int count = 0;
            for (int i = 0; i < back.childCount; i++)
            {
                var kid = back.GetChild(i) as RectTransform;
                if (kid == null || !kid.gameObject.activeSelf) continue;
                kid.GetWorldCorners(Corners);
                var low = RectTransformUtility.WorldToScreenPoint(cam, Corners[0]);
                var high = RectTransformUtility.WorldToScreenPoint(cam, Corners[2]);
                if (high.x > right) right = high.x;
                if (low.y < bottom) bottom = low.y;
                count++;
            }
            if (count == 0) return;
            if (count != _backCount)
            {
                _backCount = count;
                Plugin.Trace("[dock] return buttons in the corner: " + count + ", pushing the whole group to the edge");
            }
            float edge = 8f * scale;
            float dx = Screen.width - edge - right;
            float dy = edge - bottom;
            if (Mathf.Abs(dx) < 0.5f && Mathf.Abs(dy) < 0.5f) return;
            back.anchoredPosition += new Vector2(dx, dy) / scale;
        }

        private static void Uncorner()
        {
            Vector2 home;
            if (_back != null && Homes.TryGetValue(_back, out home)) _back.anchoredPosition = home;
        }

        private static RectTransform Row(RectTransform panel)
        {
            if (_row != null && _row.IsChildOf(panel)) return _row;
            _row = null;
            if (Time.unscaledTime < _rowAt) return null;
            _rowAt = Time.unscaledTime + 0.5f;
            try
            {
                var bottom = panel.GetComponentInChildren<BottomPanel>(true);
                var go = bottom != null ? AccessTools.Field(typeof(BottomPanel), "buttonsPanel")?.GetValue(bottom) as GameObject : null;
                _row = go != null ? go.transform as RectTransform : null;
                if (_row != null)
                {
                    KeepRow(_row);
                    Plugin.Trace("[dock] location buttons panel: " + _row.name);
                }
            }
            catch (Exception e) { Plugin.Caught("[dock] buttons panel: " + e.Message); }
            return _row;
        }

        private static bool Tight(RectTransform row)
        {
            try
            {
                var group = row.GetComponent<HorizontalOrVerticalLayoutGroup>();
                if (group == null) { Pack(row); return false; }
                if (!ReferenceEquals(_rowGroup, group))
                {
                    _rowGroup = group;
                    _rowSpacing = group.spacing;
                    _rowAlign = group.childAlignment;
                    _rowKept = true;
                    _rowTold = false;
                }
                if (!group.enabled) group.enabled = true;

                float slack = 0f;
                int seen = 0;
                for (int i = 0; i < row.childCount; i++)
                {
                    var kid = row.GetChild(i) as RectTransform;
                    if (kid == null || !kid.gameObject.activeSelf) continue;
                    float lo, hi;
                    if (!Edges(row, kid, out lo, out hi)) continue;
                    slack += kid.rect.width - (hi - lo);
                    seen++;
                }
                if (seen == 0) return false;

                float want = TightGap - slack / seen;
                if (!_rowTold)
                {
                    _rowTold = true;
                    Plugin.Trace("[dock] location buttons: " + seen + " pcs, empty space per slot "
                        + Mathf.RoundToInt(slack / seen) + ", spacing " + Mathf.RoundToInt(group.spacing)
                        + " → " + Mathf.RoundToInt(want));
                }
                bool changed = false;
                if (Mathf.Abs(group.spacing - want) > 1f) { group.spacing = want; changed = true; }
                int band = (int)group.childAlignment / 3;
                var middle = (TextAnchor)(band * 3 + 1);
                if (group.childAlignment != middle) { group.childAlignment = middle; changed = true; }
                return changed;
            }
            catch (Exception e) { Plugin.Caught("[dock] location buttons: " + e.Message); return false; }
        }

        private static void Pack(RectTransform row)
        {
            float x = 0f;
            bool moved = false;
            for (int i = 0; i < row.childCount; i++)
            {
                var kid = row.GetChild(i) as RectTransform;
                if (kid == null || !kid.gameObject.activeSelf) continue;
                if (!Homes.ContainsKey(kid)) Homes[kid] = kid.anchoredPosition;
                float lo, hi;
                if (!Edges(row, kid, out lo, out hi))
                {
                    float half = kid.rect.width * kid.localScale.x * 0.5f;
                    float mid = row.InverseTransformPoint(kid.position).x;
                    lo = mid - half;
                    hi = mid + half;
                }
                float want = kid.anchoredPosition.x + (x - lo);
                if (Mathf.Abs(kid.anchoredPosition.x - want) > 0.5f)
                {
                    kid.anchoredPosition = new Vector2(want, kid.anchoredPosition.y);
                    moved = true;
                }
                x += hi - lo + TightGap;
            }
            if (moved) Plugin.Trace("[dock] location buttons moved close together");
        }

        private static bool Edges(RectTransform row, RectTransform kid, out float lo, out float hi)
        {
            lo = float.MaxValue;
            hi = float.MinValue;
            foreach (var art in kid.GetComponentsInChildren<Graphic>(false))
            {
                if (art == null || !art.enabled || art.color.a < 0.02f) continue;
                art.rectTransform.GetWorldCorners(Corners);
                for (int c = 0; c < 4; c++)
                {
                    float at = row.InverseTransformPoint(Corners[c]).x;
                    if (at < lo) lo = at;
                    if (at > hi) hi = at;
                }
            }
            return hi > lo;
        }

        private static void Center(RectTransform panel, float scale)
        {
            _centerOn = true;
            _centerScale = scale;
            var row = Row(panel);
            if (row == null) return;
            Recenter(row, scale);
        }

        private static void KeepRow(RectTransform row)
        {
            if (row != null && row.GetComponent<RowKeeper>() == null) row.gameObject.AddComponent<RowKeeper>();
        }

        internal static void ButtonAdded(BottomPanel bottom)
        {
            try
            {
                if (!_centerOn || bottom == null) return;
                var go = AccessTools.Field(typeof(BottomPanel), "buttonsPanel")?.GetValue(bottom) as GameObject;
                var row = go != null ? go.transform as RectTransform : null;
                if (row == null) return;
                if (_row != row) { _row = row; _rowSig = 0; }
                KeepRow(row);
                Recenter(row, _centerScale);
            }
            catch (Exception e) { Plugin.Caught("[dock] location button added: " + e.Message); }
        }

        internal sealed class RowKeeper : MonoBehaviour
        {
            private void LateUpdate()
            {
                if (!_centerOn || _row != transform) return;
                try { Recenter(_row, _centerScale); }
                catch (Exception e) { Plugin.Caught("[dock] location buttons each frame: " + e.Message); }
            }
        }

        private static int Sig(RectTransform row)
        {
            int sig = 17;
            for (int i = 0; i < row.childCount; i++)
            {
                var kid = row.GetChild(i);
                if (kid.gameObject.activeSelf) sig = sig * 31 + kid.GetInstanceID();
            }
            return sig * 31 + Mathf.RoundToInt(row.rect.width);
        }

        private static void Recenter(RectTransform row, float scale)
        {
            int sig = Sig(row);
            bool fresh = sig != _rowSig;
            if (fresh)
            {
                _rowSig = sig;
                LayoutRebuilder.ForceRebuildLayoutImmediate(row);
            }
            if (Tight(row) || fresh) LayoutRebuilder.ForceRebuildLayoutImmediate(row);
            if (!Homes.ContainsKey(row)) Homes[row] = row.anchoredPosition;
            var canvas = row.GetComponentInParent<Canvas>();
            var cam = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
            float left = float.MaxValue, right = float.MinValue;
            for (int i = 0; i < row.childCount; i++)
            {
                var kid = row.GetChild(i) as RectTransform;
                if (kid == null || !kid.gameObject.activeSelf) continue;
                kid.GetWorldCorners(Corners);
                float one = RectTransformUtility.WorldToScreenPoint(cam, Corners[0]).x;
                float two = RectTransformUtility.WorldToScreenPoint(cam, Corners[2]).x;
                if (one < left) left = one;
                if (two > right) right = two;
            }
            if (right <= left) return;
            float shift = Screen.width * 0.5f - (left + right) * 0.5f;
            if (Mathf.Abs(shift) < 0.5f) return;
            row.anchoredPosition += new Vector2(shift / scale, 0f);
        }

        private static void Uncenter()
        {
            _centerOn = false;
            _rowSig = 0;
            Vector2 home;
            if (_rowKept && _rowGroup != null)
            {
                _rowGroup.spacing = _rowSpacing;
                _rowGroup.childAlignment = _rowAlign;
                if (!_rowGroup.enabled) _rowGroup.enabled = true;
                _rowKept = false;
                _rowTold = false;
            }
            if (_row == null) return;
            if (Homes.TryGetValue(_row, out home)) _row.anchoredPosition = home;
            for (int i = 0; i < _row.childCount; i++)
            {
                var kid = _row.GetChild(i) as RectTransform;
                if (kid != null && Homes.TryGetValue(kid, out home)) kid.anchoredPosition = home;
            }
        }

        private static void Trim(RectTransform panel)
        {
            for (int i = 0; i < panel.childCount; i++)
            {
                var group = panel.GetChild(i);
                for (int j = 0; j < group.childCount; j++)
                {
                    var item = group.GetChild(j) as RectTransform;
                    if (item == null) continue;
                    if (Mathf.Abs(item.localScale.x - Small) > 0.001f) item.localScale = Vector3.one * Small;
                }
                foreach (var art in group.GetComponents<Image>())
                {
                    var rt = art.rectTransform;
                    if (art.enabled && rt.rect.width > 600f && rt.rect.height < 30f) art.enabled = false;
                }
            }
            foreach (var art in panel.GetComponents<Image>())
            {
                var rt = art.rectTransform;
                if (art.enabled && rt.rect.width > 600f && rt.rect.height < 30f) art.enabled = false;
            }
        }

        private static void Grow(RectTransform panel)
        {
            for (int i = 0; i < panel.childCount; i++)
            {
                var group = panel.GetChild(i);
                for (int j = 0; j < group.childCount; j++)
                {
                    var item = group.GetChild(j) as RectTransform;
                    if (item != null) item.localScale = Vector3.one;
                }
                foreach (var art in group.GetComponents<Image>()) art.enabled = true;
            }
            foreach (var art in panel.GetComponents<Image>()) art.enabled = true;
        }
    }
}
