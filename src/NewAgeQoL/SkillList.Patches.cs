using System;
using System.Collections.Generic;
using System.Text;
using HarmonyLib;
using Transport.Messages.Responses.Combat.Buttons;
using Transport.Messages.Responses.Hints;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace NewAgeQoL
{
    [HarmonyPatch(typeof(CombatController), "OnHexClick")]
    internal static class SkillListHexClickPatch
    {
        [HarmonyPriority(Priority.First)]
        private static bool Prefix(HexClickInfo target)
        {
            try
            {
                if (!SkillList.Eaten()) return true;
                if (target != null) target.Handled = true;
                Plugin.Trace("[aim] click on fighter does not fall through to the hex below");
                return false;
            }
            catch (Exception e) { Plugin.Caught("[aim] hex click: " + e.Message); return true; }
        }
    }

    [HarmonyPatch(typeof(CombatButtonsController), "OnEndPhase")]
    internal static class SkillListPhasePatch
    {
        private static void Postfix() => SkillList.PhaseOver();
    }

    [HarmonyPatch(typeof(CombatButtonsController), "OnCombatInitializedResponse")]
    internal static class SkillListInitPatch
    {
        private static void Postfix()
        {
            try { SkillList.Rehide(); }
            catch (Exception e) { Plugin.Caught("[skills] rehide: " + e.Message); }
        }
    }

    [HarmonyPatch(typeof(QuickButtonStateHolder), "CreateButton")]
    internal static class SkillListArrivalPatch
    {
        private static void Postfix(QuickButton __result, EQuickButtonType type)
        {
            try { SkillList.Came(__result, type); }
            catch (Exception e) { Plugin.Caught("[dodges] arrival: " + e.Message); }
        }
    }

    internal sealed class HoverWatch : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        internal Action OnEnter;
        internal Action OnExit;

        public void OnPointerEnter(PointerEventData e)
        {
            if (OnEnter != null) OnEnter();
        }

        public void OnPointerExit(PointerEventData e)
        {
            if (OnExit != null) OnExit();
        }

        private void OnDisable()
        {
            if (OnExit != null) OnExit();
        }
    }
}
