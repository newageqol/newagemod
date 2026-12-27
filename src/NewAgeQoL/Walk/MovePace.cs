using System;
using HarmonyLib;
using Transport.Messages.Common.List;
using UnityEngine;

namespace NewAgeQoL
{
    internal static class MovePace
    {
        private const float Margin = 0.5f;

        private static float _due;

        internal static void Heard(ThreeIntMessage msg)
        {
            if (msg == null) return;
            int left = msg.Value3;
            Journal.Seldom("[speed] mode " + msg.Value1 + ", timer " + left + " of " + msg.Value2 + " ms");
            if (left > 0)
            {
                _due = Time.unscaledTime + left / 1000f + Margin;
                return;
            }
            if (_due <= 0f) return;
            _due = 0f;
            Resend("server sent mode without timer");
        }

        internal static void Tick()
        {
            if (_due <= 0f || Time.unscaledTime < _due) return;
            _due = 0f;
            Resend("mode timer expired");
        }

        private static void Resend(string why)
        {
            try
            {
                var map = Controllers.Get<GlobalMapController>();
                if (map == null || !map.IsMoving()) return;
                var target = map._target;
                if (target == null) return;
                var conn = NetworkConnection.Instance;
                if (conn == null || !conn.IsConnected()) return;
                map._mover?.Stop();
                map.ToggleAnimation(false);
                conn.SendRequest(new BeginMoveRequest(target.Id));
                Journal.Trace("[speed] " + why + ": walking to v" + target.Id + " again, with the new speed");
            }
            catch (Exception e) { Journal.Caught("[speed] move resend: " + e.Message); }
        }
    }

    [HarmonyPatch(typeof(GlobalMapQuickslotController), nameof(GlobalMapQuickslotController.OnMoveModeResponse))]
    internal static class MovePacePatch
    {
        private static void Postfix(object msg)
        {
            try { MovePace.Heard(msg as ThreeIntMessage); }
            catch (Exception e) { Journal.Caught("[speed] response 155: " + e.Message); }
        }
    }
}
