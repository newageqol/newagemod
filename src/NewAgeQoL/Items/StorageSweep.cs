using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace NewAgeQoL
{
    internal static class StorageSweep
    {
        private const float Near = 14f;
        private const float Line = 2f;

        private static readonly List<int> Under = new List<int>();

        private static StorageGrid _grid;
        private static object _source;
        private static Camera _eye;
        private static Vector2 _origin;
        private static Vector2 _from;
        private static bool _drop;
        private static RectTransform _frame;
        private static GameObject _floor;

        internal static void Floor(BasePanelContentWindow window, bool toBox, bool on)
        {
            if (_floor == null)
            {
                if (!on) return;
                var grid = StorageGrid.Of(window, toBox);
                if (grid == null) return;
                _floor = new GameObject("QoLSweep", typeof(RectTransform), typeof(Image), typeof(StorageSweepHand));
                _floor.transform.SetParent(grid.View, false);
                Ui.Place((RectTransform)_floor.transform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
                _floor.transform.SetAsFirstSibling();
                _floor.GetComponent<Image>().color = Color.clear;
            }
            if (_floor.activeSelf != on) _floor.SetActive(on);
        }

        internal static void Hook(GameObject cell, bool on)
        {
            var hand = cell.GetComponent<StorageSweepHand>();
            if (hand == null)
            {
                if (!on) return;
                hand = cell.AddComponent<StorageSweepHand>();
            }
            if (hand.enabled != on) hand.enabled = on;
        }

        internal static void Begin(PointerEventData data)
        {
            Stop();
            try
            {
                var grid = StoragePick.Field();
                if (grid == null || !grid.Alive || !grid.Origin(out _origin)) return;
                data.eligibleForClick = false;
                _eye = data.pressEventCamera;
                _grid = grid;
                _source = grid.Source;
                grid.Halt();
                if (!Spot(data.pressPosition, out _from)) { Stop(); return; }
                Cover(_from);
                int id = 0, quantity;
                _drop = Under.Count > 0 && grid.Item(Under[0], out id, out quantity) && StoragePick.Has(id);
                StoragePick.Hold();
                Journal.Trace("[storage pick] sweep " + (_drop ? "off" : "on") + " from " + (Under.Count > 0 ? "item " + id : "empty place") + ", items in tab " + grid.Count);
                Apply(data.position);
            }
            catch (Exception e)
            {
                Stop();
                Journal.Caught("[storage pick] sweep start: " + e.Message);
            }
        }

        internal static void End(PointerEventData data)
        {
            if (_grid == null) return;
            try { if (Live()) Apply(data.position); }
            finally { Finish(); }
        }

        private static void Finish()
        {
            Stop();
            Journal.Trace("[storage pick] sweep done, picked " + StoragePick.Count);
        }

        internal static void Tick()
        {
            if (_grid == null) return;
            try { Follow(); }
            catch (Exception e)
            {
                Stop();
                Journal.Caught("[storage pick] sweep: " + e.Message);
            }
        }

        private static void Follow()
        {
            if (!Live()) { Finish(); return; }
            Vector2 at = Input.mousePosition, spot;
            bool held = Input.GetMouseButton(0);
            if (held && RectTransformUtility.ScreenPointToLocalPointInRectangle(_grid.View, at, _eye, out spot))
            {
                var view = _grid.View.rect;
                float pull = SweepMath.Pull(spot.y, view.yMin, view.yMax, Near);
                if (pull != 0f) _grid.Move(pull * Mathf.Min(Time.unscaledDeltaTime, 0.05f));
            }
            Apply(at);
            if (!held) Finish();
        }

        internal static void Stop()
        {
            _grid = null;
            _source = null;
            _eye = null;
            if (_frame != null) UnityEngine.Object.Destroy(_frame.gameObject);
            _frame = null;
        }

        private static bool Live() => _grid.Alive && StoragePick.Open && ReferenceEquals(_source, _grid.Source);

        private static bool Spot(Vector2 screen, out Vector2 at)
        {
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(_grid.View, screen, _eye, out at)) return false;
            at = new Vector2(at.x - _origin.x, _origin.y + _grid.Shift - at.y);
            return true;
        }

        private static void Cover(Vector2 to) => SweepMath.Covered(_from, to, _grid.Cell, _grid.Step, _grid.Columns, _grid.Count, Under);

        private static void Apply(Vector2 screen)
        {
            Vector2 to;
            if (!Spot(screen, out to)) return;
            Cover(to);
            StoragePick.Restore();
            foreach (int index in Under)
            {
                int id, quantity;
                if (_grid.Item(index, out id, out quantity)) StoragePick.Take(id, quantity, !_drop);
            }
            Draw(to);
        }

        private static void Draw(Vector2 to)
        {
            if (_frame == null) _frame = Outline(_grid.View, _drop ? Theme.Bad : Theme.Good);
            _frame.localPosition = new Vector3(_origin.x + Mathf.Min(_from.x, to.x), _origin.y + _grid.Shift - Mathf.Min(_from.y, to.y), 0f);
            _frame.sizeDelta = new Vector2(Mathf.Abs(to.x - _from.x), Mathf.Abs(to.y - _from.y));
        }

        private static RectTransform Outline(RectTransform view, Color color)
        {
            var frame = Fill(view, "QoLSweepFrame", new Color(color.r, color.g, color.b, 0.14f));
            frame.anchorMin = frame.anchorMax = new Vector2(0.5f, 0.5f);
            frame.pivot = new Vector2(0f, 1f);
            frame.SetAsLastSibling();
            Ui.Place(Fill(frame, "top", color), new Vector2(0f, 1f), Vector2.one, new Vector2(0.5f, 1f), new Vector2(0f, -Line), Vector2.zero);
            Ui.Place(Fill(frame, "bottom", color), Vector2.zero, new Vector2(1f, 0f), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(0f, Line));
            Ui.Place(Fill(frame, "left", color), Vector2.zero, new Vector2(0f, 1f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(Line, 0f));
            Ui.Place(Fill(frame, "right", color), new Vector2(1f, 0f), Vector2.one, new Vector2(1f, 0.5f), new Vector2(-Line, 0f), Vector2.zero);
            return frame;
        }

        private static RectTransform Fill(Transform host, string name, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(host, false);
            var image = go.GetComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return (RectTransform)go.transform;
        }
    }

    internal sealed class StorageSweepHand : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        public void OnBeginDrag(PointerEventData data)
        {
            if (data.button == PointerEventData.InputButton.Left) StorageSweep.Begin(data);
        }

        public void OnDrag(PointerEventData data) { }

        public void OnEndDrag(PointerEventData data)
        {
            if (data.button == PointerEventData.InputButton.Left) StorageSweep.End(data);
        }
    }
}
