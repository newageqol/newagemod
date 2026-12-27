using System;
using UnityEngine;

namespace NewAgeQoL
{
    internal static class StartNudge
    {
        private const float FirstWait = 8f;
        private const float NextWait = 8f;
        private const float Spread = 3f;
        private const int MostTries = 2;

        private static object _fight;
        private static float _since = -1f;
        private static float _triedAt = -1f;
        private static int _tries;
        private static float _jitter;

        internal static void Tick()
        {
            try
            {
                if (!GameState.InCombat() || Spectate.Peeking) { _fight = null; return; }
                var cd = GameState.Combat();
                if (cd == null || cd.MyCharacter == null || cd.Characters == null) { _fight = null; return; }
                if (!ReferenceEquals(cd, _fight))
                {
                    _fight = cd;
                    _since = Time.unscaledTime;
                    _triedAt = -1f;
                    _tries = 0;
                    _jitter = UnityEngine.Random.Range(0f, Spread);
                }
                if (cd.RoundNum != 0 || _tries >= MostTries) return;
                float now = Time.unscaledTime;
                float due = (_tries == 0 ? _since + FirstWait : _triedAt + NextWait) + _jitter;
                if (now < due) return;
                var conn = NetworkConnection.Instance;
                if (conn == null || !conn.IsConnected()) return;
                _tries++;
                _triedAt = now;
                conn.SendRequest(new MapLoadedRequest());
                Journal.Warn("[start nudge] fight loaded " + (now - _since).ToString("0.0") + " s ago and round 1 has not come, told the server the map is loaded again, try "
                            + _tries + " of " + MostTries);
            }
            catch (Exception e) { Journal.Caught("[start nudge] " + e.Message); }
        }
    }
}
