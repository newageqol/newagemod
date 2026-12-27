using HarmonyLib;
using UnityEngine;

namespace NewAgeQoL
{
    [HarmonyPatch(typeof(CanvasFactory), nameof(CanvasFactory.InternalGenerateCanvas))]
    internal static class SideButtonsWindowOpened
    {
        private static void Postfix(Canvas __result)
        {
            Stages.Born(__result);
            SideButtons.WindowsMoved();
        }
    }

    [HarmonyPatch(typeof(CanvasFactory), nameof(CanvasFactory.ReleaseCanvas))]
    internal static class SideButtonsWindowClosed
    {
        private static void Postfix() => SideButtons.WindowsMoved();
    }
}
