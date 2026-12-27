using System;
using HarmonyLib;

namespace NewAgeQoL
{
    [HarmonyPatch(typeof(SetupDialog), nameof(SetupDialog.PrepareStandalone))]
    internal static class ResolutionPickPatch
    {
        private static void Postfix(SetupDialog __instance)
        {
            try
            {
                var drop = __instance.ResolutionDropdown;
                var settings = GameSettings.Instance;
                if (drop == null || settings == null) return;
                string want = settings.ResolutionWidth + " × " + settings.ResolutionHeight;
                for (int i = 0; i < drop.options.Count; i++)
                {
                    if (drop.options[i].text != want) continue;
                    if (drop.value != i) drop.SetValueWithoutNotify(i);
                    return;
                }
            }
            catch (Exception e) { Journal.Caught("[resolution] " + e.Message); }
        }
    }
}
