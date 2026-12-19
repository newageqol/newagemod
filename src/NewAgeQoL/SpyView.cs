using System;
using System.Collections;
using System.Collections.Generic;
using HarmonyLib;
using Transport.Messages.Responses.Newmap;
using UnityEngine;
using UnityEngine.UI;

namespace NewAgeQoL
{
    internal static class SpyView
    {
        private const string PanelName = "QoLScoutWindow";
        private const int Columns = 6;
        private const float Card = 120f;
        private const float Wide = 760f;
        private const int MaxRows = 3;
        private const float Narrow = 300f;

        internal static void Clean(SpyGlassResponseMessage msg)
        {
            if (msg == null || msg.Users == null) return;
            var seen = new Dictionary<int, SpyGlassInfoMessage>();
            var kept = new List<SpyGlassInfoMessage>();
            int twins = 0;
            foreach (var one in msg.Users)
            {
                if (one == null || one.User == null) continue;
                SpyGlassInfoMessage first;
                if (seen.TryGetValue(one.User.UserId, out first))
                {
                    first.InCombat |= one.InCombat;
                    first.HasTeam |= one.HasTeam;
                    twins++;
                    continue;
                }
                seen[one.User.UserId] = one;
                kept.Add(one);
            }
            msg.Users = kept;
            Plugin.Trace("[spyglass] players " + kept.Count + ", repeats dropped " + twins);
        }

        internal static void Born(SpyglassDialog box)
        {
            if (box == null || Plugin.Instance == null) return;
            Plugin.Instance.StartCoroutine(Later(box));
        }

        private static IEnumerator Later(SpyglassDialog box)
        {
            yield return null;
            try { Shape(box); }
            catch (Exception e) { Plugin.Caught("[spyglass] window: " + e.Message); }
        }

        private static void Shape(SpyglassDialog box)
        {
            if (box == null || !box.isActiveAndEnabled || box.transform.Find(PanelName) != null) return;
            var root = box.transform as RectTransform;
            var man = AccessTools.Field(typeof(SpyglassDialog), "SpyglassWidgetManager")?.GetValue(box) as SpyglassWidgetManager;
            if (root == null || man == null) { Plugin.Trace("[spyglass] window parts not found"); return; }

            var cards = new List<GameObject>();
            int fighting = 0;
            foreach (var w in man.Widgets)
            {
                if (w == null) continue;
                cards.Add(w.gameObject);
                var mark = AccessTools.Field(typeof(SpyglassWidget), "_inCombatImage")?.GetValue(w) as GameObject;
                if (mark != null && mark.activeSelf) fighting++;
            }

            var panel = ScoutView.Panel(root, false);
            Head(panel, box);
            string count = Lang.F("Игроков рядом: {0}", cards.Count) + (fighting > 0 ? " · " + Lang.F("в бою: {0}", fighting) : "");
            ScoutView.Caption(panel, cards.Count > 0 ? count : Lang.T("Рядом никого нет"));
            var grid = ScoutView.Grid(panel, "players", cards, Mathf.Max(1, Mathf.Min(Columns, cards.Count)), Card, Wide);
            if (grid != null) Fold(panel, grid, cards.Count);
            Bottom(panel, box);
            Fit(panel, grid);

            ScoutView.Hide(root, panel);
            LayoutRebuilder.ForceRebuildLayoutImmediate(panel);
            Plugin.Trace("[spyglass] own window: players " + cards.Count + ", in fight " + fighting);
        }

        private static void Head(RectTransform panel, SpyglassDialog box)
        {
            var row = ScoutView.Row(panel, "head", 26f);
            var title = OnlineWindow.Label(row, Lang.T("Подзорная труба"), 16, FontStyle.Bold, WardrobeLook.Accent);
            title.alignment = TextAnchor.MiddleLeft;
            title.raycastTarget = false;
            OnlineWindow.Place(title.rectTransform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), new Vector2(2f, 0f), new Vector2(-30f, 0f));
            var close = OnlineWindow.MakeGameButton(row, "X", 24f, 24f, () => Shut(box));
            close.GetComponent<Image>().color = WardrobeLook.Danger;
            close.GetComponent<LayoutElement>().ignoreLayout = true;
            OnlineWindow.Place((RectTransform)close.transform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
                new Vector2(-24f, -12f), new Vector2(0f, 12f));
        }

        private static void Fold(RectTransform panel, RectTransform grid, int count)
        {
            var layout = grid.GetComponent<GridLayoutGroup>();
            if (layout == null) return;
            int cols = Mathf.Max(1, layout.constraintCount);
            int rows = (count + cols - 1) / cols;
            if (rows <= MaxRows) return;
            float step = layout.cellSize.y + layout.spacing.y;
            float wide = cols * layout.cellSize.x + (cols - 1) * layout.spacing.x + layout.padding.horizontal;
            var view = new GameObject("view", typeof(RectTransform), typeof(RectMask2D), typeof(Image), typeof(ScrollRect), typeof(LayoutElement));
            view.transform.SetParent(panel, false);
            view.transform.SetSiblingIndex(grid.GetSiblingIndex());
            var size = view.GetComponent<LayoutElement>();
            size.minHeight = size.preferredHeight = MaxRows * step + layout.padding.vertical - layout.spacing.y + step * 0.4f;
            size.minWidth = size.preferredWidth = wide;
            view.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0f);
            grid.SetParent(view.transform, false);
            grid.anchorMin = new Vector2(0f, 1f);
            grid.anchorMax = new Vector2(1f, 1f);
            grid.pivot = new Vector2(0.5f, 1f);
            grid.anchoredPosition = Vector2.zero;
            grid.sizeDelta = Vector2.zero;
            grid.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            var scroll = view.GetComponent<ScrollRect>();
            scroll.content = grid;
            scroll.viewport = (RectTransform)view.transform;
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = step * 0.5f;
        }

        private static void Fit(RectTransform panel, RectTransform grid)
        {
            float wide = Narrow;
            var layout = grid != null ? grid.GetComponent<GridLayoutGroup>() : null;
            if (layout != null)
            {
                int cols = Mathf.Max(1, layout.constraintCount);
                wide = Mathf.Max(wide, cols * layout.cellSize.x + (cols - 1) * layout.spacing.x + layout.padding.horizontal);
            }
            foreach (Transform child in panel)
            {
                var size = child.GetComponent<LayoutElement>();
                if (size == null || size.ignoreLayout) continue;
                size.minWidth = size.preferredWidth = wide;
            }
        }

        private static void Bottom(RectTransform panel, SpyglassDialog box)
        {
            var row = ScoutView.Row(panel, "bottom", 56f);
            var go = OnlineWindow.MakeGameButton(row, Lang.T("Закрыть"), 260f, 42f, () => Shut(box));
            go.GetComponent<LayoutElement>().ignoreLayout = true;
            OnlineWindow.Place((RectTransform)go.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(-130f, -21f), new Vector2(130f, 21f));
            var label = go.GetComponentInChildren<Text>();
            if (label != null) { label.resizeTextMaxSize = 20; label.fontSize = 20; }
        }

        private static void Shut(SpyglassDialog box)
        {
            try
            {
                if (box != null && box.CloseButton != null) box.CloseButton.onClick.Invoke();
                else if (box != null) AccessTools.Method(box.GetType(), "Close")?.Invoke(box, null);
            }
            catch (Exception e) { Plugin.Caught("[spyglass] close: " + e.Message); }
        }
    }

    [HarmonyPatch(typeof(SpyglassDialog), "InitializeDialog")]
    internal static class SpyViewPatch
    {
        private static void Prefix(SpyGlassResponseMessage dialogParams)
        {
            try { SpyView.Clean(dialogParams); }
            catch (Exception e) { Plugin.Caught("[spyglass] repeats: " + e.Message); }
        }

        private static void Postfix(SpyglassDialog __instance)
        {
            try { SpyView.Born(__instance); }
            catch (Exception e) { Plugin.Caught("[spyglass] window shape: " + e.Message); }
        }
    }
}
