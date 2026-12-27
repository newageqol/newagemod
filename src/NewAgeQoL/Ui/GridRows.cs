using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;

namespace NewAgeQoL
{
    [HarmonyPatch(typeof(GridLayoutGroup), nameof(GridLayoutGroup.CalculateLayoutInputVertical))]
    internal static class GridRowsPatch
    {
        private static void Postfix(GridLayoutGroup __instance, ref Vector2 ___m_TotalMinSize)
        {
            if (__instance.constraint != GridLayoutGroup.Constraint.Flexible) return;
            float want = __instance.preferredHeight;
            if (___m_TotalMinSize.y < want) ___m_TotalMinSize.y = want;
        }
    }
}
