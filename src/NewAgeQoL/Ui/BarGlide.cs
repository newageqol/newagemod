using System;
using UnityEngine;

namespace NewAgeQoL
{
    internal sealed class BarGlide
    {
        private const float Rate = 8f;
        private const float Near = 0.002f;

        private bool _known;
        private bool _stir;
        private long _now, _top;
        private float _goal;

        internal float Front { get; private set; }

        internal static float Part(long now, long top) =>
            top > 0L ? Mathf.Clamp01((float)((double)Math.Max(now, 0L) / top)) : 0f;

        internal void Forget()
        {
            _known = false;
        }

        internal void Aim(long now, long top, bool jump)
        {
            float part = Part(now, top);
            if (jump || !_known || top != _top)
            {
                _known = true;
                _now = now;
                _top = top;
                _goal = Front = part;
                _stir = true;
                return;
            }
            if (now == _now) return;
            _now = now;
            _goal = part;
            _stir = true;
        }

        internal bool Step(float passed)
        {
            bool moved = _stir;
            _stir = false;
            if (Front == _goal) return moved;
            Front = Ease(Front, _goal, passed);
            return true;
        }

        private static float Ease(float from, float to, float passed)
        {
            float made = Mathf.Lerp(from, to, 1f - Mathf.Exp(-Rate * passed));
            return Mathf.Abs(made - to) < Near ? to : made;
        }
    }
}
