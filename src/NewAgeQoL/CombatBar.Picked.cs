using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;

namespace NewAgeQoL
{
    internal static partial class CombatBar
    {
        private static readonly System.Reflection.FieldInfo UpArrow = AccessTools.Field(typeof(Grid<IEnchantmentData>), "UpScrollButton");
        private static readonly System.Reflection.FieldInfo DownArrow = AccessTools.Field(typeof(Grid<IEnchantmentData>), "DownScrollButton");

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
                var grid = bare.Grid.GetComponent<EnchantmentsPanel>();
                Mute(bare, grid != null ? UpArrow?.GetValue(grid) as Button : null);
                Mute(bare, grid != null ? DownArrow?.GetValue(grid) as Button : null);
            }
            if (bare.Veil.alpha != 0f) bare.Veil.alpha = 0f;
            if (bare.Veil.blocksRaycasts) bare.Veil.blocksRaycasts = false;
            foreach (var pair in bare.Groups)
            {
                var one = pair.Key;
                if (one == null || one == bare.Veil) continue;
                if (one.alpha != 0f) one.alpha = 0f;
                if (one.blocksRaycasts) one.blocksRaycasts = false;
            }
        }

        private static void Mute(Bare bare, Button arrow)
        {
            if (arrow == null || arrow.transform.IsChildOf(bare.Grid)) return;
            var group = arrow.GetComponent<CanvasGroup>();
            bool ours = group == null;
            if (ours) group = arrow.gameObject.AddComponent<CanvasGroup>();
            if (!bare.Groups.ContainsKey(group))
                bare.Groups[group] = new WasOn { Alpha = group.alpha, Blocks = group.blocksRaycasts, Ours = ours };
            Plugin.Trace("[bar] picked effects scroll arrow hidden: " + arrow.name);
        }
    }
}
