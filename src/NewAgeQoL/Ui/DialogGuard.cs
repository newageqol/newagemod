using HarmonyLib;
using Transport.Messages.Responses.Chat;

namespace NewAgeQoL
{
    [HarmonyPatch(typeof(AdminMessagesController), nameof(AdminMessagesController.ShowMessage))]
    public static class SystemMessageBoxPatch
    {
        private static bool Prefix(ChatResponseMessage msg)
        {
            try
            {
                Journal.Trace("[system] window hidden, text " + (msg != null && msg.Text != null ? msg.Text.Length : 0) + " chars");
                return false;
            }
            catch { return true; }
        }
    }

    [HarmonyPatch(typeof(DailyTasksWindowController), nameof(DailyTasksWindowController.IsCanShowDailyTaskWindow))]
    public static class DailyTasksAutoPatch
    {
        private static bool Prefix(bool requestByButton, ref bool __result)
        {
            if (requestByButton) return true;
            __result = false;
            return false;
        }
    }

    [HarmonyPatch(typeof(PriceConfirmMessageBoxRefreshByNetwork), nameof(PriceConfirmMessageBoxRefreshByNetwork.UpdateByPriceMessage))]
    public static class PriceBoxGuardPatch
    {
        private static bool _looked;

        private static bool Prefix(PriceConfirmMessageBoxRefreshByNetwork __instance)
        {
            try
            {
                if (__instance == null)
                {
                    Journal.Trace("[dialog] price arrived for a closed top-up window - skipping");
                    return false;
                }

                if (!_looked)
                {
                    _looked = true;
                }

                var button = __instance.MbOkButton;
                if (button == null)
                {
                    Journal.Trace("[dialog] top-up window button already destroyed - skipping price update");
                    return false;
                }
                return true;
            }
            catch { return true; }
        }
    }
}
