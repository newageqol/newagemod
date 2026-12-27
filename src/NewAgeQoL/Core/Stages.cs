using System;
using System.Collections.Generic;
using UnityEngine;

namespace NewAgeQoL
{
    internal static class Stages
    {
        private static readonly List<Canvas> Live = new List<Canvas>();

        internal static void Born(Canvas canvas)
        {
            Sweep();
            if (canvas != null && !Live.Contains(canvas)) Live.Add(canvas);
        }

        private static void Sweep()
        {
            for (int i = Live.Count - 1; i >= 0; i--)
                if (Live[i] == null) Live.RemoveAt(i);
        }

        internal static Component First(Type type, Func<Component, bool> fits)
        {
            Sweep();
            foreach (var canvas in Live)
                foreach (var one in canvas.GetComponentsInChildren(type, false))
                    if (fits(one)) return one;
            return null;
        }

        internal static void Gather<T>(List<Component> into) where T : Component
        {
            Sweep();
            foreach (var canvas in Live)
                foreach (var one in canvas.GetComponentsInChildren<T>(false))
                    if (!into.Contains(one)) into.Add(one);
        }
    }
}
