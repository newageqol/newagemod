using System;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;

namespace NewAgeQoL
{
    [HarmonyPatch(typeof(EnchantmentPanelsController), nameof(EnchantmentPanelsController.OnCharacterPanelClick))]
    internal static class EffectsHintLayer
    {
        private const int Layer = 295;

        private static void Postfix(EnchantmentPanelsController __instance)
        {
            try
            {
                var hint = __instance != null ? __instance._currentEnchantmentHint : null;
                if (hint == null) return;
                var go = hint.gameObject;
                var canvas = go.GetComponent<Canvas>();
                if (canvas == null) canvas = go.AddComponent<Canvas>();
                canvas.overrideSorting = true;
                canvas.sortingOrder = Layer;
                if (go.GetComponent<GraphicRaycaster>() == null) go.AddComponent<GraphicRaycaster>();
                Journal.Trace("[effects] game effects window lifted to layer " + Layer);
            }
            catch (Exception e) { Journal.Caught("[effects] game effects window layer: " + e.Message); }
        }
    }
}
