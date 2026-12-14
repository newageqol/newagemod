using UnityEngine;

namespace NewAgeQoL
{
    internal static partial class CombatBar
    {
        private static void Veil(Bare bare)
        {
            if (bare.Grid == null) return;
            if (bare.Veil == null)
            {
                var group = bare.Grid.GetComponent<CanvasGroup>();
                bool ours = group == null;
                if (ours) group = bare.Grid.gameObject.AddComponent<CanvasGroup>();
                if (!bare.Groups.ContainsKey(group))
                    bare.Groups[group] = new WasOn { Alpha = group.alpha, Blocks = group.blocksRaycasts, Ours = ours };
                bare.Veil = group;
            }
            if (bare.Veil.alpha != 0f) bare.Veil.alpha = 0f;
            if (bare.Veil.blocksRaycasts) bare.Veil.blocksRaycasts = false;
        }
    }
}
