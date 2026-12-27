using System;
using UnityEngine;
using UnityEngine.UI;

namespace NewAgeQoL
{
    internal sealed class ListTop : MonoBehaviour
    {
        private const float Wheel = 60f;

        private ScrollRect _scroll;
        private RectTransform _window;
        private string _tag;
        private bool _touched;
        private bool _said;

        internal static void Hold(Component window, string tag)
        {
            try
            {
                if (window == null) return;
                var scroll = window.GetComponentInChildren<ScrollRect>(true);
                if (scroll == null) { Journal.Trace(tag + ": no scroll view"); return; }
                var pin = scroll.GetComponent<ListTop>() ?? scroll.gameObject.AddComponent<ListTop>();
                pin._scroll = scroll;
                pin._window = window.transform as RectTransform;
                pin._tag = tag;
                float was = scroll.scrollSensitivity;
                if (scroll.scrollSensitivity < Wheel) scroll.scrollSensitivity = Wheel;
                scroll.horizontal = false;
                scroll.movementType = ScrollRect.MovementType.Clamped;
                Journal.Trace(tag + " held at the top until scrolled by hand, wheel step " + was.ToString("0.#") + " -> " + scroll.scrollSensitivity.ToString("0.#"));
            }
            catch (Exception e) { Journal.Caught(tag + " top: " + e.Message); }
        }

        private void LateUpdate()
        {
            if (_touched || _scroll == null || !_scroll.vertical) return;
            if (Touched())
            {
                _touched = true;
                Journal.Trace(_tag + " touched by hand, no longer held at the top");
                return;
            }
            if (_scroll.verticalNormalizedPosition >= 0.999f) return;
            if (!_said)
            {
                _said = true;
                Journal.Trace(_tag + " drifted to " + _scroll.verticalNormalizedPosition.ToString("0.000") + ", returned to the top");
            }
            _scroll.StopMovement();
            _scroll.verticalNormalizedPosition = 1f;
        }

        private bool Touched()
        {
            if (Input.mouseScrollDelta.y == 0f && !Input.GetMouseButtonDown(0)) return false;
            var area = _window != null ? _window : _scroll.transform as RectTransform;
            if (area == null) return true;
            var canvas = area.GetComponentInParent<Canvas>();
            var eye = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
            return RectTransformUtility.RectangleContainsScreenPoint(area, Input.mousePosition, eye);
        }
    }
}
