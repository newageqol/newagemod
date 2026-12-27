using System;
using System.Collections.Generic;
using UnityEngine;

namespace NewAgeQoL
{
    internal static class SweepMath
    {
        internal static void Covered(Vector2 from, Vector2 to, Vector2 cell, Vector2 step, int columns, int count, List<int> into)
        {
            into.Clear();
            if (columns <= 0 || count <= 0 || step.x <= 0f || step.y <= 0f) return;
            int left = First(Mathf.Min(from.x, to.x), cell.x, step.x);
            int right = Last(Mathf.Max(from.x, to.x), step.x, columns - 1);
            int top = First(Mathf.Min(from.y, to.y), cell.y, step.y);
            int bottom = Last(Mathf.Max(from.y, to.y), step.y, (count - 1) / columns);
            for (int row = top; row <= bottom; row++)
                for (int column = left; column <= right; column++)
                {
                    int index = row * columns + column;
                    if (index < count) into.Add(index);
                }
        }

        internal static float Pull(float point, float low, float high, float near)
        {
            float past = point > high - near ? point - (high - near) : point < low + near ? point - (low + near) : 0f;
            if (past == 0f) return 0f;
            return -Mathf.Sign(past) * Mathf.Min(160f + Mathf.Abs(past) * 8f, 1400f);
        }

        private static int First(float edge, float cell, float step) => Mathf.Max(0, Mathf.FloorToInt((edge - cell) / step) + 1);

        private static int Last(float edge, float step, int most) => Mathf.Min(most, Mathf.FloorToInt(edge / step));
    }

    internal abstract class StorageGrid
    {
        internal abstract bool Alive { get; }
        internal abstract RectTransform View { get; }
        internal abstract object Source { get; }
        internal abstract int Count { get; }
        internal abstract int Columns { get; }
        internal abstract Vector2 Cell { get; }
        internal abstract Vector2 Step { get; }
        internal abstract float Shift { get; }
        internal abstract void Move(float by);
        internal abstract void Halt();
        internal abstract bool Origin(out Vector2 at);
        internal abstract bool Item(int index, out int id, out int quantity);

        internal static StorageGrid Of(BasePanelContentWindow window, bool toBox)
        {
            if (window == null) return null;
            if (toBox)
            {
                var bag = window.GetComponentInChildren<InventoryThingGrid>(false);
                return bag != null ? new StorageGrid<InventoryThingTabContentDto>(bag, one => one.InventoryId) : null;
            }
            var box = window.GetComponentInChildren<ShopThingGrid>(false);
            return box != null ? new StorageGrid<IThingTradeItem>(box, one => one.Id) : null;
        }
    }

    internal sealed class StorageGrid<T> : StorageGrid where T : class, ITabContentItem
    {
        private static readonly Vector3[] Corners = new Vector3[4];

        private readonly Grid<T> _grid;
        private readonly Func<T, int> _id;

        internal StorageGrid(Grid<T> grid, Func<T, int> id)
        {
            _grid = grid;
            _id = id;
        }

        private List<T> Things => _grid._dataProvider != null ? _grid._dataProvider.Content : null;

        internal override bool Alive => _grid != null && _grid.isActiveAndEnabled;

        internal override RectTransform View => (RectTransform)_grid.transform;

        internal override object Source => _grid._dataProvider;

        internal override int Count => Things != null ? Things.Count : 0;

        internal override int Columns => _grid.Columns;

        internal override Vector2 Cell => _grid.ItemSize;

        internal override Vector2 Step => _grid.ItemSize + _grid.GridLayout.spacing;

        internal override float Shift => _grid.ScrollPos * Mathf.Max(0f, _grid._maxScrollPosition);

        internal override void Move(float by)
        {
            float most = _grid._maxScrollPosition;
            if (most > 0f) _grid.ScrollPos = Mathf.Clamp01(_grid.ScrollPos + by / most);
        }

        internal override void Halt() => _grid._scrollSpeed = 0f;

        internal override bool Origin(out Vector2 at)
        {
            at = Vector2.zero;
            var cells = _grid._itemRenderers;
            if (cells.Count == 0 || cells[0] == null) return false;
            ((RectTransform)cells[0].transform).GetWorldCorners(Corners);
            at = View.InverseTransformPoint(Corners[1]);
            at.y += _grid._dataScrollPosition * Step.y - Shift;
            return true;
        }

        internal override bool Item(int index, out int id, out int quantity)
        {
            id = 0;
            quantity = 0;
            var things = Things;
            if (things == null || index < 0 || index >= things.Count || things[index] == null) return false;
            id = _id(things[index]);
            quantity = things[index].Quantity;
            return id > 0;
        }
    }
}
