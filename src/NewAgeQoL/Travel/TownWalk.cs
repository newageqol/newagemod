using System;
using System.Collections;
using UnityEngine;

namespace NewAgeQoL
{
    internal static class TownWalk
    {
        internal static bool Busy { get; private set; }

        internal static void Go()
        {
            if (Busy || Mod.Instance == null) return;
            if (GameState.InCombat()) { Journal.Trace("[town] not leaving from combat"); return; }
            Mod.Instance.StartCoroutine(Run());
        }

        private static IEnumerator Run()
        {
            Busy = true;
            try
            {
                if (!Travel.Connected()) { Travel.Say(Lang.T("Нет соединения — телепорт недоступен.")); yield break; }

                if (!Travel.InTown())
                {
                    Travel.Say(Lang.T("Телепорт в город…"));
                    int load = Travel.LoadStamp;
                    if (!Send(new ReturnToIlleniumRequest(true))) yield break;
                    yield return Wait(() => Travel.LoadStamp != load && Travel.InTown(), 90f);
                    if (!_ok) { Travel.Say(Lang.T("Не дождался города.")); yield break; }
                    yield return Settle();
                }
            }
            finally { Busy = false; }
        }

        private static bool _ok;

        internal static bool Send(BaseRequest request)
        {
            try
            {
                var conn = NetworkConnection.Instance;
                if (conn == null || !conn.IsConnected()) { Travel.Say(Lang.T("Нет соединения.")); return false; }
                conn.SendRequest(request);
                return true;
            }
            catch (Exception e)
            {
                Journal.Fault("[town] send: " + e.Message);
                Travel.Say(Lang.F("Ошибка отправки: {0}", e.Message));
                return false;
            }
        }

        private static IEnumerator Settle()
        {
            float t = 0f;
            while (t < 0.2f) { yield return null; t += Time.unscaledDeltaTime; }
        }

        private static IEnumerator Wait(Func<bool> done, float timeout)
        {
            _ok = false;
            float t = 0f;
            while (true)
            {
                if (done()) { _ok = true; yield break; }
                if (Travel.InCombat() || !Travel.Connected()) yield break;
                yield return null;
                t += Time.unscaledDeltaTime;
                if (t >= timeout) yield break;
            }
        }
    }
}
