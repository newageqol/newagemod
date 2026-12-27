using System;
using HarmonyLib;
using Transport.Messages.Responses.Combat;

namespace NewAgeQoL
{
    [HarmonyPatch(typeof(CombatController), nameof(CombatController.OnAnimationFinished))]
    internal static class AnimHoldFinishedPatch
    {
        [HarmonyPriority(Priority.Last)]
        private static bool Prefix(int roundNum, bool __runOriginal)
        {
            if (!__runOriginal) return false;
            try { return !AnimHold.Early(roundNum); }
            catch (Exception e) { Journal.Caught("[anim hold] finished: " + e.Message); return true; }
        }
    }

    [HarmonyPatch(typeof(CombatController), nameof(CombatController.OnCombatResultResponse))]
    internal static class AnimHoldResultPatch
    {
        [HarmonyPriority(Priority.First)]
        private static void Prefix() => AnimHold.Ended();
    }

    internal static class AnimHold
    {
        private static object _fight;
        private static bool _rivals;
        private static int _round = -1;
        private static PhaseAnswer _phase;

        private static ICombatData Mine()
        {
            if (!GameState.InCombat() || Spectate.Peeking) return null;
            var cd = GameState.Combat();
            if (cd == null || cd.MyCharacter == null || cd.RoundNum <= 0) return null;
            if (!ReferenceEquals(cd, _fight))
            {
                _fight = cd;
                _rivals = false;
                _round = -1;
            }
            if (cd.RoundNum != _round)
            {
                _round = cd.RoundNum;
                _phase = new PhaseAnswer(RealTime.Now);
            }
            return cd;
        }

        internal static bool MobsOnly(ICombatData cd)
        {
            if (_rivals || cd.Characters == null) return false;
            var me = cd.MyCharacter;
            foreach (var pair in cd.Characters)
            {
                var one = pair.Value as PlayerCharacter;
                if (one == null || one.UserId == me.UserId || one.Team == me.Team) continue;
                _rivals = true;
                return false;
            }
            return true;
        }

        internal static void Heard(object response)
        {
            if (Mine() == null) return;
            if (response is AnimationResponseMessage msg && msg.EndBattlePhase) _phase.Over();
        }

        internal static void Sent(BaseRequest request)
        {
            if (!(request is EndCombatAnimationRequest answer) || Mine() == null) return;
            if (answer._round == _round) _phase.Sent(RealTime.Now);
        }

        internal static void Ended() => _phase?.Close();

        internal static bool Early(int roundNum)
        {
            var cd = Mine();
            if (cd == null || cd.RoundType != RoundType.COMBAT_ROUND) return false;
            if (roundNum != 0 && roundNum != cd.RoundNum) return false;
            float now = RealTime.Now;
            if (!MobsOnly(cd) || !_phase.Hold(now)) return false;
            Journal.Seldom("[anim hold] phase " + _round + ": animations played out " + _phase.Age(now).ToString("0.0")
                           + " s after the phase began, too early for the server, holding the answer");
            return true;
        }

        internal static void Tick()
        {
            var cd = Mine();
            if (cd == null || cd.AnimationProcessor == null) return;
            if (cd.RoundType != RoundType.COMBAT_ROUND && cd.RoundType != RoundType.CALCULATING_COMBAT) return;
            float now = RealTime.Now;
            var step = _phase.Step(now, cd.AnimationProcessor.Active);
            if (step == PhaseStep.Wait || !MobsOnly(cd)) return;
            var conn = NetworkConnection.Instance;
            if (conn == null || !conn.IsConnected()) return;
            string age = _phase.Age(now).ToString("0.0");
            conn.SendRequest(new EndCombatAnimationRequest(_round));
            if (step == PhaseStep.Held)
            {
                Journal.Seldom("[anim hold] phase " + _round + ": held answer sent " + age + " s after the phase began");
                return;
            }
            _phase.Repeated();
            Journal.Warn("[anim hold] phase " + _round + " (" + cd.RoundType + ") has not changed after the answer, answered again " + age
                         + " s after the phase began, try " + _phase.Tries + " of " + PhaseAnswer.MostTries);
        }
    }
}
