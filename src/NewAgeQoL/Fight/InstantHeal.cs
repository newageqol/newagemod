using HarmonyLib;

namespace NewAgeQoL
{
    internal static class InstantHeal
    {
        private static bool _looked;

        private static bool Mark(ChangeLifeAnimationItem item)
        {
            if (!_looked)
            {
                _looked = true;
            }
            item._startTime = 0f;
            return true;
        }

        internal static void Apply(ChangeLifeAnimationItem item)
        {
            try
            {
                if (item == null || item.life <= 0) return;

                var target = item.Target;
                if (target == null || target != Me()) return;

                var indicators = target.Indicators;
                if (indicators == null) return;

                string animation = item.AnimationName;
                var group = item.Group;
                if (animation == "change_life" && (group == null || group.actionType != ActionType.THINGEFFECT))
                {
                    Journal.Seldom("[combat] life +" + item.life + " not from a consumable (action "
                                 + (group == null ? "?" : group.actionType.ToString()) + ") - follows the animation, as in the game");
                    return;
                }
                Journal.Trace("[combat] " + animation + " +" + item.life + ", action "
                             + (group == null ? "?" : group.actionType.ToString()));
                int was, max;
                switch (animation)
                {
                    case "change_life": was = indicators.CurrentLife; max = indicators.MaxLife; break;
                    case "change_mana": was = indicators.CurrentMana; max = indicators.MaxMana; break;
                    case "change_expower": was = indicators.CurrentExpower; max = indicators.MaxExpower; break;
                    default: was = indicators.CurrentStamina; max = indicators.MaxStamina; break;
                }

                if (max <= 0 || was >= max) return;
                int now = was + item.life;
                if (now > max) now = max;

                if (!Mark(item)) return;

                switch (animation)
                {
                    case "change_life": indicators.CurrentLife = now; break;
                    case "change_mana": indicators.CurrentMana = now; break;
                    case "change_expower": indicators.CurrentExpower = now; break;
                    default: indicators.CurrentStamina = now; break;
                }

                Journal.Trace("[combat] " + animation + " +" + item.life + " instantly, no animation: was "
                                    + was + ", now " + now + ", max " + max
                                    + ", round " + Round() + ", animation queue " + Queue());
            }
            catch (System.Exception e) { Journal.Fault("[combat] " + e.Message); }
        }

        private static AbstractCharacter Me()
        {
            try { return GameState.Combat()?.MyCharacter; }
            catch { return null; }
        }

        private static string Round()
        {
            try
            {
                var cd = GameState.Combat();
                return cd == null ? "?" : cd.RoundNum + "/" + cd.RoundType;
            }
            catch { return "?"; }
        }

        private static string Queue()
        {
            try
            {
                var ap = GameState.Combat()?.AnimationProcessor;
                return ap == null ? "?" : ap.GroupCount + (ap.Active ? " (running)" : " (idle)");
            }
            catch { return "?"; }
        }
    }

    [HarmonyPatch(typeof(ChangeLifeAnimationItem), MethodType.Constructor, new[]
    {
        typeof(AnimationGroup), typeof(AbstractCharacter), typeof(AbstractCharacter),
        typeof(string), typeof(int), typeof(AnimationItemType),
    })]
    public static class InstantHealPatch
    {
        private static void Postfix(ChangeLifeAnimationItem __instance) => InstantHeal.Apply(__instance);
    }
}
