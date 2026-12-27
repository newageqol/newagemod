using System;
using System.Collections.Generic;
using HarmonyLib;
using Transport.Messages.Responses.Combat;

namespace NewAgeQoL
{
    [HarmonyPatch(typeof(CombatData), nameof(CombatData.UpdateIndicators))]
    internal static class Decayed
    {
        [HarmonyPrefix]
        private static void Sweep(CombatData __instance, ref List<CharacterIndicatorsMessage> newIndicators)
        {
            try
            {
                if (__instance == null || newIndicators == null) return;
                List<CharacterIndicatorsMessage> kept = null;
                for (int i = 0; i < newIndicators.Count; i++)
                {
                    var one = newIndicators[i];
                    if (one == null || one.Decayed != true)
                    {
                        if (kept != null) kept.Add(one);
                        continue;
                    }
                    if (kept == null) kept = new List<CharacterIndicatorsMessage>(newIndicators.GetRange(0, i));
                    Journal.Trace("[combat] body " + one.UserId + " decayed - removing from the field");
                    try
                    {
                        AbstractCharacter body;
                        if (__instance.Characters != null && __instance.Characters.TryGetValue(one.UserId, out body)) ChatDock.Fallen(__instance, body);
                        __instance.RemoveCharacter(one.UserId);
                    }
                    catch (Exception e) { Journal.Caught("[combat] body " + one.UserId + " not removed: " + e); }
                }
                if (kept != null) newIndicators = kept;
            }
            catch (Exception e) { Journal.Caught("[combat] decayed bodies: " + e.Message); }
        }
    }
}
