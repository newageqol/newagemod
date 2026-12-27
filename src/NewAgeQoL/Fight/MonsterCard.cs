using System;
using System.Collections;
using Transport.Messages.Responses.Gui.Dialogs.Monsterinfo;
using UnityEngine;

namespace NewAgeQoL
{
    internal static class MonsterCard
    {
        private const float Patience = 1.5f;

        private static int _ticket;
        private static bool _answered;

        internal static bool Waiting { get; private set; }

        internal static void Show(MonsterInfoWindowController ctrl, int userId, int race)
        {
            var nc = NetworkConnection.Instance;
            if (ctrl == null || nc == null || !nc.IsConnected()) return;
            if (userId >= 0 || Mod.Instance == null) { ctrl.ShowMonsterInfoDialog(race); return; }

            int ticket = ++_ticket;
            Waiting = true;
            _answered = false;
            nc.SendRequest(new ResponseCallbackContext(), new Unity3DMonsterInfoRequest(userId), ResponseConsts.UNITY3D_MONSTER_INFO_RESPONSE, -1, delegate(object msg)
            {
                try { Answer(ctrl, msg as Unity3DMonsterInfoResponseMessage, ticket, userId, race); }
                catch (Exception e) { Journal.Caught("[monster] answer: " + e.Message); }
            });
            Mod.Instance.StartCoroutine(Fallback(ctrl, ticket, userId, race));
        }

        private static void Answer(MonsterInfoWindowController ctrl, Unity3DMonsterInfoResponseMessage m, int ticket, int userId, int race)
        {
            if (ticket != _ticket || _answered) return;
            _answered = true;
            Mod.Instance.StartCoroutine(Release(ticket));
            if (m == null) { ctrl.ShowMonsterInfoDialog(race); return; }
            Journal.Trace("[monster] fighter " + userId + " race " + race + " -> id " + m.Id
                + " armor " + m.Armor + " (breed " + Armor.Beast(race) + ") magic " + m.Amp + "/" + m.Bmp + "/" + m.Wmp);
            var shown = new Unity3DMonsterInfoResponseMessage(race, m.Level, m.MoveRange, m.Range, m.Armor, m.Bmp, m.Wmp, m.Amp);
            ctrl._monsterInfo = shown;
            ctrl.Open(MonsterInfoWindowController.EMonsterInfoTabs.General);
        }

        private static IEnumerator Release(int ticket)
        {
            yield return null;
            if (ticket == _ticket) Waiting = false;
        }

        private static IEnumerator Fallback(MonsterInfoWindowController ctrl, int ticket, int userId, int race)
        {
            yield return new WaitForSecondsRealtime(Patience);
            if (ticket != _ticket || _answered) yield break;
            _answered = true;
            Waiting = false;
            Journal.Trace("[monster] fighter " + userId + ": no answer, breed card for race " + race);
            try { ctrl.ShowMonsterInfoDialog(race); }
            catch (Exception e) { Journal.Caught("[monster] fallback: " + e.Message); }
        }
    }
}
