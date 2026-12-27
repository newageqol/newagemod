using HarmonyLib;

namespace NewAgeQoL
{
    [HarmonyPatch(typeof(TournamentListDialog), "InitializeDialog")]
    internal static class TournamentListTopPatch
    {
        private static void Postfix(TournamentListDialog __instance) => ListTop.Hold(__instance, "[tournament] list");
    }
}
