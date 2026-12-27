using System;
using System.Reflection;
using HarmonyLib;

namespace NewAgeQoL
{
    [HarmonyPatch(typeof(CombatData), nameof(CombatData.HangEffect))]
    internal static class StunTwice
    {

        [HarmonyPriority(Priority.Last)]
        private static void Prefix(CombatData __instance, int userId, int effectMask)
        {
            if (effectMask == 0) return;
            try
            {
                var hung = __instance._characterStateEffects;
                if (hung != null && hung.TryGetValue(userId, out int was) && hung.Remove(userId))
                    Journal.Trace("[stun] fighter " + userId + " got effect mask " + effectMask + " over " + was + ", old one taken off first");
            }
            catch (Exception e) { Journal.Caught("[stun] " + e.Message); }
        }
    }

    [HarmonyPatch(typeof(WaitCombatController), nameof(WaitCombatController.AddParticipant))]
    internal static class LobbySeats
    {
        private static FieldInfo _team;

        private static bool Prefix(WaitCombatController __instance, int userId, string login, int team)
        {
            try
            {
                var free = __instance._freePositions;
                var seats = __instance.Positions;
                if (free == null || seats == null) return true;
                for (int k = 0; k < free.Count; k++)
                {
                    int i = free[k];
                    if (i < 0 || i >= seats.Length) continue;
                    var seat = seats.GetValue(i);
                    if (seat == null) continue;
                    if (_team == null) _team = AccessTools.Field(seat.GetType(), "Team");
                    if (_team == null) return true;
                    if (Convert.ToInt32(_team.GetValue(seat)) != team) continue;
                    if (k > 0)
                    {
                        free.RemoveAt(k);
                        free.Insert(0, i);
                    }
                    return true;
                }
                Journal.Trace("[lobby] no free place for '" + login + "' (" + userId + "), team " + team + ": free " + free.Count + " of " + seats.Length + ", not shown");
                return false;
            }
            catch (Exception e)
            {
                Journal.Caught("[lobby] " + e.Message);
                return true;
            }
        }
    }

    [HarmonyPatch(typeof(SingleImageLoader), nameof(SingleImageLoader.LoadAvatarImage))]
    internal static class FacelessFighter
    {
        private const int LastPlayerRace = 13;

        private static bool Prefix(SingleImageLoader __instance, int race, string spriteName)
        {
            if (race > LastPlayerRace || spriteName != null) return true;
            try
            {
                __instance.Clear();
                var image = __instance._image;
                if (image != null) image.enabled = false;
                Journal.Fresh("[portrait] race " + race + " came without a picture name, portrait hidden");
            }
            catch (Exception e) { Journal.Caught("[portrait] " + e.Message); }
            return false;
        }
    }
}
