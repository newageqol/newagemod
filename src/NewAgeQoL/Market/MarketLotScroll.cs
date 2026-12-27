using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace NewAgeQoL
{
    [HarmonyPatch(typeof(Grid<MarketProposalListItemDTO>), nameof(Grid<MarketProposalListItemDTO>.OnScrollChanged))]
    internal static class MarketLotScrollPatch
    {
        private static bool Prefix(MonoBehaviour __instance, float value) => !(__instance is MarketProposalListGrid grid && MarketLotScroll.Place(grid, value));
    }

    internal static class MarketLotScroll
    {
        private static readonly Type G = typeof(Grid<MarketProposalListItemDTO>);
        private static readonly Dictionary<int, float> Rest = new Dictionary<int, float>();
        private static bool _told;

        internal static bool Place(MarketProposalListGrid grid, float value)
        {
            try
            {
                if (grid == null) return false;
                var panel = grid._dataPanelTransform;
                var layout = grid.GridLayout;
                var renderers = grid._itemRenderers;
                if (panel == null || layout == null || renderers == null || renderers.Count == 0) return false;

                int id = grid.GetInstanceID();
                if (!Rest.TryGetValue(id, out float rest))
                {
                    rest = panel.localPosition.y;
                    Rest[id] = rest;
                }

                float pos = Mathf.Clamp01(value);
                grid._scrollPos = pos;
                float max = Mathf.Max(0f, grid._maxScrollPosition);
                var up = grid.UpScrollButton;
                var down = grid.DownScrollButton;
                if (up != null && up.targetGraphic != null) up.targetGraphic.enabled = pos > 0.001f;
                if (down != null && down.targetGraphic != null) down.targetGraphic.enabled = pos < 0.999f && max > 0f;

                float cell = grid.ItemSize.y + layout.spacing.y;
                if (cell < 1f) return false;
                int columns = Mathf.Max(1, grid.Columns);
                int shown = renderers.Count / columns;
                int total = grid._totalRowCount;
                float num = pos * max;
                int first = Mathf.Clamp((int)(num / cell), 0, Mathf.Max(0, total - shown));
                grid._currentScrollItems = first;
                grid.DataScrollPosition = first;

                var parent = panel.parent;
                float k = parent != null ? grid.transform.lossyScale.y / Mathf.Max(parent.lossyScale.y, 0.0001f) : 1f;
                var p = panel.localPosition;
                p.y = rest + (num - first * cell) * k;
                panel.localPosition = p;

                if (!_told && pos >= 0.999f)
                {
                    _told = true;
                    Journal.Trace("[market] lot list scrolled to the end: rows " + total + ", shown " + shown + ", first " + first + ", offset " + (num - first * cell).ToString("0"));
                }
                return true;
            }
            catch (Exception e)
            {
                Journal.Caught("[market] lot scroll: " + e.Message);
                return false;
            }
        }
    }
}
