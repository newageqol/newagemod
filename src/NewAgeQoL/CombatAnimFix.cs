using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;

namespace NewAgeQoL
{
    [HarmonyPatch(typeof(AnimationItem), "IsIdle")]
    public static class StuckAnimationPatch
    {
        private const float Limit = 2.5f;
        private const float Gap = 1f;

        private sealed class Watch
        {
            public float Since;
            public float Last;
            public bool Told;
        }

        private static readonly Dictionary<int, Watch> Waiting = new Dictionary<int, Watch>();

        private static void Postfix(AbstractCharacter character, ref bool __result)
        {
            try
            {
                if (character == null) return;
                int id = character.UserId;
                if (__result) { Waiting.Remove(id); return; }
                float now = Time.unscaledTime;
                Watch watch;
                if (!Waiting.TryGetValue(id, out watch) || now - watch.Last > Gap)
                {
                    if (watch == null)
                    {
                        if (Waiting.Count > 200) Waiting.Clear();
                        watch = new Watch();
                        Waiting[id] = watch;
                    }
                    watch.Since = now;
                    watch.Last = now;
                    watch.Told = false;
                    return;
                }
                watch.Last = now;
                if (now - watch.Since < Limit) return;
                __result = true;
                if (!watch.Told)
                {
                    watch.Told = true;
                    string state = "-";
                    try
                    {
                        var an = character.CharacterAnimator;
                        if (an != null) state = an.GetCurrentAnimatorStateInfo(0).shortNameHash + (an.IsInTransition(0) ? " (transition)" : "");
                    }
                    catch (System.Exception slip) { Plugin.Slip("[CombatAnimFix]", slip); }
                    Plugin.Warn("[combat] " + character.GetType().Name + " id " + character.UserId + " '" + character.Login
                                            + "' has not returned to idle for over " + Limit + " s (state " + state + ") - not waiting any longer");
                }
            }
            catch (System.Exception slip) { Plugin.Slip("[CombatAnimFix]", slip); }
        }
    }

    [HarmonyPatch(typeof(KickAnimationItem), "Done", MethodType.Getter)]
    public static class SilentStrikePatch
    {
        private const float Limit = 1.5f;
        private const int Playing = 3;

        private sealed class Watch
        {
            public float Since = -1f;
            public bool Swung;
        }

        private static readonly ConditionalWeakTable<KickAnimationItem, Watch> Items = new ConditionalWeakTable<KickAnimationItem, Watch>();
        private static readonly FieldInfo StateField = AccessTools.Field(typeof(KickAnimationItem), "_state");

        private static void Prefix(KickAnimationItem __instance)
        {
            try
            {
                if (StateField == null || __instance == null) return;
                if (Convert.ToInt32(StateField.GetValue(__instance)) != Playing) return;
                var group = __instance.Group;
                var wounds = group?.wounds;
                if (wounds == null || wounds.Count == 0) return;
                var source = __instance.Source;
                if (source == null || !source.Initialized) return;
                var watch = Items.GetOrCreateValue(__instance);
                float now = Time.unscaledTime;
                if (watch.Since < 0f) watch.Since = now;
                if (watch.Swung) return;
                if (!__instance.IsIdle(source)) { watch.Swung = true; return; }
                if (now - watch.Since < Limit) return;
                var list = new List<AnimationItem>(wounds);
                wounds.Clear();
                foreach (var item in list)
                    if (item != null && !item.Done) group.Items.Insert(0, item);
                string target = __instance.Target != null ? __instance.Target.UserId + " '" + __instance.Target.Login + "'" : "-";
                Plugin.Warn("[combat] " + source.GetType().Name + " id " + source.UserId + " '" + source.Login + "' race " + (int)source.Race
                            + " never started '" + __instance.GetAnimationName() + "' on " + target + " - played the wound without waiting");
            }
            catch (Exception slip) { Plugin.Slip("[CombatAnimFix] strike", slip); }
        }
    }
}
