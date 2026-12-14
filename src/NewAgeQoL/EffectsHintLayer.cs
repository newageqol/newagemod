using System;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;

namespace NewAgeQoL
{
    [HarmonyPatch(typeof(EnchantmentPanelsController), "OnCharacterPanelClick")]
    internal static class EffectsHintLayer
    {
        private const int Layer = 295;

        private static readonly AccessTools.FieldRef<EnchantmentPanelsController, EnchantmentsHintPanel> Current =
            AccessTools.FieldRefAccess<EnchantmentPanelsController, EnchantmentsHintPanel>("_currentEnchantmentHint");

        private static void Postfix(EnchantmentPanelsController __instance)
        {
            try
            {
                var hint = __instance != null ? Current(__instance) : null;
                if (hint == null) return;
                var go = hint.gameObject;
                var canvas = go.GetComponent<Canvas>();
                if (canvas == null) canvas = go.AddComponent<Canvas>();
                canvas.overrideSorting = true;
                canvas.sortingOrder = Layer;
                if (go.GetComponent<GraphicRaycaster>() == null) go.AddComponent<GraphicRaycaster>();
                Plugin.Trace("[effects] game effects window lifted to layer " + Layer);
            }
            catch (Exception e) { Plugin.Caught("[effects] game effects window layer: " + e.Message); }
        }
    }
}
