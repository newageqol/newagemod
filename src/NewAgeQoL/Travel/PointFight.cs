using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace NewAgeQoL
{
    internal static class PointFight
    {
        internal const string Key = "world:fight";

        private const float Patience = 1.5f;
        private const int Settled = 3;

        private static int _ate = -1;
        private static int _idle;
        private static float _waitUntil;

        internal static bool Busy => _ate == Time.frameCount;

        internal static void Answered() => _waitUntil = 0f;

        internal static void Tick()
        {
            Release();
            if (Busy || !Input.GetKeyDown(KeyCode.KeypadEnter)) return;
            if (Hotkeys.Capturing || Settings.Capturing || Hotkeys.Typing() || !ByEnter) return;
            if (Hotkeys.Taken(nameof(KeyCode.KeypadEnter), Key) != null) return;
            Go();
        }

        private static bool ByEnter => Hotkeys.KeyFor(Key) == KeyCode.Return;

        internal static void Go()
        {
            try
            {
                if (GameState.InCombat() || !GameState.InWorld() || Travel.Busy || ChatDock.Drafting) return;
                var map = Controllers.Get<GlobalMapController>();
                if (!Stands(map)) return;
                string over = Over();
                if (over != null)
                {
                    Journal.Trace("[point] the key does not start a fight, open: " + over);
                    return;
                }
                _ate = Time.frameCount;
                if (Time.unscaledTime < _waitUntil)
                {
                    Journal.Trace("[point] the key is pressed again before the server answered");
                    return;
                }
                _waitUntil = Time.unscaledTime + Patience;
                Journal.Trace("[point] fight request by key at point " + map._currentPosition + ", area " + Travel.Area);
                map.OnMoveTargetSelected(map._currentPosition);
            }
            catch (Exception e) { Journal.Caught("[point] fight by key: " + e.Message); }
        }

        internal static bool Stands(GlobalMapController map)
        {
            if (map == null || !map._mapInitialized || map.IsMoving()) return false;
            var all = map.Vertices;
            int at = map._currentPosition;
            return all != null && at >= 0 && at < all.Length && all[at] != null
                && all[at].VertexType == EGlobalMapVertexType.Combat && all[at].State != EGlobalMapVertexState.Closed;
        }

        private static void Release()
        {
            if (!ChatDock.Lingers) { _idle = 0; return; }
            if (++_idle < Settled) return;
            _idle = 0;
            try
            {
                if (!ByEnter || GameState.InCombat() || !Stands(Controllers.Get<GlobalMapController>())) return;
                EventSystem.current.SetSelectedGameObject(null);
            }
            catch (Exception e) { Journal.Caught("[point] chat input: " + e.Message); }
        }

        private static string Over()
        {
            foreach (var close in ModalDialogList._dialogsCloseMethodsStack)
            {
                object window = close != null ? close.Target : null;
                if (window is SimpleHintDialog || window is SkillHintDialog) continue;
                return window != null ? window.GetType().Name : "game window";
            }
            return Covered() ? "mod window" : null;
        }

        private static bool Covered()
        {
            return Roster.Asking || CultPotions.Asking || Ingots.Asking || TravelEnter.Asking || ScoutEnter.Asking
                || Settings.IsOpen || CraftCalc.IsOpen || KuCalc.IsOpen || Changelog.IsOpen || LangGate.Open
                || Wardrobe.IsOpen || Manikin.IsOpen || ManikinPicker.IsOpen || ManikinChoice.IsOpen
                || QuestWindow.Open || HaulWindow.Open || OnlineWindow.IsOpen || Mail.IsOpen || Report.IsOpen
                || TravelEdit.IsOpen || FlaskPicker.IsOpen || StoragePick.Showing;
        }
    }
}
