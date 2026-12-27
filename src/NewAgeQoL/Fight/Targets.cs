using System;
using System.Collections.Generic;
using UnityEngine;

namespace NewAgeQoL
{
    internal static class Targets
    {
        internal static void Next() => Cycle(false);

        internal static void NextAlly() => Cycle(true);

        private static void Cycle(bool allies)
        {
            string kind = allies ? "allies" : "enemies";
            try
            {
                if (!GameState.InCombat()) return;
                var cd = GameState.Combat();
                var mine = cd != null ? cd.MyCharacter : null;
                if (cd == null || mine == null || cd.Characters == null) return;

                var pool = Pick(cd, mine, allies);
                if (pool.Count == 0) { Journal.Trace("[targets] no " + kind + " on the field"); return; }

                int at = -1;
                var now = cd.SelectedCharacter;
                if (now != null)
                    for (int i = 0; i < pool.Count; i++)
                        if (pool[i].UserId == now.UserId) { at = i; break; }

                var pick = pool[at < 0 ? 0 : (at + 1) % pool.Count];
                if (pick == now) return;
                cd.SelectedCharacter = pick;
                FighterHint.Ask(pick.UserId);
                Journal.Trace("[targets] " + (pick.Login ?? "?") + " id " + pick.UserId + ", distance " + Far(mine, pick) + ", " + kind + " total " + pool.Count);
            }
            catch (Exception e) { Journal.Warn("[targets] " + e); }
        }

        private static List<AbstractCharacter> Pick(ICombatData cd, AbstractCharacter mine, bool allies)
        {
            var list = new List<AbstractCharacter>();
            foreach (var pair in cd.Characters)
            {
                var ch = pair.Value;
                if (ch == null || ch.UserId == 0) continue;
                if ((ch.Team == mine.Team) != allies || ch.UserId == mine.UserId || ch.IsFitment() || Gone(ch)) continue;
                list.Add(ch);
            }
            list.Sort((a, b) =>
            {
                int byLife = (a.Dead ? 1 : 0).CompareTo(b.Dead ? 1 : 0);
                if (byLife != 0) return byLife;
                int byKind = (a.IsBot ? 1 : 0).CompareTo(b.IsBot ? 1 : 0);
                if (byKind != 0) return byKind;
                int byFar = Far(mine, a).CompareTo(Far(mine, b));
                return byFar != 0 ? byFar : a.UserId.CompareTo(b.UserId);
            });
            if (allies && !Gone(mine)) list.Insert(0, mine);
            return list;
        }

        private static bool Gone(AbstractCharacter ch)
        {
            try
            {
                if (!ch.Initialized) return true;
                var live = ch.Indicators;
                return live != null && live.IsDecayed;
            }
            catch { return false; }
        }

        private static int Far(AbstractCharacter from, AbstractCharacter to)
        {
            try { return HexUtils.range(from.HexGridPosition, to.HexGridPosition); }
            catch { return int.MaxValue; }
        }
    }
}
