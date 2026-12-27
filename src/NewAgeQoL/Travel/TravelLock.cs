using HarmonyLib;

namespace NewAgeQoL
{
    [HarmonyPatch(typeof(NetworkConnection), nameof(NetworkConnection.SendRequest), new System.Type[] { typeof(BaseRequest) })]
    public static class TravelLockPatch
    {
        private static bool Prefix(BaseRequest request)
        {
            if (!Artifacts.Busy || Artifacts.Internal) return true;
            if (!Blocked(request)) return true;

            Journal.Trace("[art] blocking " + request.GetType().Name + ", storage operation in progress");
            Refuse();
            return false;
        }

        internal static void Refuse()
        {
            try { Preloader.Close(); } catch { }
            try { AirMessageScript.ShowInformationNotification(Lang.T("Подожди, идёт работа с хранилищем")); }
            catch (System.Exception slip) { Journal.Slip("[TravelLock]", slip); }
        }

        private static bool Blocked(BaseRequest request)
        {
            return request is ChangeMapRequest
                || request is ReturnToIlleniumRequest
                || request is BeginMoveRequest
                || request is GlobalMapActionRequest
                || request is LeaveTownRequest;
        }
    }

    [HarmonyPatch(typeof(SessionController), nameof(SessionController.ChangeCharacter))]
    public static class TravelLockRelogPatch
    {
        private static bool Prefix()
        {
            if (!Artifacts.Busy) return true;
            Journal.Trace("[art] blocking character change, storage operation in progress");
            TravelLockPatch.Refuse();
            return false;
        }
    }

    [HarmonyPatch(typeof(SessionController), nameof(SessionController.Logout))]
    public static class TravelLockLogoutPatch
    {
        private static bool Prefix()
        {
            if (!Artifacts.Busy) return true;
            Journal.Trace("[art] blocking logout, storage operation in progress");
            TravelLockPatch.Refuse();
            return false;
        }
    }

    [HarmonyPatch(typeof(StaticLocationLoadController), nameof(StaticLocationLoadController.CheckChangeLocationEvent))]
    public static class TravelLockLinkPatch
    {
        private static void Postfix(ref bool __result)
        {
            if (!__result) return;
            if (!Artifacts.Busy || Artifacts.Internal) return;
            __result = false;
            Journal.Trace("[art] blocking location change, storage operation in progress");
            TravelLockPatch.Refuse();
        }
    }
}
